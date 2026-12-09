# Abrir la aplicación y preparar la exposición

Necesitas el SDK .NET 10 y un navegador. La web y SQLite forman parte del proyecto; no hay que iniciar otro servidor de frontend o de base de datos. Para trabajar desde terminal, todas las instrucciones están en [comandos](comandos.md).

## En Visual Studio

1. Abre `Switchyard.sln` en Visual Studio para Windows compatible con .NET 10 y la carga de trabajo de ASP.NET/web.
2. Establece **Switchyard.Api** como proyecto de inicio. Compila la solución desde el menú Compilar.
3. Elige el perfil **Switchyard.Demo** para ensayar con ejemplos, o **Switchyard.Api** para tus propios datos.
4. Inicia con F5 para depurar o Ctrl+F5 sin depuración. El panel local está en <http://localhost:5080>.
5. Entra con una [cuenta de ejemplo](acceso-y-roles.md#cuentas-de-demostración), o con el administrador que preparaste para la instalación normal.

Con el servidor iniciado, abre [Swagger UI](http://localhost:5080/swagger/) para explorar y ejecutar las operaciones de los controladores con esa misma sesión. [Ejercicio para la exposición](api.md#swagger-y-una-práctica-sin-terminal).

Contracts y Tests no son proyectos de inicio. El perfil Demo puede lanzar tres procesos robot por separado. Para depurarlos, adjunta el depurador al proceso correspondiente; para depurar uno iniciado por ti, configura Robot como segundo ejecutable con el ID, dirección y credencial de su ficha. Los valores y argumentos se preparan en la configuración **local**, siguiendo [clientes robot](comandos.md#clientes-robot), nunca con tokens en un perfil compartido.

La compilación y las pruebas funcionan en Windows, Linux y macOS según la CI del proyecto y las verificaciones de cada PR. Eso no equivale a haber comprobado cada clic de tu versión de Visual Studio; verificad juntos el recorrido del IDE antes de la exposición.

## Dos perfiles, las mismas funciones

| Perfil | Datos y comportamiento inicial |
| --- | --- |
| Switchyard.Api | Base habitual `data/switchyard.db`, sin ejemplos ni robots lanzados por defecto. Necesita configurar el primer administrador si no hay usuarios. |
| Switchyard.Demo | Base `data/demo.db`, preparación opcional de almacén y cuentas de ejemplo, y arranque local activado expresamente. |

Ambos ofrecen HTTP local en 5080 y HTTPS en todas las interfaces IPv4 en 7080. Para otro dispositivo hay que preparar la [red y confianza del certificado](red-local.md). Los perfiles comparten puertos: no los abras simultáneamente sin una configuración de ensayo con otros puertos.

La base relativa se resuelve desde el directorio de contenido del servidor; al iniciar el proyecto API de la forma habitual queda bajo `src/Switchyard.Api/data`. Si publicas o ejecutas desde otro contexto, comprueba esa raíz. No confundas una base distinta con pérdida de datos.

## Configuración que conviene conocer

| Clave | Qué decide |
| --- | --- |
| `Database:Path` | Archivo persistente. Cambiarlo elige otra base, no mueve la anterior. |
| `Bootstrap:AdminEmail` / `Bootstrap:AdminPassword` | Primera cuenta, solo si aún no hay usuarios. Una configuración parcial o inválida falla con explicación. |
| `Demo:Enabled` | Preparar ejemplos una vez, solo en Development. |
| `LocalRobots:AutoStart` | Intentar iniciar los locales habilitados al arrancar en Development. Independiente de los ejemplos. |
| `Kestrel:Certificates:Default:Path` / `Password` | Certificado propio, si el entorno necesita uno distinto al de desarrollo. |

Las variables de entorno equivalentes, los secretos de desarrollo y las variantes de arranque están en [comandos](comandos.md). No hay credenciales de empresa en los perfiles compartidos.

## Escenario corto para presentar

1. Abre el almacén preparado: dos estanterías, recepción, expedición, tres cargadores y tres robots. Explica que son datos iniciales opcionales.
2. En Actividad comprueba la comunicación. En Robots identifica nombre, ID, modo de asignación y controles del cliente.
3. Crea una tarea desde Tareas. En el escenario nuevo, fila 2 columna 1 y fila 2 columna 2 permiten un recorrido corto; comprueba el plano si lo habéis editado.
4. Sigue el movimiento y el aviso; después muestra la entrega en Historial. Enseña la petición del navegador y el método de la API correspondiente.
5. Para demostrar pausa/reanudación, prepara una ruta más larga con un robot manual, asígnasela, desconecta a mitad y vuelve a conectarlo. Se conservan posición y tarea.
6. Cambia a una sesión de empleado y enseña lo que puede hacer y lo que no. Para demostrar autorización, inspecciona una petición rechazada, no solo botones ocultos.
7. Si se presenta paralelismo, prepara al menos dos tareas asignadas con coordenadas y robots colocados. Una sola ruta no activa el bucle paralelo.

Los [ejercicios de defensa](defensa.md#ensayo-por-parejas) desarrollan estos recorridos. Ninguno exige borrar la base o restablecer el almacén entre pruebas.

## Qué se conserva al actualizar

Almacenes, zonas, robots, tareas, cuentas y eventos permanecen en SQLite. El inicializador migra sin vaciar los datos y la preparación de ejemplos respeta el marcador anterior. Una base antigua puede contener ejemplos aunque el perfil normal ya no los prepare; desactivar la demo no los elimina.

Los registros anteriores a los almacenes se vinculan al almacén de respaldo 1; una base nueva no lo crea implícitamente. Los robots anteriores al tipo de cliente se consideran externos para no apropiarse de procesos de otros equipos. Si queréis gestionarlos localmente, preparadlos desde sus fichas. El arranque conjunto solo toma locales habilitados y no deshace paradas voluntarias.

## Si algo no sale como esperabas

| Síntoma | Qué comprobar |
| --- | --- |
| No abre la página | API iniciada, puerto y dirección correctos, certificado disponible y ausencia de otra instancia ocupando el puerto. |
| No hay almacenes | Puede ser una instalación normal nueva. Entrar como administrador y crear el primero, o elegir conscientemente la base de ejemplos. |
| No entra una cuenta de demo | Perfil, base, entorno y si la cuenta fue editada o desactivada. Reiniciar no restablece contraseñas. |
| Conectar no está disponible | Permiso, Development, cliente compilado y dirección interna utilizable. Un externo conectado se gestiona primero en su equipo o revocando su acceso. |
| Falta carga inicial | La primera preparación local necesita una zona charging; las reanudaciones locales conservan su posición. |
| Hay tarea pero no movimiento | Cliente vivo, asignación, modo, posición y camino libre. Una tarea asignada espera a su robot. |
| Sale 401 / 403 | Identidad inválida / falta de permiso. Una credencial revocada no se arregla refrescando el mapa. |
| La depuración parece bloquear todo | Una pausa dentro de una transacción retiene el escritor; otros clientes pueden agotar su espera. |
| Una lista muestra datos viejos | Mensaje de conexión, pestaña visible y respuesta HTTP. La web conserva el último resultado cuando falla una consulta. |
| Falla desde otro dispositivo | Nombre del certificado, confianza del dispositivo, HTTPS, DNS y cortafuegos de la LAN. [Guía de red](red-local.md). |
