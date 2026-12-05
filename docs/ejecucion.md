# Ejecutar Switchyard

Necesitas el **SDK de .NET 10** y un navegador. Funciona por terminal en macOS, Windows y Linux; el panel se sirve desde la API y SQLite guarda el estado sin instalar otro servidor. Node solo se utiliza en las pruebas de desarrollo del navegador.

## Empezar con tus datos

Configura el [primer administrador](acceso-y-roles.md#ejecutar-sin-datos-de-demostración) mediante `Bootstrap__AdminEmail` y `Bootstrap__AdminPassword` en tu entorno local. Después, desde la raíz:

```bash
dotnet build Switchyard.sln --configuration Release
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
```

Abre <http://localhost:5080> e inicia sesión. Una instalación nueva empieza sin almacenes, robots ni cuentas de ejemplo. Crea un almacén, dibuja sus zonas y registra los robots. En cada ficha puedes colocarlos en una estación de carga y pulsar **Conectar robot**. **Conectar clientes locales** inicia los preparados como locales cuyo acceso siga habilitado; si alguno falla, los demás pueden haberse iniciado. Ambas opciones requieren permisos de gestión.

Los perfiles también escuchan en HTTPS por la LAN, en el puerto 7080. Prepara una vez el certificado y la confianza de los dispositivos siguiendo la [guía de red local](red-local.md). No hace falta activar la demo para usar estas funciones. Puedes conectar también un [cliente externo](acceso-y-roles.md#conectar-un-cliente-externo) con su credencial de robot.

## Primera demostración

Para explorar un almacén preparado, detén la otra instancia si ocupa el mismo puerto y ejecuta:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo
```

Este perfil prepara ejemplos en `data/demo.db` y activa aparte el arranque de clientes locales. Abre <http://localhost:5080> con una [cuenta de demostración](acceso-y-roles.md). Por ejemplo: `admin@switchyard.local`, contraseña `Demo.Admin-2026!`.

1. Abre el almacén preparado: dos estanterías, recepción, expedición, tres cargadores y tres robots.
2. En **Actividad**, espera a que el resumen muestre tres robots conectados.
3. En **Tareas**, escoge recogida y destino en el plano. Para una prueba corta, usa fila 2, columna 1 y fila 2, columna 2.
4. Crea la tarea. Un robot automático libre la recogerá; también puedes elegir modo manual y asignarle la tarea desde el panel.
5. Vuelve a **Actividad** para seguirlo. Al entregar aparecerá un aviso y la tarea pasará a **Historial**. Después buscará un cargador disponible.
6. Detén la API con Ctrl+C. Se detienen sus clientes locales. Al volver a arrancar con la misma base se conservan zonas, robots, tareas, cuentas y eventos.

Preparar ejemplos no restablece datos editados. Los robots del ejemplo tienen las mismas reglas que los demás: puedes desconectar y reiniciar sus clientes desde las fichas. Un cliente ya preparado como local se reanuda en su posición, incluso fuera del cargador, conservando su tarea asignada. La parada voluntaria persiste y el arranque conjunto no la anula. No hay reasignación automática tras una desconexión.

## Configuración independiente

| Opción | Valor habitual | Qué hace |
| --- | --- | --- |
| `Database:Path` | `data/switchyard.db` | Base de la aplicación. El perfil Demo elige `data/demo.db`. |
| `Demo:Enabled` | `false` si no se configura | Prepara datos de ejemplo una vez, solo en Development. |
| `LocalRobots:AutoStart` | `false` si no se configura | En Development intenta conectar los clientes locales habilitados de todos los almacenes. No adopta externos ni reactiva los suspendidos. |
| `Bootstrap:AdminEmail` / `Bootstrap:AdminPassword` | Sin valores compartidos | Crea el primer administrador si aún no existen usuarios. No cambia cuentas existentes. |

Los nombres equivalentes de entorno son `Database__Path`, `Demo__Enabled`, `LocalRobots__AutoStart`, `Bootstrap__AdminEmail` y `Bootstrap__AdminPassword`. El perfil **Switchyard.Demo** configura explícitamente tanto los ejemplos como el arranque local; no hay una dependencia entre ambos.

Para preparar ejemplos sin arrancar clientes:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo -- --LocalRobots:AutoStart false
```

Para arrancar los clientes de tu base habitual sin añadir ejemplos:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api -- --LocalRobots:AutoStart true
```

El arranque automático hace un intento por robot; los problemas quedan en el registro del servidor y se pueden reintentar desde Robots. No duplica procesos propios vivos ni sustituye un cliente que ya comunica. Requiere `dotnet`, el cliente compilado y una dirección interna utilizable (HTTP de bucle local o HTTPS válido). La carga se exige al preparar por primera vez un registro como cliente local, no al reanudarlo. En Production se usan clientes externos con HTTPS.

## Persistencia y actualización desde una versión anterior

Las rutas relativas se resuelven desde el directorio de contenido del servidor: con `dotnet run`, la base habitual está en `src/Switchyard.Api/data/switchyard.db`. SQLite puede crear archivos `-wal` y `-shm`; están excluidos de Git. `--no-build` reutiliza la compilación anterior: recompila cuando cambies C#.

La base existente **no se mueve, vacía ni restablece** al actualizar. Si antes contenía la demostración, sus almacenes y cuentas seguirán ahí al abrir el perfil normal; desactivar la preparación no borra ejemplos anteriores. Los robots anteriores se conservan como externos para evitar arrancar duplicados en el servidor. Si quieres prepararlos como locales, colócalos en carga y conéctalos individualmente una vez desde sus fichas. Los clientes externos existentes mantienen sus credenciales. Para empezar limpio utiliza otra ruta y configura su administrador; no borres la base anterior.

El nuevo perfil Demo utiliza otra base por defecto. Si quieres seguir presentando los datos que ya tenías, usa el perfil normal con arranque local o indica explícitamente la ruta anterior. El marcador de preparación antiguo se respeta: no se duplican zonas ni robots. Los registros de versiones anteriores a los almacenes siguen migrando al almacén 1; una base nueva ya no recibe un almacén vacío implícito.

Para otra prueba aislada, sin borrar datos:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo -- --Database:Path data/otra-demo.db --urls http://localhost:5081
```

Abre ahora <http://localhost:5081>. No reutilices cuentas públicas de demostración en una instalación de empresa.

## Contratos y clientes

La API requiere autenticación. Las personas usan una cookie y un token antifalsificación para escrituras. Los robots usan su credencial Bearer y únicamente pueden ejecutar su propio trabajo. Las peticiones anónimas de ejemplos anteriores ya no son válidas.

`GET /api/tasks?warehouseId=ID` conserva todos los estados. La web muestra pendientes/asignadas en Tareas y completadas en Historial. Los IDs antiguos siguen siendo válidos; el alta web genera el ID y pide un nombre. Los clientes que omiten `warehouseId` siguen usando 1: ese almacén debe existir.

La antigua ruta `/api/warehouses/{id}/demo` se retira. La conexión conjunta usa `POST /api/warehouses/{id}/connections`; los estados se consultan en las rutas habituales de robots y actividad. El protocolo de trabajo de los clientes .NET se conserva. Las fichas añaden desconexión y reinicio local, revocación externa y estados de ejecución; consulta la [entrega 25](funcionalidades/25-red-y-ciclo-de-vida.md).

## Comprobar el proyecto

```bash
dotnet build Switchyard.sln --configuration Release
dotnet test Switchyard.sln --configuration Release --no-build
dotnet format Switchyard.sln --verify-no-changes --no-restore
```

La suite usa bases temporales y sesiones reales. Las instrucciones para Chromium, procesos reales y accesibilidad están en [tests/browser/README.md](../tests/browser/README.md).

## Si algo no arranca

- **No aparece la web:** revisa la dirección que imprime la API y si el puerto está ocupado.
- **No se inicia un cliente local:** compila la solución, comprueba `dotnet`, Development y las direcciones que imprime la API. La primera preparación local necesita carga; las reanudaciones conservan la posición. Un error o falta de respuesta se indica en la ficha; consulta también el registro del servidor.
- **El robot parece conectado después de una caída brusca:** la señal puede seguir vigente hasta quince segundos. Espera a que caduque antes de recolocar o reconectar. La API detecta las salidas de sus propios procesos sin esperar ese plazo. Un cierre normal conserva la intención de reanudarlos; una desconexión desde la ficha la suspende.
- **No puedes entrar con una cuenta de ejemplo:** comprueba el perfil, Development, `Demo:Enabled`, la base configurada y si cambiaste o desactivaste esa cuenta. Reiniciar no restablece contraseñas.
- **El robot recibe 401:** falta su credencial, se ha rotado, se ha revocado o es de otra instalación. El cliente termina; genera otra desde su ficha si quieres autorizarlo de nuevo.
- **Desde otro equipo no carga o falla el certificado:** usa HTTPS, el nombre incluido en el certificado y la confianza preparada en ese dispositivo; sigue [red local](red-local.md). No desactives la validación TLS.
- **403:** la identidad no tiene permiso sobre esa operación o almacén.
- **La tarea espera:** comprueba que existe un cliente automático libre y colocado en ese almacén, y que la ruta no está bloqueada. Las tareas asignadas esperan a su propio robot.
- **No sabes si se guardó una tarea:** actualiza antes de repetir. La creación aún no tiene una clave de idempotencia; repetirla puede crear otra tarea.

No se ha probado la interfaz de Visual Studio en este Mac. Carlos puede verificar el recorrido del IDE durante la revisión; las instrucciones están en [Visual Studio](visual-studio.md).
