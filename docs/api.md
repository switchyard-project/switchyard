# La API: recursos, mensajes y respuestas

La API es el contrato que utilizan la web y los robots. Una ruta HTTP identifica qué se solicita; el controlador valida y traduce el resultado a una respuesta. Los repositorios no son endpoints y Contracts no abre ningún puerto.

## Leer una operación

En [RobotsController.cs](../src/Switchyard.Api/Controllers/RobotsController.cs), `[Route("api/robots")]` fija el prefijo y `[HttpPost]` asocia el método `Register` a POST. ASP.NET Core convierte el JSON en `RegisterRobotRequest` y aplica su validación. `[FromServices]` obtiene `LocalRobotFleet` de la inyección de dependencias, no del JSON.

Ejemplo de **cuerpo JSON**, no comando de terminal, para un almacén existente cuyo ID sea 1:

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
| GET `/api/warehouses/{w}/zones` | `GetZones` | Zonas rectangulares | Lectura |
| POST `/api/warehouses/{w}/zones` | `CreateZone` | `CreateZoneRequest`; 201 | Gestión |
| PUT `/api/warehouses/{w}/zones/{z}` | `UpdateZone` | Mismo contrato, actualiza; 200 o 409 | Gestión |
| DELETE `/api/warehouses/{w}/zones/{z}` | `DeleteZone` | 204 o 409 si no existe/no se puede borrar | Gestión |
| GET `/api/warehouses/{w}/activity?parallel=true` | `GetActivity` | Instantánea, rutas, modo de cálculo y tiempo | Lectura |
| GET `/api/warehouses/{w}/events?after=0` | `Get` | Hasta 100 eventos, ordenados por ID | Lectura |
| POST `/api/warehouses/{w}/connections` | `ConnectRobots` | Inicia locales habilitados; 409 puede ser parcial | Gestión |

`CreateZoneRequest` contiene `name`, `kind`, `startRow`, `startColumn`, `rows` y `columns`. Tipos: `shelf`, `dock`, `charging`. La lectura inicial de eventos devuelve los últimos 100; con cursor positivo se solicitan los siguientes. No es WebSocket.

### Robots

Código: [RobotsController](../src/Switchyard.Api/Controllers/RobotsController.cs) y [contratos](../src/Switchyard.Contracts).

| HTTP y ruta | Método | Entrada o resultado | Permiso |
| --- | --- | --- | --- |
| POST `/api/robots` | `Register` | Nombre y almacén; 201 | Gestión |
| GET `/api/robots?warehouseId={w}` | `GetAll` | Lista del almacén | Lectura |
| GET `/api/robots/{r}` | `GetById` | Robot y estado | Lectura o propio robot |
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
| POST `/api/tasks` | `Create` | `CreateTransportTaskRequest`; 201 | Persona autorizada, incluido empleado |
| PUT `/api/tasks/{t}` | `Update` | Mismo contrato, solo pendiente | Gestión |
| DELETE `/api/tasks/{t}` | `Delete` | Solo pendiente; 204 o 409 | Gestión |
| PUT `/api/tasks/{t}/assignment` | `Assign` | `robotId`; 200 o conflicto | Gestión |
| GET `/api/robots/{r}/tasks/assigned` | `GetAssignedTask` | Tarea actual o 204 | Propio robot o lectura |
| POST `/api/robots/{r}/tasks/claim` | `Claim` | Tarea propia o 204 | Propio robot o gestión |
| PUT `/api/robots/{r}/tasks/{t}/steps/{step}` | `Advance` | Sin cuerpo; siguiente paso numerado | Propio robot o gestión |
| PUT `/api/robots/{r}/tasks/{t}/completion` | `Complete` | Confirmación descriptiva o repetición de completada | Propio robot o gestión |

La llamada de máquina a `Claim` activa la selección por camino más corto. La variante humana de compatibilidad no sigue exactamente ese criterio. El panel asigna explícitamente mediante `assignment`.

Ejemplo de tarea con ruta, sustituyendo almacén y celdas por los reales:

```json
{
  "warehouseId": 1,
  "pickup": "Recepción",
  "destination": "Expedición",
  "pickupCell": { "row": 2, "column": 1 },
  "destinationCell": { "row": 2, "column": 2 }
}
```

El cliente no manda la próxima posición en el endpoint de pasos: manda el **número de paso**. La API calcula la posición. En cambio, el regreso a carga manda la posición esperada para detectar si quedó desactualizada.

## Swagger y una práctica sin terminal

**No hay Swagger UI ni generación OpenAPI configurados en esta versión.** Se puede comprobar en [Program.cs](../src/Switchyard.Api/Program.cs) y [Switchyard.Api.csproj](../src/Switchyard.Api/Switchyard.Api.csproj). No afirméis que existe una pantalla de Swagger ni que REST obliga a usarla. OpenAPI describe un contrato; Swagger UI es una interfaz para explorarlo y probarlo.

Si el profesor pide usar Swagger, explicad el estado real. Incorporarlo sería otra entrega: registrar el documento y la UI, describir respuestas y autenticación y hacer funcionar antifalsificación en sus escrituras. No basta con mostrar una página o desactivar seguridad para la demostración.

Para enseñar hoy una operación HTTP:

1. Abre Red en las herramientas del navegador, limpia la lista e inicia sesión.
2. Registra un robot y localiza POST a robots. Enseña URL, método, cuerpo JSON, 201, Location y respuesta. Evita mostrar valores de cookies o tokens.
3. Localiza la consulta posterior de la lista. Explica por qué son dos peticiones diferentes.
4. Para editar y reenviar, usa esa opción en un navegador que la ofrezca o un cliente HTTP gráfico como Postman. Mantén una sesión propia; no reutilices una credencial robot para una operación humana.
5. En un cliente gráfico independiente: solicita CSRF y conserva sus cookies, envía el login con ese token, solicita **otro CSRF después del login** y úsalo para las escrituras autenticadas. El contenedor de cookies debe estar activo y el origen debe ser el mismo.
6. Envía un modelo inválido o, en una sesión de empleado, una operación de gestión. Localiza dónde se rechaza sin modificar la aplicación.

Los ejemplos de terminal, si los necesitas, están en [comandos](comandos.md). Aquí se explica el contrato y lo que hay que observar.
