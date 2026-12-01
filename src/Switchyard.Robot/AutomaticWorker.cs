using Switchyard.Contracts;

namespace Switchyard.Robot;

internal static class AutomaticWorker
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SimulatedDeliveryDuration = TimeSpan.FromSeconds(2);

    public static async Task RunAsync(RobotApiClient api, string robotId, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Robot {robotId} en espera de tareas asignadas. Pulsa Ctrl+C para detenerlo.");
        long? pendingCompletionId = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (pendingCompletionId is null)
                {
                    var task = await api.GetAssignedTaskAsync(robotId, cancellationToken);
                    if (task?.PickupCell is not null)
                    {
                        var step = await api.AdvanceTaskAsync(robotId, task.Id, task.Step + 1, cancellationToken);
                        Console.WriteLine(step.Status switch
                        {
                            RobotStepResponse.Unplaced => $"Tarea {task.Id}: coloca el robot en el plano.",
                            RobotStepResponse.Blocked => $"Tarea {task.Id}: paso bloqueado, se volverá a buscar ruta.",
                            RobotStepResponse.Completed => $"Tarea {task.Id} completada en ({step.Position!.Row}, {step.Position.Column}).",
                            _ => $"Tarea {task.Id}: ({step.Position!.Row}, {step.Position.Column}), rumbo a {(step.PickedUp ? "entrega" : "recogida")}."
                        });
                    }
                    else if (task is not null)
                    {
                        Console.WriteLine($"Tarea {task.Id}: simulando recogida en {task.Pickup} y entrega en {task.Destination}.");
                        await Task.Delay(SimulatedDeliveryDuration, cancellationToken);
                        pendingCompletionId = task.Id;
                    }
                    else if (await api.MoveTowardsChargingAsync(robotId, cancellationToken) is { } chargingPosition)
                    {
                        Console.WriteLine($"Regreso a carga: ({chargingPosition.Row}, {chargingPosition.Column}).");
                    }
                }

                if (pendingCompletionId is long taskId)
                {
                    await api.CompleteTaskAsync(robotId, taskId, cancellationToken);
                    Console.WriteLine($"Tarea {taskId} completada. Esperando la siguiente asignación.");
                    pendingCompletionId = null;
                }
            }
            catch (HttpRequestException exception) when (!cancellationToken.IsCancellationRequested
                && (exception.StatusCode is null || (int)exception.StatusCode >= 500))
            {
                Console.Error.WriteLine("Error temporal de comunicación. Se reintentará la operación.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                Console.Error.WriteLine("La API no respondió a tiempo. Se reintentará la operación.");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }
}
