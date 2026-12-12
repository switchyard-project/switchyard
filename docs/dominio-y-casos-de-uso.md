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

# El almacén y sus tareas

Una persona indica dónde recoger una carga y dónde dejarla. Switchyard guarda ese encargo como una **tarea**. En cuanto un robot la acepta o alguien se la asigna, queda reservada para él hasta que termine.

```mermaid
flowchart LR
   P["Pendiente"] -->|Asignar| A["Asignada"]
   A -->|Recoger| R["En camino al destino"]
   R -->|Entregar| H["Completada"]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class H mint
    class A,R blue
    class P amber
```

El trayecto al destino sigue formando parte de la tarea asignada. Puedes comprobarlo en la ficha del robot, donde cambia el objetivo de recogida a entrega.

## El plano

<p align="center"><img src="assets/warehouse-design.png" width="510" alt="Plano de Diseño de 12 por 12 metros con dos estanterías, dos bahías y tres robots en carga."></p>

Cada casilla mide un metro de lado. Las estanterías cortan el paso. Las bahías y los puntos de carga se pueden recorrer. En el almacén de ejemplo, el pasillo entre las estanterías une Recepción y Expedición.

## Qué representa cada elemento

| Concepto | Qué significa aquí |
| --- | --- |
| Almacén | Espacio con límites y una organización propia. |
| Zona | Rectángulo del almacén: estantería, bahía o punto de carga. |
| Celda | Unidad de posición de 1 × 1 metro. Fila y columna empiezan en 1. |
| Robot | Recurso que puede recibir tareas y ocupar una celda. Su nombre visible y su identidad son cosas distintas. |
| Tarea de transporte | Petición de recoger en un punto y entregar en otro. |
| Asignación | Relación entre una tarea y el robot que se hará cargo de ella. |
| Ruta prevista | Camino posible sobre el estado consultado del plano; no es una reserva. |
| Persona autorizada | Usuario con un rol y, si no es administrador, acceso a ciertos almacenes. |
| Evento | Hecho relevante de la operación: asignación, entrega, bloqueo o pérdida de comunicación. |

Un robot puede tener muchas entregas en su historial y **una sola tarea sin terminar**. Una celda admite como máximo un robot. El sistema guarda el origen y el destino del transporte. El inventario, el peso de la carga y la batería física quedan fuera de la simulación.

## Quién interviene

| Actor | Objetivos |
| --- | --- |
| Administrador informático | Gestionar cuentas y almacenes; realizar las operaciones de gestión en cualquiera de ellos. |
| Gestor de almacén | Diseñar zonas, gestionar robots y tareas en sus almacenes autorizados. |
| Empleado | Consultar la operación y crear tareas en sus almacenes autorizados. |
| Cliente robot .NET | Pedir su trabajo, solicitar pasos y comunicar actividad con su identidad. |

## Qué puedes hacer

### Registrar y colocar un robot

En **Robots**, escribe un nombre de hasta 60 caracteres. La API le asigna un identificador propio, así que dos robots pueden llamarse igual. Para colocarlo, elige una celda libre dentro del plano. El servidor rechaza las estanterías, las celdas ocupadas y los cambios de posición de un robot conectado.

### Solicitar un transporte

Elige una recogida y una entrega transitables en el mismo almacén. El servidor comprueba ambas al guardar, por si alguien ha cambiado el plano. La tarea queda pendiente aunque en ese momento no haya ningún robot disponible.

Un gestor o un administrador también puede elegir un robot manual al crear la tarea. Si la asignación falla, se descarta el alta completa. Si pierdes la conexión antes de recibir respuesta, revisa la lista antes de volver a enviar el formulario.

### Asignar o modificar una tarea

Solo puedes editar o borrar tareas pendientes. Para asignar una, elige un robot libre del mismo almacén. Si otra persona se adelanta y elige otro robot para esa tarea, verás un conflicto. Repetir la misma asignación activa mantiene el resultado.

Puedes asignar una tarea a un robot desconectado. El trabajo le quedará reservado hasta que vuelva a conectarse.

### Ejecutar una entrega

El cliente se identifica y pide trabajo. Si tiene una tarea con coordenadas, necesita una posición en el plano. A partir de ahí solicita pasos numerados. El servidor rechaza los saltos de secuencia y le indica cuándo debe esperar porque el camino está bloqueado.

Tras llegar a la recogida y después al destino, la tarea aparece en Historial. Si no tiene otra tarea, el robot puede regresar a carga.

### Interrumpir y reanudar un cliente

Al desconectar un robot, Switchyard suspende el acceso y conserva la posición y la tarea. Si gestiona el proceso local, también intenta detenerlo. Antes de iniciar otro, comprueba que el anterior terminó.

Para reanudar un cliente local, usa su ficha. Para un cliente externo, genera una nueva credencial e inicia el programa en su equipo. El servidor no transfiere automáticamente la tarea a otro robot.

### Cambiar permisos

Como administrador, puedes cambiar el rol o los almacenes de una persona. Conserva su sesión, pero las siguientes peticiones ya usan los permisos nuevos. Si cambias su contraseña o su estado activo, se revocan las sesiones anteriores. Dejar vacía la contraseña al editar conserva la actual.

El sistema impide que te desactives o retires tu propio rol de administrador desde ese formulario.

<details>
<summary><strong>Referencia · Relaciones entre objetos del almacén</strong></summary>

```mermaid
classDiagram
    class Almacen {
        nombre
        anchoEnMetros
        largoEnMetros
    }
    class Zona {
        nombre
        tipo
        extension
    }
    class Robot {
        nombre
        modoDeAsignacion
    }
    class Tarea {
        recogida
        destino
        estado
    }
    class Celda {
        fila
        columna
    }
    class Persona {
        nombre
        rol
    }
    Almacen "1" -- "0..*" Zona : contiene
    Almacen "1" -- "0..*" Robot : organiza
    Almacen "1" -- "0..*" Tarea : recibe
    Almacen "1" -- "1..*" Celda : delimita
    Robot "0..1" -- "0..1" Celda : ocupa
    Robot "0..1" -- "0..*" Tarea : tiene asignada
    Persona "0..*" -- "0..*" Almacen : tiene acceso
```

El administrador tiene acceso global por su rol. Las demás cuentas necesitan una asignación por almacén. Puedes comparar este esquema con [las tablas de SQLite](datos-y-concurrencia.md#esquema-de-persistencia).

</details>

## Del caso de uso a la prueba

| Caso | Objetivo y actor | Código | Pruebas |
| --- | --- | --- | --- |
| CU01 | Iniciar/cerrar sesión; persona | `AuthController.Login/Logout`, `AccountRepository.Verify` | [AccessAndOperationsTests](../tests/Switchyard.Tests/AccessAndOperationsTests.cs) |
| CU02 | Crear almacén; administrador | `WarehousesController.Create`, `WarehouseRepository.Create` | [WarehouseTests](../tests/Switchyard.Tests/WarehouseTests.cs) |
| CU03 | Diseñar zonas; gestor o administrador | `CreateZone/UpdateZone/DeleteZone`, `SaveZone` | WarehouseTests y [navegador](../tests/browser/warehouse-editor.test.cjs) |
| CU04 | Registrar y colocar robot; gestor o administrador | `RobotsController.Register/SetPosition`, `TryAdd/TrySetPosition` | [RobotRegistrationTests](../tests/Switchyard.Tests/RobotRegistrationTests.cs) y WarehouseTests |
| CU05 | Conectar, suspender o reiniciar cliente; gestor o administrador | `LocalRobotFleet` y `AccountRepository.SuspendRobot` | [RobotLifecycleTests](../tests/Switchyard.Tests/RobotLifecycleTests.cs) y navegador |
| CU06 | Solicitar transporte; persona autorizada | `TransportTasksController.Create`, `TransportTaskRepository.Create` | [TransportTaskTests](../tests/Switchyard.Tests/TransportTaskTests.cs) |
| CU07 | Editar/borrar pendiente y asignar robot; gestor o administrador | `Update/Delete/Assign` del controlador de tareas | [TaskAssignmentTests](../tests/Switchyard.Tests/TaskAssignmentTests.cs) y AccessAndOperationsTests |
| CU08 | Ejecutar entrega y volver a carga; cliente robot | `AutomaticWorker.RunAsync`, `Claim`, `Advance`, `AdvanceTowardsCharging` | [TaskMovementTests](../tests/Switchyard.Tests/TaskMovementTests.cs), [ShortestAssignmentTests](../tests/Switchyard.Tests/ShortestAssignmentTests.cs) |
| CU09 | Consultar plano, avisos e historial; persona autorizada | `GetActivity`, `EventsController.Get`, vistas web | [ParallelRouteTests](../tests/Switchyard.Tests/ParallelRouteTests.cs) y navegador |
| CU10 | Cambiar cuentas, permisos o contraseña; administrador | `UsersController.Save`, `AccountRepository.Save` | AccessAndOperationsTests |

[Seguir una petición por el código](recorrido-del-codigo.md) · [Ver las reglas de acceso](acceso-y-roles.md)

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="clientes-y-flota.md"><img src="assets/nav/robots.svg" alt="Robots" height="36"></a>
  <a href="acceso-y-roles.md"><img src="assets/nav/access.svg" alt="Permisos" height="36"></a>
  <a href="red-local.md"><img src="assets/nav/network.svg" alt="Red local" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
