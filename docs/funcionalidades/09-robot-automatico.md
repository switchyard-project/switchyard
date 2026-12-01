# 09 · Un robot a la espera de asignaciones

> Documento de una entrega anterior. Para ejecutar la versión actual, consulta [acceso y roles](../acceso-y-roles.md) y [ejecución](../ejecucion.md). La API ahora requiere autenticación; el alta habitual pide un nombre y genera el ID, el cliente automático reclama tareas y la web selecciona celdas exactas. Las entregas terminadas están en Historial. Los ejemplos antiguos de peticiones anónimas o de registro desde consola no describen el arranque actual.


El modo `--auto` mantiene el cliente .NET abierto. Cuando alguien asigna una tarea al robot desde el panel, el cliente consulta la asignación, simula el transporte durante dos segundos y confirma la entrega por HTTP. Luego vuelve a esperar. [Issue #31](https://github.com/switchyard-project/switchyard/issues/31)

Tras completar una entrega, un robot colocado también puede [volver a un punto de carga](13-regreso-a-carga.md) mientras espera otra asignación.

## Demostración

1. Arranca la API y abre el almacén desde el navegador. En **Robots**, registra `R01` o usa un robot ya registrado en ese almacén.
2. Deja abierto el cliente en otra terminal, con el mismo identificador y la dirección de la API.

```powershell
dotnet run --project src/Switchyard.Robot -- --auto R01 http://localhost:5080
```

3. En **Tareas**, crea una entrega y comprueba que aparece **Pendiente**. Usa **Asignar una tarea** para elegir esa entrega y `R01`.
4. En la consola aparecerá la simulación y su confirmación. En el navegador, el estado pasará a **Completada** en la siguiente consulta. También puedes pulsar **Actualizar**.
5. Repite con otra tarea y el mismo proceso. Pulsa **Ctrl+C** en su terminal cuando quieras detener el cliente.

Desde Visual Studio puedes usar el perfil `Robot.Auto` para el mismo recorrido. El perfil `Robot.Work` sigue disponible para pedir una tarea y confirmar con Intro. [Guía de Visual Studio](../visual-studio.md#depurar-un-robot-propio)

## Peticiones que intervienen

| Petición | Resultado |
| :--- | :--- |
| `GET /api/robots/{robotId}/tasks/assigned` | `200` con la tarea activa de ese robot, `204` si está libre o `404` si el robot no está registrado. La consulta solo lee la asignación guardada. |
| `PUT /api/robots/{robotId}/tasks/{id}/completion` | Confirma la entrega usando la operación que ya usa el modo manual. Repetir la confirmación del mismo robot y tarea conserva el resultado. |

El panel sigue eligiendo qué robot recibe la tarea. La posición, la asignación por proximidad y los movimientos corresponden a entregas posteriores.

## Recorrido del código

| Pieza | Responsabilidad |
| :--- | :--- |
| [`TransportTasksController.GetAssignedTask`](../../src/Switchyard.Api/Controllers/TransportTasksController.cs) | Comprueba que el robot está registrado y traduce su asignación a una respuesta HTTP. |
| [`TransportTaskRepository.GetAssignedTask`](../../src/Switchyard.Api/Data/TransportTaskRepository.cs) | Lee la tarea sin completar que pertenece a ese identificador. El índice único existente garantiza una sola tarea activa por robot. |
| [`RobotApiClient.GetAssignedTaskAsync`](../../src/Switchyard.Robot/RobotApiClient.cs) | Consulta por HTTP y valida la tarea que recibe. Devuelve `null` cuando hay un `204`. |
| [`AutomaticWorker.RunAsync`](../../src/Switchyard.Robot/AutomaticWorker.cs) | Consulta, ejecuta la espera simulada y reutiliza `CompleteTaskAsync`. Entre consultas espera dos segundos. |
| [`Program.RunAutomaticAsync`](../../src/Switchyard.Robot/Program.cs) | Convierte Ctrl+C en una cancelación que se propaga a HTTP y a las esperas del proceso. |

SQLite sigue conservando la asignación y el resultado. Si el cliente se detiene durante la simulación, la tarea sigue asignada y se retoma al arrancar otra vez con el mismo identificador. Si se pierde la respuesta de una confirmación, el proceso conserva el identificador de la tarea y repite ese `PUT` ante un error transitorio. La espera simulada solo se repite si el proceso termina antes de confirmar y después se vuelve a arrancar.

## Preguntas para la defensa

- **¿Por qué este robot consulta con GET?** La asignación ya la hizo el servidor a petición del panel. El cliente solo necesita leer cuál es su tarea activa. El modo manual puede pedir una tarea pendiente con el POST de reclamación.
- **¿Qué pasa si dos procesos usan el mismo identificador?** Ambos pueden leer la misma asignación. La demo usa un proceso por robot. La confirmación idempotente protege el resultado guardado de una entrega repetida.
- **¿Dónde entra la asignatura?** `await` permite esperar una respuesta HTTP o un temporizador. Varios robots pueden esperar o simular sus entregas a la vez en procesos independientes. El cálculo paralelo de rutas será otro incremento.

## Comprobaciones

[TaskAssignmentTests](../../tests/Switchyard.Tests/TaskAssignmentTests.cs) comprueba que la consulta solo devuelve la tarea activa del robot, respeta otras tareas pendientes y responde con `404` para un identificador inexistente. La [suite de Chromium](../../tests/browser/warehouse-editor.test.cjs) levanta un cliente .NET y le asigna dos tareas consecutivas desde el panel. Comprueba sus finalizaciones y que la tarea sin asignar sigue pendiente.
