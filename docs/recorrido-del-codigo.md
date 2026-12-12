<p align="center">
  <img src="assets/headers/system.svg" alt="Switchyard · El sistema" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Seguir una acción con el código delante

Empieza por una acción que puedas repetir. Por ejemplo, al registrar **Reparto norte**, comprueba qué envía el navegador, quién valida el nombre y en qué momento aparece una fila en la base de datos.

[Registro](#registrar-un-robot) · [Tareas](#crear-asignar-y-completar-una-tarea) · [Permisos](#inicio-de-sesión-y-cambio-de-permisos) · [Plano](#dibujar-editar-o-borrar-una-zona) · [Conexión](#conectar-o-desconectar-desde-una-ficha) · [Rutas](#consultar-actividad-y-paralelismo)

Si llegas a un método desconocido, localiza primero qué proceso lo ejecuta y quién lo llama. Mira qué recibe, qué modifica y qué devuelve cuando algo falla. Después busca [una prueba que reproduzca ese caso](pruebas.md).

## Preparar el depurador

Inicia **Switchyard.Api** con depuración en Visual Studio. Para JavaScript usa las herramientas del navegador: **Sources/Depurador** para parar y **Network/Red** para ver peticiones. Son dos depuradores porque son dos procesos distintos. Para entrar en `AutomaticWorker`, adjunta el depurador al proceso **Switchyard.Robot** correspondiente, o inicia ese proyecto como segundo proceso con su configuración local. Mientras la API está en pausa, los clientes independientes pueden seguir intentando contactar con ella.

Trabaja con la base de ejemplos o una base de ensayo. Un punto de interrupción en una transacción de escritura puede bloquear otras operaciones; el cliente HTTP puede agotar sus diez segundos y el monitor puede interpretar la pausa como pérdida de comunicación. Para estudiar una ruta con calma, deja un solo robot y desactiva los puntos de interrupción que no uses.

Busca los métodos por nombre. Si inicias el cliente desde Visual Studio como segundo proyecto, prepara el identificador, la dirección del servidor y la credencial en tu configuración local. Consulta los [argumentos del cliente](comandos.md#clientes-robot).

## Registrar un robot

Entra como gestor o administrador, abre Robots y escribe «Reparto norte».

```mermaid
sequenceDiagram
    actor P as Gestor
    participant W as Navegador
    participant S as Seguridad ASP.NET Core
    participant C as RobotsController
    participant R as RobotRepository
    participant DB as SQLite
    P->>W: Solicitar alta con nombre
    W->>S: POST /api/robots + JSON + cookie + CSRF
    S->>S: Autenticar, validar modelo y permisos
    S->>C: Register(request)
    C->>C: Comprobar almacén y generar ID
    C->>R: TryAdd(robot)
    R->>DB: INSERT con parámetros
    DB-->>R: Número de filas afectadas
    R-->>C: true
    C-->>W: 201 + Location + RobotResponse
    W->>S: GET /api/robots?warehouseId=...
    S-->>W: Lista actual
    W-->>P: Mostrar ficha
```

| Orden | Punto de interrupción | Qué observar |
| --- | --- | --- |
| 1 | [collection-panel.js](../src/Switchyard.Api/wwwroot/collection-panel.js), `submit`, antes de `create(data)` | `FormData`, `isSubmitting`, prevención del envío HTML normal y de dobles pulsaciones. |
| 2 | [dashboard.js](../src/Switchyard.Api/wwwroot/dashboard.js), callback `create`; después [robot-api.js](../src/Switchyard.Api/wwwroot/robot-api.js), `registerRobot` | Nombre y `warehouse.id`. La interfaz envía nombre; no inventa el ID. |
| 3 | [http-client.js](../src/Switchyard.Api/wwwroot/http-client.js), `requestJson`, en `fetch` | Método POST, cuerpo JSON, antifalsificación y URL. La cookie viaja con la petición del mismo origen. |
| 4 | [AccessFilter.cs](../src/Switchyard.Api/Security/AccessFilter.cs), `OnActionExecutionAsync` | Identidad, rol, argumento `RegisterRobotRequest` y almacén. En el caso normal se permite llegar a la acción. |
| 5 | [RobotsController.cs](../src/Switchyard.Api/Controllers/RobotsController.cs), `Register`, antes y después de `TryAdd` | Existencia del almacén, `Guid`, nombre recortado y fecha UTC. No se crea un proceso robot. |
| 6 | [RobotRepository.cs](../src/Switchyard.Api/Data/RobotRepository.cs), `TryAdd`, en `ExecuteNonQuery` | SQL, valores de parámetros y resultado de una fila. La conexión pertenece a esta operación. |
| 7 | `Register`, en `CreatedAtAction` | 201, cabecera Location hacia `GetById` y JSON; no se ejecuta una redirección del navegador. |
| 8 | `submit`, al recibir `record`, y `loadRecords`/`render` | Mensaje, formulario limpio y nueva consulta. Se espera una lectura anterior para que no oculte el alta recién hecha. |

**Si no se alcanza la parada del controlador:** abre [RegisterRobotRequest.cs](../src/Switchyard.Contracts/RegisterRobotRequest.cs) y la respuesta en Red. `[ApiController]` puede rechazar el modelo antes de la acción. Antifalsificación y transporte también se ejecutan antes. El ID antiguo sigue permitido por compatibilidad cuando no se envía nombre; la credencial de robot no tiene permiso de registro.

**Comprobación:** registra dos veces el mismo nombre: son identidades distintas, no una prueba de conflicto por ID. Para la concurrencia del identificador antiguo, abre [RobotRegistrationTests.cs](../tests/Switchyard.Tests/RobotRegistrationTests.cs). No confundas nombre duplicado con clave primaria duplicada.

## Crear, asignar y completar una tarea

| Tramo | Dónde parar | Qué observar |
| --- | --- | --- |
| Elegir celdas | [task-locations.js](../src/Switchyard.Api/wwwroot/task-locations.js), callback de `drawPlan` y `read` | `selections.pickup/destination`, coordenadas exactas y etiquetas. Pulsar una estantería elige un acceso transitable, no su interior. |
| Preparar alta | [tasks-dashboard.js](../src/Switchyard.Api/wwwroot/tasks-dashboard.js), callback `create`; [task-api.js](../src/Switchyard.Api/wwwroot/task-api.js), `createTask` | `warehouseId`, etiquetas y dos celdas. |
| Validar petición | [TransportTasksController.cs](../src/Switchyard.Api/Controllers/TransportTasksController.cs), `Create` y `HasValidRoute` | Ninguna celda permite el formato descriptivo antiguo; una sola se rechaza; dos deben estar dentro del almacén. |
| Guardar la nueva orden | [TransportTaskRepository.cs](../src/Switchyard.Api/Data/TransportTaskRepository.cs), `Create`, en `ExecuteScalar` | INSERT condicionado a no cubrir estanterías y respuesta de `RETURNING`. El alta predeterminada queda pendiente. Con `manualRobotId` se ejecuta también `Assign` antes de confirmar la transacción. |
| Asignar desde web | [task-assignment.js](../src/Switchyard.Api/wwwroot/task-assignment.js); controlador `Assign`; repositorio `Assign` | Misma tarea, robot libre y mismo almacén. El UPDATE comprueba y escribe; no se decide con una lista antigua del navegador. |
| Solicitar trabajo | [AutomaticWorker.cs](../src/Switchyard.Robot/AutomaticWorker.cs), `RunAsync`; [RobotApiClient.cs](../src/Switchyard.Robot/RobotApiClient.cs), `ClaimTaskAsync` | Petición de otro proceso con Bearer. La respuesta puede ser 204. |
| Repartir automáticamente | Controlador `Claim`; repositorio `Claim`, `ReadAssignmentMap` y `GridPath.FindNearest` | Primero se devuelve una tarea propia ya asignada. Si no, el modo y los candidatos determinan el reparto. Puede asignarse a otro robot más cercano. |
| Confirmar movimiento | `AdvanceTaskAsync`; [TaskMovementController.cs](../src/Switchyard.Api/Controllers/TaskMovementController.cs), `Advance`; [TaskMovementRepository.cs](../src/Switchyard.Api/Data/TaskMovementRepository.cs), `Advance` | ID de tarea, identidad, paso solicitado, posición, obstáculos, recogida y entrega. |
| Mostrar resultado | [activity.js](../src/Switchyard.Api/wwwroot/activity.js), `refresh`; [history.js](../src/Switchyard.Api/wwwroot/history.js) | El navegador consulta el estado confirmado. Historial consulta `GetHistory`, que une tareas, robots y eventos de finalización. |

### Dentro de un paso

Pon la parada en `ReadMovement`, después en `GridPath.FindNext` y finalmente en `transaction.Commit()` de `TaskMovementRepository.Advance`.

1. La transacción de escritura comienza **antes** de leer posición y obstáculos.
2. Se comprueba que la tarea pertenece al robot habilitado, tiene coordenadas y el paso está en orden.
3. Un paso ya aplicado devuelve el estado actual sin mover de nuevo; uno futuro que salta el siguiente se rechaza.
4. Se elige recogida o entrega según `PickedUp`. BFS calcula el siguiente movimiento con el plano de esa operación.
5. Se guardan posición, paso y estado de tarea juntos. Alcanzar el destino tras recoger completa la tarea.
6. Después de volver al controlador se actualiza la señal/evento. Las señales no forman una transacción única con todos los demás cambios.

Si no hay camino, no se avanza a ciegas: se devuelve `blocked`. Hay un caso sutil: al reconocer que el robot ya estaba en recogida, puede guardarse ese progreso lógico aunque la siguiente celda esté bloqueada. **Un paso de protocolo no siempre equivale a un metro recorrido.**

## Inicio de sesión y cambio de permisos

| Punto | Datos que interesa observar |
| --- | --- |
| [login.js](../src/Switchyard.Api/wwwroot/login.js), envío del formulario | Correo, petición CSRF previa y tratamiento de errores; evita registrar contraseñas en los diagnósticos. |
| [AuthController.cs](../src/Switchyard.Api/Controllers/AuthController.cs), `Login` | Datos recibidos, resultado de `Verify` y creación de la cookie con `SignInAsync`. |
| [AccountRepository.cs](../src/Switchyard.Api/Security/AccountRepository.cs), `Verify` | Búsqueda por correo y comprobación con `PasswordHasher`; no compara contraseñas en texto claro. |
| [SecuritySetup.cs](../src/Switchyard.Api/Security/SecuritySetup.cs), `OnValidatePrincipal` | Estado activo y versión de cuenta; rol refrescado desde almacenamiento. |
| [AccessFilter.cs](../src/Switchyard.Api/Security/AccessFilter.cs) | Autenticado no implica autorizado sobre cualquier almacén. |
| [UsersController.cs](../src/Switchyard.Api/Controllers/UsersController.cs), `Save`; repositorio `Save` | Cuenta y asignaciones se actualizan en una transacción. Cambiar rol no aumenta la versión; contraseña o estado activo sí. |
| [session.js](../src/Switchyard.Api/wwwroot/session.js), `readSession` y `applySession` | La web actualiza controles; el permiso real lo ha aplicado ya la API. |

Prueba con dos navegadores: un administrador retira un almacén al gestor y el segundo navegador pierde acceso sin necesitar borrar cookies manualmente.

## Dibujar, editar o borrar una zona

El recorrido es [warehouse-map.js](../src/Switchyard.Api/wwwroot/warehouse-map.js) → [warehouse-dashboard.js](../src/Switchyard.Api/wwwroot/warehouse-dashboard.js) → [warehouse-api.js](../src/Switchyard.Api/wwwroot/warehouse-api.js) → [WarehousesController.cs](../src/Switchyard.Api/Controllers/WarehousesController.cs) → [WarehouseRepository.cs](../src/Switchyard.Api/Data/WarehouseRepository.cs).

Al dibujar, detén la ejecución en `pointerdown`, `pointerup`, `rectangleBetween` de [warehouse-geometry.js](../src/Switchyard.Api/wwwroot/warehouse-geometry.js) y en el callback `create` del formulario. Arrastrar cambia un borrador; **guardar** manda la petición. El formulario y el dibujo comparten ese rectángulo.

Para crear o editar, sigue `CreateZone/UpdateZone` hasta `SaveZone`. Mira la condición de límites, el solapamiento, los robots cubiertos y los puntos de tareas sin terminar. Para borrar, sigue `DeleteZone`: una zona que contiene recogida o destino pendiente no se borra. Renombrar una zona no equivale a mover sus límites.

La validación local ofrece una respuesta rápida, pero otra persona puede modificar el plano entre tanto. El SQL decide con los datos actuales. Las pruebas del navegador conservan el borrador cuando la operación es rechazada.

## Conectar o desconectar desde una ficha

En [robot-card.js](../src/Switchyard.Api/wwwroot/robot-card.js), para en el manejador del botón y en `perform`. Sigue `RobotsController.Connect/Disconnect/Restart` hasta [LocalRobotFleet.cs](../src/Switchyard.Api/LocalRobotFleet.cs).

En `StartRobot`, observa `_gate`, la posición, `ClientKind`, la dirección obtenida del servidor y `Process.Start`. El proceso nuevo comienza en **otro Program.cs**, el de Robot; no hay una llamada directa a `AutomaticWorker` desde la API. Mantén la credencial fuera de los registros y las capturas.

Al desconectar el cliente local, sigue `StopRobot`, `SuspendRobot` y `StopProcess`. Para revocar una credencial externa, sigue `RevokeCredential` y `RevokeExternalCredential`. El servidor comprueba el tipo de cliente bajo el bloqueo de la flota antes de suspender el acceso. Ambas operaciones conservan la tarea y la posición. `RecordExit` compara el objeto de proceso para no marcar como desconectado un reemplazo por una notificación atrasada.

## Consultar actividad y paralelismo

Recorre `activity.js.refresh` → `WarehousesController.GetActivity` → [WarehouseActivityRepository.cs](../src/Switchyard.Api/Data/WarehouseActivityRepository.cs), `Get`.

En `ReadSnapshot` observa la transacción de lectura que reúne almacén, zonas, robots y tareas. Al entrar en `CalculateRoute` esa lectura ya terminó. Cada cálculo copia los obstáculos y escribe en su índice de `routes`; `Parallel.ForEach` solo se utiliza cuando se solicita y hay más de una ruta candidata. Compara con el bucle secuencial usando el parámetro HTTP `parallel=false`.

No esperes ver movimiento al ejecutar `CalculateRoute`: solo devuelve previsiones para dibujar. El movimiento real vuelve a pasar por `TaskMovementRepository.Advance`.

## Editar o eliminar un recurso

1. Inicio y Robots abren `resource-dialog.js` con el ID del recurso. El formulario de edición y la confirmación de borrado identifican el registro. Ante un conflicto, el diálogo conserva lo introducido y muestra el motivo del servidor.
2. `requestJson` envía una única petición con la cookie y el token CSRF. `AccessFilter` restringe los almacenes al administrador y las operaciones de robot a la gestión del almacén correspondiente.
3. `WarehousesController` delega en `WarehouseRepository`. `RobotsController` delega el nombre en `RobotRepository` y el borrado en `LocalRobotFleet`, que coordina los procesos y la escritura en SQLite.
4. Tras la confirmación, el panel actualiza la lista. Las reglas de límites, referencias y transacciones se describen en [datos y concurrencia](datos-y-concurrencia.md#cambios-de-dimensiones-y-borrados).

---

<p align="center">
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="datos-y-concurrencia.md"><img src="assets/nav/data.svg" alt="Concurrencia" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
