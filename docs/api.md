<p align="center">
  <img src="assets/headers/system.svg" alt="Switchyard · El sistema" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <img src="assets/nav/api.svg" alt="API REST" height="36">
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# La API: recursos, mensajes y respuestas

Cada botón del panel que guarda un cambio envía una petición al servidor. Un robot usa el mismo servicio para consultar su trabajo y pedir el siguiente paso. El servidor responde con un código que indica el resultado y, cuando hace falta, con los datos en formato JSON.

[Probar una operación](#swagger-y-una-práctica-sin-terminal) · [Sesión](#sesión-y-usuarios) · [Almacenes](#almacenes-zonas-y-actividad) · [Robots](#robots) · [Tareas](#tareas-y-pasos)

## Leer una operación

En [RobotsController.cs](../src/Switchyard.Api/Controllers/RobotsController.cs), `[Route("api/robots")]` fija el prefijo y `[HttpPost]` asocia el método `Register` a POST. ASP.NET Core convierte el JSON en `RegisterRobotRequest` y aplica su validación. `[FromServices]` obtiene `LocalRobotFleet` de la inyección de dependencias, no del JSON.

Al registrar un robot en el almacén 1, el navegador envía estos datos a `POST /api/robots`.

```json
{
  "name": "Reparto norte",
  "warehouseId": 1
}
```

La respuesta correcta es **201 Created**, con `Location` hacia el recurso y un `RobotResponse`. Contiene identidad, nombre, fecha, almacén, modo, posición opcional, comunicación e información del cliente. El ID real lo genera la API. Sustituye siempre el almacén del ejemplo por uno al que tengas acceso.

## Identidad y errores comunes a las rutas

- Las personas usan cookie. Las escrituras requieren `X-CSRF-TOKEN`, obtenido con la cookie de antifalsificación correspondiente; también el inicio de sesión.
- Los robots envían `Authorization: Bearer …`. Solo pueden ejecutar las operaciones permitidas para **su** ID y tareas.
- Administrador: acceso global. Gestor: gestión en almacenes asignados. Empleado: lectura y creación de tareas en los suyos. [Permisos y código](acceso-y-roles.md).
- HTTPS es obligatorio por red y en Production. HTTP solo se admite en Desarrollo con conexión y Host de bucle local.

| Código | Interpretación práctica |
| --- | --- |
| 200 | Operación correcta con respuesta; no implica que un proceso recién iniciado ya haya comunicado. |
| 201 | Recurso creado; revisar el JSON y Location. |
| 204 | Correcto sin cuerpo: por ejemplo, sin trabajo disponible o borrado realizado. No intentar interpretar JSON vacío. |
| 400 | Modelo, coordenadas, paso, antifalsificación o transporte inválidos. Puede ocurrir antes de entrar al controlador. |
| 401 | Falta una identidad válida o la credencial dejó de valer. |
| 403 | Identidad válida sin permiso para esa operación o recurso. Puede aparecer antes del 404 de un controlador. |
| 404 | Recurso o combinación de tarea/robot no encontrada por esa operación. |
| 409 | Conflicto con el estado actual. No significa siempre «duplicado». Leer el mensaje. |
| 429 | Demasiados intentos de inicio de sesión desde la dirección observada. |
| 5xx | Fallo del servidor; una respuesta fallida no demuestra que ninguna escritura ocurriera. |

Algunas respuestas usan `Problem(...)` con `title`, `detail` y `status`; otras respuestas simples no llevan ese formato. `requestJson` tiene un mensaje alternativo si el cuerpo no se puede interpretar.

## Swagger y una práctica sin terminal

Arranca **Switchyard.Demo** desde Visual Studio y abre [Swagger UI](http://localhost:5080/swagger/) en el mismo navegador que el panel. Ambos perfiles de Visual Studio usan Development, el entorno que publica Swagger. Cada grupo corresponde a un controlador. Al desplegar una operación verás sus parámetros, el cuerpo JSON cuando lo admite y los códigos de respuesta.

### Consultar y crear un almacén

1. Inicia sesión en el panel como administrador de demo. También puedes iniciar sesión directamente en Swagger con **Auth → POST /api/auth/login → Try it out**. Introduce el correo y la contraseña de tu cuenta y pulsa **Execute**. [Cuentas de demo](acceso-y-roles.md#cuentas-de-demostración).
2. En **Warehouses → GET /api/warehouses**, pulsa **Try it out → Execute**. En **Server response** verás el código **200** y los almacenes a los que tienes acceso.
3. En **POST /api/warehouses**, pulsa **Try it out**, sustituye el ejemplo por el siguiente JSON y pulsa **Execute**. Usa un nombre nuevo cada vez que quieras crear un almacén.

   ```json
   { "name": "Almacén norte", "rows": 8, "columns": 8 }
   ```

4. Busca el código **201 Created**, el `id` del JSON y la cabecera `Location`. Introduce ese ID en **GET /api/warehouses/{id}** y ejecútalo. Si repites el mismo POST recibirás **409 Conflict** porque el nombre ya existe. Son peticiones reales que modifican la base del perfil elegido.

Para probar la edición y el borrado en un almacén de prueba, crea una zona con **POST /api/warehouses/{id}/zones**. Copia el campo `id` de la zona creada en el parámetro `zoneId` de sus operaciones **PUT** y **DELETE**. Para practicar la administración de cuentas, **Users → POST /api/users** muestra los campos del formulario. [Permisos y campos de cuenta](acceso-y-roles.md).

### Cómo se conecta con el código

ASP.NET Core obtiene las rutas y los modelos de los controladores. Swashbuckle los convierte en el [documento OpenAPI](http://localhost:5080/swagger/v1/swagger.json). Swagger UI lee ese documento y **Execute** envía una petición HTTP al mismo controlador que usa el panel. Por ejemplo, `[HttpPost]` publica la ruta de alta, `[ProducesResponseType<WarehouseResponse>(201)]` describe el resultado y `CreatedAtAction` construye la respuesta real. [Configuración](../src/Switchyard.Api/ApiDocumentation.cs) · [Controlador de almacenes](../src/Switchyard.Api/Controllers/WarehousesController.cs).

La sesión humana viaja en la cookie que gestiona el navegador. Antes de cada escritura, incluido el login, Swagger UI pide un token a `GET /api/auth/csrf` y lo envía en `X-CSRF-TOKEN`. Para probar como máquina, introduce la credencial en **Authorize → Robot** y ejecuta, por ejemplo, **GET /api/robots/{id}** con el ID de ese robot. El catálogo indica qué operaciones admiten esa identidad. El servidor comprueba los permisos y la pertenencia al recurso en cada petición. [Filtro de acceso](../src/Switchyard.Api/Security/AccessFilter.cs).

Las pruebas contrastan el catálogo con las operaciones que publica ASP.NET Core y verifican que Production no sirve Swagger. En Chromium se comprueban dos identidades: una persona inicia sesión, crea un almacén y lo consulta; un robot pide trabajo con su propia credencial. [Pruebas de arranque](../tests/Switchyard.Tests/StartupTests.cs) · [Pruebas de navegador](../tests/browser/warehouse-editor.test.cjs).

## Catálogo de rutas

Los identificadores `w`, `r`, `t`, `z` y `u` representan almacén, robot, tarea, zona y usuario. «Gestión» significa administrador o gestor autorizado. «Lectura» incluye empleado autorizado. La tabla resume el uso normal: el filtro también deja a los administradores y gestores autorizados invocar operaciones de trabajo que usamos con clientes robot; no son rutas exclusivas de máquina.

### Sesión y usuarios

Código: [AuthController](../src/Switchyard.Api/Controllers/AuthController.cs), [UsersController](../src/Switchyard.Api/Controllers/UsersController.cs), [AccessModels](../src/Switchyard.Api/Security/AccessModels.cs).

| HTTP y ruta | Método | Entrada o resultado | Permiso |
| --- | --- | --- | --- |
| GET `/api/auth/csrf` | `Csrf` | Token y cookie antifalsificación | Anónimo permitido |
| POST `/api/auth/login` | `Login` | `email`, `password`; cookie y usuario | Anónimo con antifalsificación; límite de intentos |
| GET `/api/auth/me` | `Me` | Usuario y almacenes autorizados | Persona autenticada |
| POST `/api/auth/logout` | `Logout` | Revoca sesiones de la cuenta; 204 | Persona autenticada |
| GET `/api/users` | `List` | Lista sin hashes de contraseñas | Administrador |
| POST `/api/users` | `Create` | `SaveUserRequest`; 200 con usuario | Administrador |
| PUT `/api/users/{u}` | `Update` | Cuenta y asignaciones; 200 | Administrador |

### Almacenes, zonas y actividad

Código: [WarehousesController](../src/Switchyard.Api/Controllers/WarehousesController.cs), [EventsController](../src/Switchyard.Api/Controllers/EventsController.cs).

| HTTP y ruta | Método | Entrada o resultado | Permiso |
| --- | --- | --- | --- |
| GET `/api/warehouses` | `GetAll` | Lista filtrada por acceso | Persona autenticada |
| POST `/api/warehouses` | `Create` | `name`, `rows`, `columns`; 201 | Administrador |
| GET `/api/warehouses/{w}` | `GetById` | Almacén y recuento de robots | Lectura |
| PUT `/api/warehouses/{w}` | `Update` | Nombre, filas y columnas. Devuelve 204 o 409 por conflicto de nombre o límites | Administrador |
| DELETE `/api/warehouses/{w}` | `Delete` | 204 al retirar un almacén vacío con sus zonas y permisos. 409 si hay referencias | Administrador |
| GET `/api/warehouses/{w}/history` | `GetHistory` | Entregas completadas con robot, puntos, celdas y `completedAt` UTC, de más reciente a más antigua. Las fechas desconocidas son `null` y van al final | Lectura |
| GET `/api/warehouses/{w}/zones` | `GetZones` | Zonas rectangulares | Lectura |
| POST `/api/warehouses/{w}/zones` | `CreateZone` | `CreateZoneRequest`; 201 | Gestión |
| PUT `/api/warehouses/{w}/zones/{z}` | `UpdateZone` | Mismo contrato, actualiza; 200 o 409 | Gestión |
| DELETE `/api/warehouses/{w}/zones/{z}` | `DeleteZone` | 204 o 409 si no existe/no se puede borrar | Gestión |
| GET `/api/warehouses/{w}/activity?parallel=true` | `GetActivity` | Almacén con dimensiones vigentes, instantánea de robots, zonas, tareas, rutas y tiempo de cálculo | Lectura |
| GET `/api/warehouses/{w}/events?after=0` | `Get` | Hasta 100 eventos, ordenados por ID | Lectura |
| POST `/api/warehouses/{w}/connections` | `ConnectRobots` | Inicia locales habilitados; 409 puede ser parcial | Gestión |

`CreateZoneRequest` contiene `name`, `kind`, `startRow`, `startColumn`, `rows` y `columns`. Tipos: `shelf`, `dock`, `charging`. La lectura inicial de eventos devuelve los últimos 100; con cursor positivo se solicitan los siguientes. No es WebSocket.

### Robots

Código: [RobotsController](../src/Switchyard.Api/Controllers/RobotsController.cs) y [contratos](../src/Switchyard.Contracts).

| HTTP y ruta | Método | Entrada o resultado | Permiso |
| --- | --- | --- | --- |
| POST `/api/robots` | `Register` | Nombre y almacén; 201 | Gestión |
| GET `/api/robots?warehouseId={w}` | `GetAll` | Lista del almacén | Lectura |
| GET `/api/robots/{r}` | `GetById` | Robot y estado, tarea activa opcional y presencia de credencial | Lectura o propio robot |
| PUT `/api/robots/{r}` | `Rename` | Cuerpo con `name` (1 a 60 caracteres). Devuelve 204 | Gestión |
| DELETE `/api/robots/{r}` | `Delete` | 204 al borrar o 409 con el motivo del bloqueo | Gestión |
| DELETE `/api/robots/{r}/credential` | `RevokeCredential` | Suspende el acceso externo y revoca la credencial. 409 si el robot ya no es externo | Gestión |
| PUT `/api/robots/{r}/position` | `SetPosition` | `row`, `column`; 200 | Gestión |
| PUT `/api/robots/{r}/control-mode` | `SetControlMode` | `controlMode`: manual/automatic | Gestión |
| POST `/api/robots/{r}/credential` | `CreateCredential` | Nueva credencial externa, una sola vez | Gestión |
| POST `/api/robots/{r}/connection` | `Connect` | Inicio local; 200 o 409 | Gestión |
| DELETE `/api/robots/{r}/connection` | `Disconnect` | Suspensión y parada propia si procede | Gestión |
| POST `/api/robots/{r}/restart` | `Restart` | Reinicio local; externos rechazados | Gestión |
| PUT `/api/robots/{r}/charging-step` | `MoveTowardsCharging` | Posición esperada; nueva posición o 204 | Propio robot o gestión |

La variante histórica del alta admite `id` en lugar de `name`, con su formato restringido. No es el flujo del panel. Una consulta/alta que omita `warehouseId` sigue usando 1: la compatibilidad **no crea ese almacén** en una base nueva.

### Tareas y pasos

Código: [TransportTasksController](../src/Switchyard.Api/Controllers/TransportTasksController.cs), [TaskMovementController](../src/Switchyard.Api/Controllers/TaskMovementController.cs).

| HTTP y ruta | Método | Entrada o resultado | Permiso |
| --- | --- | --- | --- |
| GET `/api/tasks?warehouseId={w}` | `GetAll` | Todos los estados, también completadas | Lectura |
| GET `/api/tasks/{t}` | `GetById` | Tarea | Lectura |
| POST `/api/tasks` | `Create` | `CreateTaskOrderRequest`. Devuelve 201 con la tarea pendiente o directamente asignada | Lectura para alta ordinaria, gestión con `manualRobotId` |
| PUT `/api/tasks/{t}` | `Update` | `CreateTransportTaskRequest`, solo pendiente | Gestión |
| DELETE `/api/tasks/{t}` | `Delete` | Solo pendiente; 204 o 409 | Gestión |
| PUT `/api/tasks/{t}/assignment` | `Assign` | `robotId`; 200 o conflicto | Gestión |
| GET `/api/robots/{r}/tasks/assigned` | `GetAssignedTask` | Tarea actual o 204 | Propio robot o lectura |
| POST `/api/robots/{r}/tasks/claim` | `Claim` | Tarea propia o 204 | Propio robot o gestión |
| PUT `/api/robots/{r}/tasks/{t}/steps/{step}` | `Advance` | Sin cuerpo; siguiente paso numerado | Propio robot o gestión |
| PUT `/api/robots/{r}/tasks/{t}/completion` | `Complete` | Confirmación descriptiva o repetición de completada | Propio robot o gestión |

En el alta, omitir `manualRobotId` o enviar `null` crea una tarea pendiente. Para asignarla en el mismo POST, incluye el ID de un robot manual del almacén. Puede estar desconectado. Si ya tiene trabajo, cambia de modo o pertenece a otro almacén, la API responde 409 y revierte el alta. Un empleado que indique un robot recibe 403. El evento de asignación queda confirmado con la tarea.

La llamada de máquina a `Claim` activa la selección por camino más corto. La variante humana de compatibilidad no sigue exactamente ese criterio. El panel asigna explícitamente mediante `assignment`.

Así viaja la [primera entrega](ejecucion.md) si el almacén tiene el identificador 1. Comprueba el identificador y las coordenadas antes de usar este ejemplo.

```json
{
  "warehouseId": 1,
  "pickup": "Recepción (1, 6)",
  "destination": "Expedición (11, 6)",
  "pickupCell": { "row": 1, "column": 6 },
  "destinationCell": { "row": 11, "column": 6 },
  "manualRobotId": null
}
```

Al avanzar hacia una recogida o entrega, el cliente envía el **número de paso** y la API calcula la posición. Para volver a carga, el cliente envía la posición desde la que espera moverse. Así el servidor detecta si esa posición ya ha cambiado.

---

<p align="center">
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="datos-y-concurrencia.md"><img src="assets/nav/data.svg" alt="Concurrencia" height="36"></a>
  <a href="recorrido-del-codigo.md"><img src="assets/nav/code.svg" alt="Código" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
