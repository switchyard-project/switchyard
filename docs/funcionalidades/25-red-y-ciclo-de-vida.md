# 25 · Red segura y ciclo de vida de los robots

Issue: [#64](https://github.com/switchyard-project/switchyard/issues/64). Uso diario: [red local](../red-local.md), [ejecución](../ejecucion.md) y [acceso y roles](../acceso-y-roles.md).

La dirección de un navegador ya no condiciona el lanzador de robots. Los perfiles de Desarrollo ofrecen HTTPS por red y mantienen el acceso local. Cada ficha permite gestionar el cliente que corresponde al robot, sin confundir «registro guardado», «proceso vivo» y «comunicación reciente».

## Qué se ha corregido

- El lanzador rechazaba escuchas con comodines y solo buscaba una URL HTTP de localhost. Ahora normaliza las direcciones de escucha y admite HTTPS; nunca usa el Host de una petición para decidir dónde enviar una credencial.
- El arranque conjunto trataba cualquier registro como candidato a un proceso local. Ahora solo inicia clientes preparados como locales cuyo acceso siga habilitado.
- No había parada persistente ni reinicio. Se puede detener y reanudar un cliente local manteniendo su posición y tarea. Los externos conservan su ejecución independiente y se pueden desautorizar.
- Una salida de proceso se confundía con una comunicación todavía vigente hasta agotar el umbral. La instancia registra las salidas de sus propios procesos, comprueba que el aviso corresponde al proceso actual y muestra fallos o falta de respuesta.
- Emitir credenciales externas mientras vivía el proceso local podía invalidarlo silenciosamente. Ahora esa operación requiere detener antes el cliente local.
- Una señal tardía podía volver a presentar como conectado un robot suspendido. Las escrituras de señal y las lecturas de disponibilidad respetan la suspensión.
- Un correo o contraseña inicial inválidos podían dejar una instalación inaccesible sin explicación. Bootstrap utiliza las validaciones del alta de usuarios y falla con un mensaje de configuración, sin guardar una cuenta inutilizable ni imprimir la contraseña.

## Estado persistido y estado observado

Se añaden dos columnas a `robots`, conservando los registros y las relaciones existentes:

| Campo | Qué significa |
| --- | --- |
| `client_kind` (`external` / `local`) | Indica si el robot está preparado para un cliente externo o para el lanzador de esta instalación. Es independiente del modo manual/automático de asignación. |
| `connection_enabled` | Guarda si su acceso está habilitado. Una desconexión deliberada lo desactiva; un nuevo inicio individual o una nueva credencial externa lo habilita. |

Los registros anteriores se migran como externos: no podemos deducir a qué equipo pertenecían. Para preparar uno como local, usa **Conectar robot** una vez; esa preparación inicial exige una posición en carga. Las reconexiones de un cliente ya preparado como local mantienen su posición. No se ha añadido una batería porcentual ni se infiere que un robot externo esté sin energía.

Los ejemplos nuevos pueden describir sus tres clientes como locales, igual que cualquier dato de robot. La demo no tiene una lista de procesos especial, un servicio propio ni permisos distintos. Los ejemplos ya existentes conservan sus IDs y siguen la migración prudente anterior.

`RobotResponse` mantiene sus campos previos y añade `clientKind`, `connectionEnabled` y la descripción de ejecución de las rutas de Robots. `connectionState` puede ser `starting`, `online`, `offline`, `stopped`, `failed`, `unresponsive` o `suspended`. `localProcessRunning` indica un proceso propio vivo; `localControlAvailable` informa de la disponibilidad del lanzador. Estos últimos se calculan, no se guardan en SQLite. Actividad sigue usando las señales de su instantánea, sin mezclar lecturas de procesos en el cálculo paralelo.

Una señal reciente no prueba que una máquina esté sana. Para un cliente externo, sin proceso observable, la ausencia se detecta por el umbral de comunicación. No se presenta la revocación como una confirmación de que su proceso remoto ha terminado.

## Operaciones y permisos

| Ruta | Comportamiento |
| --- | --- |
| `POST /api/robots/{id}/connection` | Prepara o reanuda un proceso local; no duplica uno propio vivo. Rechaza apropiarse de un cliente que ya comunica. |
| `DELETE /api/robots/{id}/connection` | Suspende el acceso, revoca la credencial y detiene el proceso si pertenece a esta API. La repetición es idempotente. Conserva tarea y posición. |
| `POST /api/robots/{id}/restart` | Para un cliente local, confirma la parada anterior antes de iniciar otro. Puede retomar una ruta fuera del cargador. Rechaza clientes externos. |
| `POST /api/robots/{id}/credential` | Habilita acceso externo y sustituye la credencial anterior. Rechaza hacerlo mientras haya un proceso local vivo. |
| `POST /api/warehouses/{id}/connections` | Intenta conectar los locales habilitados de ese almacén. No adopta externos ni anula paradas voluntarias. Puede informar de errores parciales. |

Las escrituras exigen administrador o gestor del almacén, además de antifalsificación. Empleados y credenciales de robot no pueden gestionar procesos ni emitir credenciales. Se conservan 200 para operaciones aceptadas, 409 para conflictos o limitaciones, 404 para recursos inexistentes y 401/403 para autenticación/permisos. La nueva credencial sigue mostrándose una sola vez.

**Revocar un cliente externo** impide sus siguientes peticiones autenticadas. El cliente .NET de este repositorio termina al recibir 401 y explica que necesita una credencial válida. El servidor no envía órdenes al sistema operativo remoto. Tras emitir una nueva credencial, se inicia el proceso en su equipo con ella.

## Recorrido del código

1. `SecuritySetup.UseTransportSecurity` se ejecuta antes de los archivos estáticos y la autenticación. Rechaza HTTP fuera del bucle local de Desarrollo; HTTPS mantiene cookies Secure. Los encabezados de proxy no alteran la decisión.
2. `AccessFilter` mantiene los permisos del controlador Robots y el almacén correspondiente. No se añade una excepción para el lanzador o los datos de ejemplo.
3. `LocalRobotFleet` serializa conexión, parada, reinicio, emisión de credenciales externas y colocación mediante el mismo `lock`. Sus métodos son operaciones concretas; no hay una interfaz genérica de dispositivos o un supervisor nuevo.
4. `AccountRepository.SuspendRobot` actualiza la intención, elimina la credencial y marca la señal como offline en una transacción. Registra un aviso de suspensión solo al cambiar desde habilitado. `IssueRobotToken` sustituye el hash, habilita el acceso y actualiza el tipo y la señal en otra transacción.
5. `StartRobot` inicia el ejecutable fijo compilado con `ProcessStartInfo`. Pasa el token por el entorno, sin shell, comandos de usuario ni direcciones tomadas de una petición web.
6. `GetClientAddress` prefiere HTTP de bucle local; transforma los comodines de escucha en destinos utilizables y, si no hay esa opción, utiliza una escucha HTTPS. La validación TLS sigue en HttpClient. No se añade una URL de cliente duplicada en configuración.
7. `RecordExit` solo modifica la señal si el proceso saliente sigue siendo el registrado para ese robot. Un aviso atrasado no pisa el estado de un reemplazo o de un cliente externo. `StopProcess` espera de forma acotada la confirmación de salida antes de permitir otro inicio y libera los handles.
8. `robot-card.js` muestra los controles y estados dentro de cada ficha. No permite recolocar un proceso propio vivo aunque aún no haya comunicado; la API vuelve a comprobarlo. El navegador nunca ejecuta el recorrido del robot.

La primera preparación local exige carga; una reanudación no exige volver a transportar el robot a su cargador. Es una regla de preparación de la simulación, no una política de energía para maquinaria física.

## Arranque y cierre

`LocalRobots:AutoStart=true` hace un intento por cada robot local habilitado después de que la API escuche. Se revalida la intención bajo el bloqueo para no anular una parada concurrente. La opción sigue independiente de `Demo:Enabled`. Un cierre normal detiene los hijos propios sin suspender su intención: así pueden reanudarse en el siguiente arranque cuando esa opción esté activada.

Se conserva la restricción del lanzador a **Development**. Abrir la interfaz desde la LAN no elimina ese límite ni cambia el equipo donde se crean procesos. Production conserva clientes externos con HTTPS; convertir el servidor web en supervisor de procesos de producción no está justificado por este proyecto.

No hay reinicios automáticos continuos ni promesa de alta disponibilidad. Si el arranque falla, se muestra el error o se registra el rechazo y se puede reintentar. Una caída brusca del servidor no equivale a un cierre ordenado: la detección de clientes externos o señales antiguas conserva el umbral habitual. El `lock` protege una instancia de API, no varias réplicas.

## Concurrencia y alcance de la parada

La exclusión local evita arrancar dos procesos propios a la vez, recolocar durante un inicio o entregar credenciales externas mientras vive el proceso local. SQLite conserva las transacciones de movimiento y las restricciones de ocupación. Los pasos y el regreso a carga comprueban también que el acceso esté habilitado dentro de sus transacciones; las señales tardías no reactivan una suspensión.

Una revocación no cancela mágicamente una petición ya autorizada. Una operación que ganó la transacción antes de la parada puede haberse completado; su estado se conserva. No se presenta esta API como una parada de emergencia física ni como un protocolo de exclusión entre varios coordinadores.

## Revisión del resto de la arquitectura

| Área revisada | Decisión |
| --- | --- |
| Cookies, roles y permisos por almacén | Se conserva la validación del servidor en cada petición y la revocación por versión. HTTPS se exige antes de autenticar por red. |
| Contratos y clientes .NET | Se mantienen HTTP/JSON y procesos independientes. El cliente rechaza HTTP remoto y redirecciones, y explica la revocación. |
| Tareas, posiciones y SQLite | Se conservan las transacciones de escritura, validación de ocupación e idempotencia de pasos; no se añade ORM, repositorio genérico ni cola. |
| BFS y rutas paralelas | Se conserva la instantánea de lectura y los datos separados por cálculo. Las rutas previstas no se convierten en reservas de espacio. |
| Eventos y monitor | Se mantienen los disparadores de tareas y el umbral de comunicación. La salida conocida de un hijo añade información sin sustituir el seguimiento de externos. |
| Web y refresco | Se conserva el transporte común y la identidad de las fichas. Las dos esperas de refresco tras una mutación evitan que una consulta anterior oculte su resultado; no se han eliminado como si fueran llamadas intercambiables. |
| Recursos | Se conservan conexiones SQLite con using, procesos identificados por su propietario y cierre acotado. Una parada no confirmada se informa y no autoriza a duplicar el proceso. |

Siguen pendientes reservas temporales, resolución de interbloqueos y reasignación tras fallos. El historial de tareas requeriría paginación si creciera mucho; la gestión de claves, copias, certificados y límites operativos depende del despliegue. Son límites reales, no componentes que haya que inventar en esta entrega.

## Comprobaciones y preguntas para la defensa

Las pruebas .NET comprueban migraciones, suspensión persistente, credenciales antiguas, señales tardías, permisos, antifalsificación, Production, direcciones comodín y validación de Bootstrap. La prueba HTTPS utiliza Kestrel real y un certificado temporal: el cliente sin confianza falla, mientras que el cliente con la raíz de prueba y validación de nombre puede autenticarse y reclamar trabajo. No instala confianza global ni desactiva TLS en la aplicación. La prueba reimporta su certificado temporal con `X509CertificateLoader.LoadPkcs12` y lo libera con `using`, porque Schannel de Windows necesita acceder a su contenedor de clave durante TLS; es una [limitación documentada de las claves efímeras](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-troubleshooting#handshake-failed-with-ephemeral-keys).

Chromium conecta clientes contra una escucha comodín, comprueba llamadas concurrentes de conexión, reinicia durante una ruta, detiene y reanuda fuera de carga y verifica que se conserva la tarea. Un proceso externo real termina al revocar su credencial. La prueba de arranque conserva un robot suspendido y un registro externo sin lanzarlos. También se comprueba el rechazo real de HTTP por una interfaz de red disponible.

- **¿Por qué HTTPS si estamos en una LAN?** Las cookies y credenciales también necesitan protección frente a otros equipos de esa red.
- **¿Por qué hace falta preparar certificados una vez?** Escuchar en una interfaz no demuestra la identidad del servidor. Esa confianza pertenece a cada dispositivo y no debe saltarse desde el código.
- **¿Desconectar borra o libera al robot?** No. Conserva posición y tarea; su celda sigue ocupada.
- **¿Qué diferencia hay entre manual/automático y local/externo?** Lo primero decide cómo recibe trabajo; lo segundo indica quién inicia y controla su proceso.
- **¿Por qué no iniciar automáticamente todos los registros?** Algunos pertenecen a otros equipos y otros fueron detenidos expresamente.
- **¿Cuántos coordinadores admite el bloqueo?** Uno. La distribución actual está entre servidor y clientes; escalar el servidor exigiría otro diseño y nuevas pruebas.
