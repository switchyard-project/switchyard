# 13 · Volver a un punto de carga

> Documento de una entrega anterior. Para ejecutar la versión actual, consulta [acceso y roles](../acceso-y-roles.md) y [ejecución](../ejecucion.md). La API ahora requiere autenticación; el alta habitual pide un nombre y genera el ID, el cliente automático reclama tareas y la web selecciona celdas exactas. Las entregas terminadas están en Historial. Los ejemplos antiguos de peticiones anónimas o de registro desde consola no describen el arranque actual.


Después de una entrega, un robot colocado y arrancado en modo automático busca un punto de carga alcanzable del mismo almacén. El plano muestra su regreso celda a celda. Si recibe otro encargo, lo atiende en la siguiente consulta. [Issue #38](https://github.com/switchyard-project/switchyard/issues/38)

## Demostración

1. Dibuja un punto de carga en una celda accesible y coloca el robot en otra celda.
2. Arranca la API y el cliente `--auto` del robot, como en la [demo de movimiento](11-movimiento-en-el-plano.md).
3. Asigna una tarea con recogida y entrega alejadas del punto de carga. Abre **Plano**. Al terminar el recorrido de entrega, verás que el robot se dirige a carga. Si le asignas otra tarea durante ese regreso, en la siguiente consulta se dirige a la nueva recogida.

## Contrato y estado

El cliente consulta primero su asignación. Si está libre, lee su celda con `GET /api/robots/{id}` y pide `PUT /api/robots/{id}/charging-step` con esa misma posición, por ejemplo `{ "row": 3, "column": 4 }`. Recibe la nueva celda tras un paso (`200`) o `204` si sigue en el mismo sitio. El regreso se activa a partir de la primera entrega completada. La posición que ya guarda SQLite basta para continuar después de reiniciar.

## Recorrido del código

- [AutomaticWorker](../../src/Switchyard.Robot/AutomaticWorker.cs) prioriza la asignación y [RobotApiClient](../../src/Switchyard.Robot/RobotApiClient.cs) envía la posición leída.
- [RobotsController](../../src/Switchyard.Api/Controllers/RobotsController.cs) valida el robot y responde por HTTP. Dentro de una transacción SQLite, [TaskMovementRepository](../../src/Switchyard.Api/Data/TaskMovementRepository.cs) comprueba de nuevo que sigue libre y que la posición coincide. Después calcula y guarda, como máximo, un paso.
- [GridPath](../../src/Switchyard.Api/Data/GridPath.cs) reutiliza la búsqueda en anchura. Explora las celdas por distancia y se queda con el primer punto de carga al que puede llegar. Las posiciones de otros robots y las estanterías bloquean el paso. Las recogidas y destinos de tareas pendientes o asignadas se excluyen como plazas de carga para dejarlos disponibles.

## Preguntas para la defensa

- **¿Qué pasa si llega una asignación mientras el robot pide volver?** La transacción comprueba si hay trabajo justo antes de moverlo. Si la asignación ya está guardada, la petición de regreso no mueve el robot. Si el regreso registró primero su paso, la nueva tarea se inicia desde esa posición.
- **¿Qué pasa si el robot ya está en carga?** Si su celda sigue disponible como plaza, espera allí. Si la zona está ocupada o queda aislada y no puede alcanzar otra plaza, espera y comprueba el plano en la siguiente consulta.
- **¿Hay batería o reservas de pasillo?** La simulación actual solo mueve el robot a la zona de carga. El nivel de batería y las reservas de pasos quedan para otras entregas. Si un robot aparcado bloquea una celda que se pide más tarde y no hay otra plaza accesible, hará falta moverlo o asignarle trabajo.

## Comprobaciones

Las [pruebas de API](../../tests/Switchyard.Tests/TaskMovementTests.cs) cubren el rodeo, la ocupación, las peticiones repetidas desde la misma celda y la prioridad de las tareas. [Chromium](../../tests/browser/warehouse-editor.test.cjs) muestra al cliente .NET llegando a la entrega y volviendo a carga.
