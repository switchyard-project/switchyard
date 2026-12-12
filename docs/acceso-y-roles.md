<p align="center">
  <img src="assets/headers/operations.svg" alt="Switchyard · El almacén" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Quién puede hacer qué

Cada persona entra con su cuenta y ve los almacenes que le corresponden. Cambiar una URL o quitar un botón oculto no concede permisos: la API vuelve a comprobar cada operación.

## Cuentas de demostración

El perfil opcional Switchyard.Demo prepara estas cuentas en su base separada:

| Rol | Correo | Contraseña pública de ejemplo |
| --- | --- | --- |
| Administrador informático | `admin@switchyard.local` | `Demo.Admin-2026!` |
| Gestor de almacén | `gestor@switchyard.local` | `Demo.Gestor-2026!` |
| Empleado | `empleado@switchyard.local` | `Demo.Empleado-2026!` |

Se crean solo en Development con ejemplos activados y no se sobrescriben al reiniciar. El gestor y el empleado tienen acceso al almacén preparado. No reutilices estas cuentas públicas en una instalación de empresa. Desactivar la preparación de ejemplos no elimina cuentas que ya existían.

## Permisos

| Acción | Administrador | Gestor | Empleado |
| --- | --- | --- | --- |
| Consultar actividad, robots, tareas, historial y eventos | Todos | Sus almacenes | Sus almacenes |
| Crear tareas pendientes | Todos | Sus almacenes | Sus almacenes |
| Crear una tarea con robot manual asignado, editar/borrar pendientes y asignar robot | Sí | Sus almacenes | No |
| Diseñar zonas | Sí | Sus almacenes | No |
| Registrar, renombrar, eliminar y colocar robots, cambiar modo y gestionar clientes | Sí | Sus almacenes | No |
| Crear, editar y eliminar almacenes | Sí | No | No |
| Crear y modificar cuentas | Sí | No | No |

Un usuario no administrador sin almacenes asignados no puede consultar ninguno. Un robot no es un cuarto rol humano: su credencial de máquina permite solo las acciones de trabajo de su identidad.

## Crear una cuenta y cambiar permisos

Entra como administrador, abre Usuarios, indica nombre, correo, contraseña inicial de 12 a 128 caracteres, rol y almacenes. Guarda y prueba esa cuenta en otro navegador o sesión privada. Para editar, dejar la contraseña vacía conserva la anterior. No hay registro público ni recuperación por correo.

Cambiar nombre, rol o almacenes conserva la sesión, pero las siguientes peticiones usan los nuevos permisos. La web actualiza controles en sus consultas de sesión. Cambiar contraseña o estado activo revoca las sesiones anteriores. Salir revoca todas las sesiones de la cuenta, no solo la pestaña actual.

Para una instalación vacía se configura un administrador inicial mediante Bootstrap. Solo actúa si aún no hay usuarios; no modifica cuentas existentes. Las instrucciones de terminal están en [comandos](comandos.md#primer-administrador), y la operación normal en [puesta en marcha](ejecucion.md).

## Cómo se reconoce a una persona

La autenticación comprueba quién eres. La autorización decide qué puedes hacer en un almacén concreto. Por ejemplo, un gestor puede entrar en el panel y aun así recibir un rechazo al abrir un almacén que no tiene asignado.

<details>
<summary><strong>Detalle técnico · Inicio de sesión, cookies y validación de permisos</strong></summary>

```mermaid
sequenceDiagram
    participant N as Navegador
    participant A as AuthController
    participant C as AccountRepository
    participant F as Seguridad y filtro
    N->>A: Obtener CSRF y su cookie
    N->>A: Login con credenciales y CSRF
    A->>C: Verify
    C-->>A: Cuenta válida
    A-->>N: Cookie de autenticación y usuario
    N->>F: Nueva petición con cookie
    F->>C: Consultar cuenta, versión y almacenes
    F->>F: Comprobar permiso sobre la operación
    F-->>N: Resultado o rechazo
```

[SecuritySetup](../src/Switchyard.Api/Security/SecuritySetup.cs) elige autenticación de robot cuando hay cabecera Bearer y cookie en otro caso. La cookie es HttpOnly y SameSite Strict; usa Secure con HTTPS y siempre en Production. Dura ocho horas sin renovación deslizante. El login tiene un límite de diez peticiones por minuto por dirección observada.

[AccountRepository.Verify](../src/Switchyard.Api/Security/AccountRepository.cs) verifica el hash mediante `PasswordHasher`. `Save` actualiza cuenta y relaciones de almacenes en una transacción; incrementa la versión para contraseña o cambio de estado activo. `OnValidatePrincipal` consulta esa versión, rechaza cuentas inactivas y reconstruye los roles actuales. No hay una sesión humana guardada en una variable global de la API.

[AccessFilter.OnActionExecutionAsync](../src/Switchyard.Api/Security/AccessFilter.cs) distingue máquina/persona, controlador, acción y recursos. Las rutas anónimas están declaradas explícitamente. Para el resto comprueba ID del robot o almacenes de los argumentos; la lista de almacenes también se filtra. Leer la URL no es suficiente: una asignación contiene además otro ID en el cuerpo.

</details>

## Credenciales de robot

En la ficha del robot, abre **Conexión externa** para generar una credencial. Se muestra una sola vez y emitir otra invalida la anterior. Si el cliente local sigue activo, desconéctalo primero. El cliente recibe el secreto por una variable de entorno, no por una URL ni desde un fichero compartido en Git.

`IssueRobotToken` genera 32 bytes aleatorios, devuelve su representación hexadecimal y conserva un hash SHA-256. `RobotAuthenticationHandler` busca ese hash y construye la identidad de máquina. No se usa un JWT ni una contraseña humana para el robot.

Revocar retira acceso y el cliente de este repositorio termina al recibir 401. Un tercero podría mantener su proceso vivo, pero no seguir autenticándose con esa credencial. La API no controla el sistema operativo remoto. [Ciclo de vida](clientes-y-flota.md) y [arranque del cliente](comandos.md#clientes-robot).

## Qué cambia al retirar el acceso

Al retirar el acceso, la API rechazará las siguientes peticiones. Una operación que ya había autorizado puede terminar. HTTPS protege los mensajes durante el viaje y los permisos limitan las acciones de cada cuenta.

La aplicación no incluye un segundo factor de acceso, invitaciones ni recuperación por correo. Para instalarla de forma permanente hay que decidir dónde guardar las claves y los certificados y cómo hacer copias de seguridad.

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="dominio-y-casos-de-uso.md"><img src="assets/nav/warehouse.svg" alt="Almacén" height="36"></a>
  <a href="clientes-y-flota.md"><img src="assets/nav/robots.svg" alt="Robots" height="36"></a>
  <a href="red-local.md"><img src="assets/nav/network.svg" alt="Red local" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
