# 24 · La demostración como complemento

> Evolución posterior: la [entrega 25](25-red-y-ciclo-de-vida.md) añade HTTPS por red, desconexión, reinicio y arranque limitado a clientes locales habilitados. Las reglas vigentes se reflejan a continuación.

Issue: [#62](https://github.com/switchyard-project/switchyard/issues/62).

La demostración aporta un almacén preparado para probar Switchyard. Crear almacenes, gestionar permisos, conectar robots y ejecutar tareas funciona igual con datos propios. Esta entrega separa responsabilidades que habían acabado bajo el nombre de «demo».

## Qué encontramos y qué cambia

| Antes | Ahora |
| --- | --- |
| `DemoInitializer` creaba también el primer administrador de una instalación normal. | `BootstrapAdministrator`, en Program, prepara esa cuenta independientemente. |
| `DemoFleet` colocaba y conectaba cualquier robot, pero guardaba una lista especial de tres robots de ejemplo. | `LocalRobotFleet` gestiona procesos locales de cualquier almacén. No conoce ejemplos ni IDs especiales. |
| Cualquier arranque Development habilitaba ejemplos y procesos. | El perfil normal empieza sin ejemplos; `Switchyard.Demo` los activa explícitamente en otra base. |
| El esquema ordinario creaba un almacén de demostración y su tabla de configuración. | Una base nueva queda vacía. Solo la migración de registros antiguos crea el almacén de respaldo que necesitan. |
| Actividad consultaba `/demo` cada cinco segundos y comparaba el contador con el número fijo 3. | Usa `isConnected` de la misma instantánea de actividad, también para clientes externos. |
| Reiniciar clientes en conjunto era exclusivo de la demo. | Robots ofrece conexión conjunta para cualquier almacén, con los permisos habituales. |

Se retiran `DemoController`, `DemoWarehouse`, el contador y error global de la flota, la creación/lectura de `demo_robots` y la configuración implícita de ejemplos. No se añade una capa de servicios o interfaces genéricas: se reutiliza el gestor de procesos existente con su responsabilidad real. El único archivo nuevo de pruebas agrupa las garantías de arranque y migración.

## Tres pasos independientes al arrancar

1. **`DatabaseInitializer.Initialize`** crea o migra el esquema. `AddWarehouseColumn` crea el almacén 1 únicamente si encuentra registros anteriores a la separación por almacenes. Conserva IDs, tareas y asignaciones; no carga ejemplos.
2. **`Program.BootstrapAdministrator`** consulta las cuentas y, si no hay ninguna, usa las credenciales configuradas para dar de alta al administrador. No cambia usuarios ni contraseñas existentes.
3. **`DemoInitializer.Initialize`** solo actúa en Development con `Demo:Enabled=true`. Inserta almacén, zonas y robots en una transacción, y prepara las cuentas de los tres roles si aún no existen.

El inicializador de ejemplos conserva `demo_configuration`: una fila basta para saber que ese escenario ya fue preparado. Es preferible a deducirlo de nombres que el usuario puede cambiar. La tabla se crea únicamente al pedir los ejemplos. Se mantiene la reutilización del antiguo almacén vacío para compatibilidad; si ya contenía datos, se crea otro. No se restablecen zonas, modos, posiciones, permisos ni contraseñas editados.

Una base anterior puede conservar `demo_robots`, pero el código ya no la lee ni escribe. No hace falta una migración destructiva para retirar su dependencia. La carga de las cuentas sigue siendo idempotente por correo; si una preparación se interrumpe tras guardar el almacén, el siguiente arranque completa las cuentas pendientes.

## Procesos locales y arquitectura distribuida

`LocalRobotFleet` sigue siendo un `BackgroundService`. Su diccionario solo contiene procesos creados por esta instancia; el estado del almacén sigue en SQLite y cada cliente usa HTTP con su credencial individual.

- **`StartRobot`** comprueba existencia, proceso vivo, comunicación reciente, Development y posición; la primera preparación local exige carga, las reanudaciones conservan la posición. Lanza el cliente fijo compilado con `ProcessStartInfo`, sin shell y con el token en el entorno. Devuelve el error de esa operación o `null` si no hay error; ya no hay un mensaje mutable compartido entre almacenes.
- **`TryPlaceRobot`** comparte el bloqueo con el arranque. Impide mover desde la web un proceso local vivo o un robot que aún comunica. `RobotRepository.TrySetPosition` conserva la validación de ocupación y límites.
- **`StartWarehouse`** recorre los clientes locales habilitados del almacén y aplica `StartRobot` a cada uno. Recoge los errores identificando el robot. No deshace conexiones correctas porque otro haya fallado.
- **`ExecuteAsync`** espera a que la API escuche y solo inicia clientes automáticamente si `LocalRobots:AutoStart=true` en Development. Recorre todos los almacenes, no una lista de ejemplos. Los rechazos se registran y pueden reintentarse desde la web.
- Al cerrar normalmente, detiene solo sus hijos y marca su señal como `offline` tras confirmar la salida. Así un reinicio inmediato no confunde la comunicación anterior con un cliente todavía vivo. Una caída brusca depende del umbral habitual de quince segundos.

Los clientes externos mantienen sus credenciales y protocolo. La regla de carga es de arranque local, no una batería persistida ni una limitación nueva de clientes externos. Las rutas paralelas, asignación, movimiento, regreso a carga y avisos conservan su implementación.

## HTTP y web

`POST /api/robots/{id}/connection` conserva su contrato. La nueva operación `POST /api/warehouses/{id}/connections` permite la conexión conjunta:

| Respuesta | Significado |
| --- | --- |
| 200 | No hubo rechazos; la comunicación posterior confirma que cada cliente funciona. Un almacén vacío también devuelve 200. |
| 409 | Uno o más robots no se pudieron iniciar. El mensaje identifica los rechazos; otros pueden haberse conectado. |
| 404 | El administrador consultó un almacén inexistente. |
| 401/403 | Falta autenticación o permiso. Un gestor solo actúa en sus almacenes; empleados y robots no pueden lanzar procesos. |
| 400 | Falta un token antifalsificación válido en una escritura humana. |

`AccessFilter` aplica los permisos del controlador Warehouses existente; no se abre una excepción para ejemplos. `dashboard.js` muestra la respuesta y actualiza las fichas. El botón usa la misma regla visual de permisos que el resto de acciones de gestión.

La ruta interna anterior `/api/warehouses/{id}/demo` se retira junto con sus consumidores web. `activity.js` utiliza los robots ya recibidos en `/activity` para mostrar cuántos comunican: no confunde cantidad de procesos locales con salud de toda la flota. El recuento refleja una señal reciente, no una garantía de disponibilidad.

## Cómo probarlo y actualizar

La [guía de ejecución](../ejecucion.md) recoge los comandos y la tabla de opciones. En Visual Studio se elige entre los perfiles **Switchyard.Api** y **Switchyard.Demo** del mismo proyecto de inicio.

Para explicar la separación, prepara ejemplos con `LocalRobots:AutoStart=false`: habrá datos y ningún cliente arrancado por la API. Conecta desde Robots. Después inicia tu base propia con `Demo:Enabled=false` y `LocalRobots:AutoStart=true`: sus robots elegibles podrán funcionar sin preparación de ejemplos.

El perfil normal conserva `data/switchyard.db`; el de ejemplos usa `data/demo.db`. No se trasladan ni eliminan bases existentes. Si la base habitual ya tenía ejemplos, permanecen allí y puedes seguir usándolos. Desactivar la carga solo impide nuevas preparaciones. Los clientes antiguos que omiten el almacén siguen refiriéndose al 1, que debe existir; en una base nueva lo crea el administrador desde la web.

## Comprobaciones y preguntas para la exposición

`StartupTests` comprueba instalación vacía, administrador independiente, creación de almacén propio, persistencia, preparación explícita solo en Development, conservación de ediciones y compatibilidad con el marcador antiguo. Las pruebas de permisos intentan la conexión conjunta como empleado, gestor de otro almacén y robot, y sin antifalsificación.

Chromium prepara ejemplos sin procesos, conecta tres clientes desde el botón general, crea una tarea y verifica entrega, aviso e historial. Después crea un almacén propio y reinicia con la demo desactivada: comprueba el arranque de los locales habilitados y conserva los datos. La entrega 25 amplía el recorrido para excluir un cliente suspendido y un externo. El resto de pruebas mantiene el recorrido de conexión individual y asignación manual sin demo.

- **¿Por qué no eliminar por completo la demo?** El escenario preparado ahorra configuración y ayuda a repetir una exposición. Solo necesita aportar datos.
- **¿Por qué dos opciones en vez de una?** Cargar ejemplos y ejecutar clientes son decisiones distintas. Se puede inspeccionar un plano parado o arrancar robots propios sin ejemplos.
- **¿Los procesos dejan de ser distribuidos al iniciarlos la API?** No. Cada uno tiene su memoria, ejecución y comunicación HTTP. El lanzador local es una comodidad; también pueden ejecutarse por separado.
- **¿Es un supervisor de producción?** No. Solo funciona en Desarrollo y no reinicia continuamente procesos caídos ni controla clientes remotos.
- **¿Por qué mantener un marcador de ejemplo?** Evita duplicar el escenario sin convertir sus robots en una categoría especial del dominio.
- **¿Qué queda fuera?** No hay restablecimiento destructivo, nuevo simulador dentro del servidor, supervisor remoto ni cambios en los algoritmos de coordinación.
