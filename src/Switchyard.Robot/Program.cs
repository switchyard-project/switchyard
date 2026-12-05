using System.Net;
using System.Text.Json;

namespace Switchyard.Robot;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var mode = args.FirstOrDefault();
        if (mode is not ("--auto" or "--work") || args.Length is < 2 or > 3)
        {
            Console.Error.WriteLine("Da de alta el robot desde la web y genera su credencial.");
            Console.Error.WriteLine("Uso: Switchyard.Robot --auto <ID> [URL del servidor]");
            Console.Error.WriteLine("Entrega de texto con confirmación: Switchyard.Robot --work <ID> [URL del servidor]");
            return 1;
        }
        args = args[1..];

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

        if (serverUri.Scheme == Uri.UriSchemeHttp && !serverUri.IsLoopback)
        {
            Console.Error.WriteLine("Usa HTTPS para conectar por red. HTTP solo está permitido en el propio equipo.");
            return 1;
        }
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = serverUri,
            Timeout = TimeSpan.FromSeconds(10)
        };
        var token = Environment.GetEnvironmentVariable("SWITCHYARD_ROBOT_TOKEN");
        if (string.IsNullOrWhiteSpace(token))
        {
            Console.Error.WriteLine("Configura SWITCHYARD_ROBOT_TOKEN con la credencial emitida en la ficha del robot.");
            return 1;
        }
        httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var api = new RobotApiClient(httpClient);

        try
        {
            if (mode == "--auto")
            {
                return await RunAutomaticAsync(api, args[0]);
            }

            return await RunTaskAsync(api, args[0]);
        }
        catch (HttpRequestException exception) when (mode == "--auto" && exception.StatusCode == HttpStatusCode.NotFound)
        {
            Console.Error.WriteLine($"No se encontró el robot {args[0]}. Regístralo antes de esperar asignaciones.");
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            Console.Error.WriteLine("La credencial ha sido retirada o ya no es válida. El cliente se detiene; solicita una nueva desde su ficha.");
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
            Console.Error.WriteLine("Si recibiste una tarea, consulta su estado antes de repetir la operación.");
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
