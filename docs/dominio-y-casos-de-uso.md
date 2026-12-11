# El almacén, sus actores y sus objetivos

Pensemos primero como quien trabaja en un almacén. Hay espacios, robots y entregas pendientes. Una persona pide un traslado; un robot recibe la tarea y recorre el plano. Otra persona organiza las zonas y decide quién puede gestionar ese almacén.

## Vocabulario y modelo del dominio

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

Este es un **modelo conceptual**, no un diagrama de clases del programa ni un esquema de tablas. La asociación Robot–Tarea incluye el historial: muchas tareas a lo largo del tiempo, pero como máximo una sin terminar. Una celda admite como máximo un robot. El acceso global del administrador se expresa por su rol, sin obligarlo a tener una asignación por cada almacén.

El inventario de productos, los pedidos comerciales, la capacidad física de carga y la batería real no están modelados. Las etiquetas de recogida y entrega no demuestran que exista un sistema de inventario. La correspondencia con SQLite se explica por separado en [datos y concurrencia](datos-y-concurrencia.md).

## Actores y frontera

Para estos casos de uso, la frontera es el **sistema coordinador con su panel y su API**. El cliente robot es un actor externo a ese coordinador, aunque su ejecutable esté en el mismo repositorio o equipo.

| Actor | Objetivos |
| --- | --- |
| Administrador informático | Gestionar cuentas y almacenes; realizar las operaciones de gestión en cualquiera de ellos. |
| Gestor de almacén | Diseñar zonas, gestionar robots y tareas en sus almacenes autorizados. |
| Empleado | Consultar la operación y crear tareas en sus almacenes autorizados. |
| Cliente robot .NET | Pedir su trabajo, solicitar pasos y comunicar actividad con su identidad. |

SQLite, un temporizador y un controlador no son actores del negocio. Son decisiones internas de realización.

```mermaid
flowchart LR
    A["Administrador"] --> U(["Administrar usuarios y almacenes"])
    A --> G(["Gestionar operación"])
    M["Gestor autorizado"] --> G
    M --> V(["Consultar operación y pedir transporte"])
    A --> V
    E["Empleado autorizado"] --> V
    R["Cliente robot"] --> T(["Ejecutar su trabajo"])
    subgraph S["Switchyard · coordinador y panel"]
        U
        G
        V
        T
    end
```

Esta vista agrupa actores y objetivos; es un esquema de lectura, no notación UML estricta de casos de uso. La tabla siguiente concreta el alcance sin inventar jerarquías de roles ni relaciones de inclusión.

## Catálogo y trazabilidad

| Caso | Objetivo y actor | Realización en el código | Evidencia automatizada |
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

Los métodos y enlaces de implementación se desarrollan en [recorridos](recorrido-del-codigo.md) y [API](api.md). Los casos describen objetivos; no equivalen uno a uno a una ruta HTTP.

## CU04 · Registrar y colocar un robot

**Antes:** la persona puede gestionar el almacén, que ya existe. **Resultado:** existe un robot con identidad propia y, si se solicita, una posición válida. Registrarlo no significa conectarlo.

1. La persona solicita registrar un robot e indica su nombre.
2. Switchyard valida los datos y presenta su identidad y estado inicial.
3. La persona solicita colocarlo en una celda.
4. Switchyard comprueba límites y ocupación y confirma la posición.

**Alternativas:** nombre vacío o demasiado largo, acceso retirado, celda ocupada o dentro de una estantería, robot aún conectado. El sistema rechaza esa operación; no sustituye al robot que ocupa la celda. Dos robots pueden tener el mismo nombre: la identidad es su ID generado.

## CU06 · Solicitar un transporte

**Antes:** la persona tiene acceso al almacén y existen celdas transitables. **Resultado:** por defecto queda una tarea pendiente. El gestor o administrador puede seleccionar un robot manual libre al crearla. Crear la tarea no garantiza que exista un robot disponible ni una ruta libre.

1. La persona indica la recogida y la entrega.
2. Switchyard comprueba que ambas posiciones pertenecen al almacén y no están dentro de una estantería.
3. Switchyard confirma la tarea pendiente o asignada, según el método elegido. Si la asignación directa falla, se descarta la creación.

**Alternativas:** datos incompletos, plano cambiado mientras se elegían celdas o permisos insuficientes. Si la respuesta se pierde, se consulta la lista antes de repetir: crear tareas no es idempotente y podría haber dos pedidos.

## CU07 · Asignar o modificar una tarea

**Antes:** gestor o administrador autorizado; tarea pendiente para editar/borrar, robot libre del mismo almacén para asignar. **Resultado:** tarea modificada, eliminada o asignada, según la solicitud.

1. La persona solicita la operación sobre una tarea.
2. Switchyard comprueba su estado actual, incluso si otra persona lo acaba de cambiar.
3. Confirma la modificación o muestra el conflicto para que se actualice la vista.

**Alternativas:** otro robot acaba de reclamarla; el robot elegido ya tiene trabajo; los almacenes no coinciden. Una asignación idéntica puede repetirse mientras siga activa. No se editan ni borran tareas ya asignadas. Asignar a un robot desconectado reserva su trabajo, pero no inicia su proceso.

## CU08 · Ejecutar una entrega

**Antes:** cliente autorizado con su identidad. Para una ruta necesita estar colocado. **Resultado:** después de recoger y alcanzar el destino, la tarea queda completada y puede consultarse en el historial.

1. El cliente solicita trabajo; recibe su tarea actual o participa en el reparto si su modo lo permite.
2. Solicita el siguiente paso de esa tarea.
3. Switchyard comprueba el estado y confirma el paso permitido o indica que debe esperar.
4. Se repite hasta recoger y entregar. Cuando no queda trabajo asignado, puede regresar a carga.

**Alternativas:** ninguna tarea, celda bloqueada, robot sin posición, paso fuera de orden, comunicación interrumpida o credencial revocada. Una tarea bloqueada sigue asignada; una desconexión no la transfiere automáticamente a otro robot.

## CU05 · Interrumpir y reanudar un cliente

**Antes:** permiso de gestión sobre el almacén. **Resultado:** se retira el acceso del cliente y se conserva el trabajo; para un proceso local propio se confirma además su parada.

1. La persona solicita desconectar.
2. Switchyard suspende el acceso y, si controla el proceso local, intenta detenerlo.
3. Informa del resultado. Si no puede confirmar la parada, no autoriza a duplicar ese proceso.
4. Una conexión individual posterior puede reanudar el cliente local; un externo necesita nueva credencial e inicio en su equipo.

Reiniciar un cliente local combina parada e inicio conservando su tarea. No equivale a reiniciar un ordenador remoto ni a vaciar el almacén.

## CU10 · Cambiar permisos

**Antes:** administrador autenticado. **Resultado:** el usuario conserva su sesión para cambios ordinarios y sus siguientes peticiones usan los nuevos permisos.

1. El administrador solicita cambiar rol o almacenes de una cuenta.
2. Switchyard valida y confirma la nueva autorización.
3. La interfaz de esa persona se actualiza al consultar la sesión; el servidor aplica el permiso en cada petición.

Cambiar contraseña o estado activo revoca las sesiones anteriores. El administrador no puede retirarse su propio rol global o desactivarse desde esa operación. Una contraseña vacía en la edición de la web conserva la anterior.

## De dónde viene esta forma de explicarlo

El [modelo del dominio del temario](https://github.com/mmasias/idsw1/blob/main/temario/contenidos/00004-MdD.md) orienta la separación entre conceptos del almacén y clases técnicas. El [detalle de casos de uso](https://github.com/mmasias/idsw1/blob/main/temario/contenidos/00008-Cdu.dCdU.md) ayuda a distinguir flujo normal y alternativas. En [pySigHor](https://github.com/mmasias/pySigHor/blob/main/RUP/00-casos-uso/00-modelo-del-dominio/modelo-dominio.md) se puede ver esa separación aplicada a otro dominio. Los modelos y reglas de este documento son propios de Switchyard y se contrastan con su implementación.
