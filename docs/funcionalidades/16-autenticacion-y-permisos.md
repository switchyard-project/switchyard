# 16 · Inicio de sesión y permisos por almacén

Issue: [#41](https://github.com/switchyard-project/switchyard/issues/41). Guía práctica: [acceso y roles](../acceso-y-roles.md).

## Decisión de diseño

Usamos autenticación de cookies de ASP.NET Core para las personas. La aplicación web y la API tienen el mismo origen, por lo que no hace falta almacenar un token en JavaScript. La cookie es HttpOnly, SameSite Strict, dura ocho horas y exige HTTPS fuera de Desarrollo. Las contraseñas se guardan con `PasswordHasher`, con sal; no se almacena el texto original.

Los robots usan otro esquema: un token aleatorio de 256 bits enviado como `Authorization: Bearer`. SQLite conserva su hash SHA-256. No es una contraseña humana ni una sesión del administrador: identifica a un solo robot y solo permite sus operaciones de trabajo.

## Recorrido y métodos

1. `GET /api/auth/csrf` prepara el token antifalsificación, incluso antes de entrar.
2. `POST /api/auth/login` verifica correo y contraseña con `AccountRepository.Verify`. El límite es diez intentos por minuto e IP en esta instancia. Un correo inexistente también ejecuta una comprobación de hash.
3. `AuthController.Login` emite la cookie con ID de usuario, rol y versión de sesión.
4. `SecuritySetup.OnValidatePrincipal` consulta el usuario en SQLite en cada petición: una cuenta desactivada o una versión distinta invalida la sesión.
5. `AccessFilter.OnActionExecutionAsync` comprueba la identidad, el tipo de operación y todos los recursos que aparecen en la ruta y el cuerpo. No basta con autorizar el `warehouseId` del formulario: una edición de tarea también verifica el almacén de la tarea existente.
6. `POST /api/auth/logout` incrementa la versión y retira la cookie. Las copias anteriores dejan de ser válidas.

`AccountRepository.Save` guarda cuenta y asignaciones en una transacción. Solo incrementa la versión al cambiar la contraseña o el estado activo. Los cambios ordinarios de nombre, rol o almacenes conservan la sesión; el principal se reconstruye con los datos actuales en cada petición. El administrador no puede desactivar ni retirar su propio rol. No hay borrado de cuentas, solo desactivación.

`RobotAuthenticationHandler` verifica el hash de la credencial y construye una identidad con `robot_id`. `AccessFilter` permite consultar ese robot, pedir/consultar su tarea, avanzar, completar y volver a carga. Prohíbe operaciones de otros robots y cualquier gestión humana. `POST /api/robots/{id}/credential` rota la credencial con permisos de administrador o gestor del almacén.

## API de cuentas

| Método y ruta | Permiso / propósito |
| --- | --- |
| `GET /api/auth/csrf` | Público; preparar protección del formulario. |
| `POST /api/auth/login` | Público con antifalsificación y límite de intentos. |
| `GET /api/auth/me` | Persona autenticada; identidad, rol y almacenes. |
| `POST /api/auth/logout` | Persona autenticada; invalidar sus sesiones. |
| `GET /api/users` | Administrador; listar cuentas y asignaciones. |
| `POST /api/users` | Administrador; crear cuenta y contraseña inicial. |
| `PUT /api/users/{id}` | Administrador; cambiar datos, rol, almacenes, contraseña opcional o estado activo. |

Una cuenta usa `email`, `name`, `role` (`admin`, `manager`, `employee`), `password`, `active` y `warehouseIds`. Al editar, `password: null` conserva el hash anterior. La API nunca devuelve el hash ni la contraseña.

Las escrituras de sesión web exigen `X-CSRF-TOKEN`. Las credenciales de máquina no usan cookies y no necesitan antifalsificación. No existe un modo de autenticación de pruebas dentro del servidor: las pruebas de integración inician sesiones reales contra bases temporales.

## Interfaz

`session.js` consulta la sesión, muestra persona/rol/salida y prepara los tokens de formulario. `http-client.js` añade el encabezado antifalsificación, redirige al inicio de sesión ante 401 y explica los 403. `users.js` permite al administrador asignar uno o varios almacenes. El CSS oculta acciones no disponibles para empleados; la seguridad real está en la API.

No guardamos cookies de sesión, contraseñas ni tokens robot en localStorage. La preferencia de tema sí permanece allí.

## Preguntas y límites

**¿Autenticar y autorizar es lo mismo?** Autenticar identifica a la persona o máquina. Autorizar decide si esa identidad puede realizar esta operación sobre este almacén.

**¿Por qué comprobar el almacén en cada petición?** Una persona puede escribir directamente una URL o fabricar JSON. La navegación y los botones no son una frontera de seguridad.

**¿Por qué antifalsificación si ya usamos SameSite?** Son protecciones complementarias. El token vincula la escritura al formulario de la sesión y cubre casos que la política de cookies por sí sola no resuelve.

**¿Por qué una versión de sesión?** Permite revocar sesiones por salida, cambio de contraseña o desactivación sin esperar las ocho horas de caducidad. Los permisos ordinarios se consultan en cada petición. El coste es una consulta a SQLite; cerrar sesión invalida todas las sesiones de la cuenta.

**¿Qué significa 401 o 403?** 401: falta una identidad válida. 403: hay identidad, pero carece del permiso solicitado. La API no devuelve HTML de inicio de sesión en esos casos.

**¿Es una plataforma de identidad completa?** No. No incluye MFA, SSO, recuperación de contraseña, invitaciones por correo ni auditoría completa de cambios de administrador. El límite de intentos reside en la instancia; un despliegue con varias API requiere una política coordinada y claves de protección de datos compartidas. Las modificaciones de permisos y acciones simultáneas ya autorizadas no constituyen una transacción única: una operación en curso puede terminar antes de aplicar el cambio.

## Comprobaciones

`AccessAndOperationsTests` comprueba anonimato, antifalsificación, los tres roles, varios almacenes por gestor, manipulación de IDs/cuerpos, invalidación de sesiones, credenciales de robots, rotación y acciones reservadas. Chromium comprueba la entrada real del empleado, su selección de almacenes, creación de una tarea y salida. Las pruebas antiguas también usan cookies reales mediante `TestApiFactory`.

Fuentes del framework: [autenticación de cookies](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie?view=aspnetcore-10.0) y [antifalsificación](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).
