using System.Net;
using System.Text.Json;

namespace Switchyard.Robot;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var mode = args.FirstOrDefault();
        var runTask = mode is "--work" or "--auto";
        if (runTask)
        {
            args = args[1..];
        }

        if (args.Length is < 1 or > 2)
        {
            Console.Error.WriteLine("Uso: Switchyard.Robot <ID> [URL del servidor]");
            Console.Error.WriteLine("Para pedir una tarea: Switchyard.Robot --work <ID> [URL del servidor]");
            Console.Error.WriteLine("Para esperar asignaciones: Switchyard.Robot --auto <ID> [URL del servidor]");
            return 1;
        }

        var serverAddress = args.Length == 2 ? args[1] : "http://localhost:5080";
        if (!Uri.TryCreate(serverAddress, UriKind.Absolute, out var serverUri)
            || (serverUri.Scheme != Uri.UriSchemeHttp && serverUri.Scheme != Uri.UriSchemeHttps)
            || serverUri.AbsolutePath != "/"
            || serverUri.Query.Length != 0
            || serverUri.Fragment.Length != 0
            || serverUri.UserInfo.Length != 0)
        {
            Console.Error.WriteLine("Indica una URL HTTP o HTTPS del servidor, sin rutas, parámetros ni credenciales.");
            return 1;
        }

        using var httpClient = new HttpClient
        {
            BaseAddress = serverUri,
            Timeout = TimeSpan.FromSeconds(10)
        };
        var api = new RobotApiClient(httpClient);

        try
        {
            if (mode == "--auto")
            {
                return await RunAutomaticAsync(api, args[0]);
            }

            if (runTask)
            {
                return await RunTaskAsync(api, args[0]);
            }

            var robot = await api.RegisterAsync(args[0]);
            Console.WriteLine($"Robot {robot.Id} registrado en {serverUri}.");
            Console.WriteLine($"Fecha de alta (UTC): {robot.RegisteredAt:O}");
            return 0;
        }
        catch (HttpRequestException exception) when (!runTask && exception.StatusCode == HttpStatusCode.Conflict)
        {
            Console.Error.WriteLine($"El robot {args[0]} ya está registrado. Puedes consultar su registro en /api/robots/{args[0]}.");
        }
        catch (HttpRequestException exception) when (!runTask && exception.StatusCode == HttpStatusCode.BadRequest)
        {
            Console.Error.WriteLine("La API ha rechazado el identificador. Usa 1–32 caracteres: A–Z, 0–9, guion o guion bajo, empezando por una letra o un número.");
        }
        catch (HttpRequestException exception) when (mode == "--auto" && exception.StatusCode == HttpStatusCode.NotFound)
        {
            Console.Error.WriteLine($"No se encontró el robot {args[0]}. Regístralo antes de esperar asignaciones.");
        }
        catch (HttpRequestException exception)
        {
            Console.Error.WriteLine(exception.StatusCode is null
                ? $"No se pudo conectar con {serverUri}. Comprueba que la API está arrancada y la dirección es correcta."
                : $"La API devolvió un error HTTP {(int)exception.StatusCode}.");
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("La API no respondió dentro del tiempo de espera de 10 segundos.");
            Console.Error.WriteLine(runTask
                ? "Si recibiste una tarea, consulta su estado antes de repetir la operación."
                : "Consulta el registro antes de repetir el alta.");
        }
        catch (JsonException)
        {
            Console.Error.WriteLine("La API devolvió una respuesta JSON que el cliente no puede interpretar.");
        }

        return 1;
    }

    private static async Task<int> RunAutomaticAsync(RobotApiClient api, string robotId)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, args) =>
        {
            args.Cancel = true;
            cancellation.Cancel();
        };

        Console.CancelKeyPress += cancel;
        try
        {
            await AutomaticWorker.RunAsync(api, robotId, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Console.WriteLine($"Robot {robotId} detenido.");
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }

        return 0;
    }

    private static async Task<int> RunTaskAsync(RobotApiClient api, string robotId)
    {
        var task = await api.ClaimTaskAsync(robotId);
        if (task is null)
        {
            Console.WriteLine("No hay tareas pendientes.");
            return 0;
        }

        if (task.PickupCell is not null)
        {
            Console.Error.WriteLine($"Ejecuta el robot {robotId} con --auto para recorrer el plano.");
            return 1;
        }

        Console.WriteLine($"Tarea {task.Id} asignada a {robotId}: recoger en {task.Pickup} y entregar en {task.Destination}.");
        Console.WriteLine("Pulsa Intro para confirmar la entrega simulada.");
        if (Console.ReadLine() is null)
        {
            Console.Error.WriteLine($"La tarea {task.Id} sigue asignada. Puedes retomarla al volver a pedir trabajo.");
            return 1;
        }

        await api.CompleteTaskAsync(robotId, task.Id);
        Console.WriteLine($"Tarea {task.Id} completada. Consulta su estado en /api/tasks/{task.Id}.");
        return 0;
    }
}
