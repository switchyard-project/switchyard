using System.Diagnostics;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Switchyard.Api.Security;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api;

// Owns only child processes on this API host. External clients keep their own lifecycle.
public sealed class LocalRobotFleet(IHostApplicationLifetime lifetime, IServer server, AccountRepository accounts,
    ILogger<LocalRobotFleet> logger, IHostEnvironment environment, RobotRepository robots, WarehouseRepository warehouses,
    IConfiguration configuration, EventRepository events) : BackgroundService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Process> _processes = [];
    private static string AssemblyPath => Path.Combine(AppContext.BaseDirectory, "robots", "Switchyard.Robot.dll");
    private Uri? ServerAddress => GetClientAddress(server.Features.Get<IServerAddressesFeature>()?.Addresses ?? []);

    // Called only while holding _gate, including from the reentrant lifecycle operations below.
    private bool IsRunning(string id) => _processes.TryGetValue(id, out var process) && !process.HasExited;

    public RobotResponse Describe(RobotResponse robot)
    {
        lock (_gate)
        {
            var running = IsRunning(robot.Id);
            var state = !robot.ConnectionEnabled ? "suspended" : robot.IsConnected ? "online" : "offline";
            if (robot.ConnectionEnabled && _processes.TryGetValue(robot.Id, out var process))
            {
                if (process.HasExited)
                {
                    state = process.ExitCode == 0 ? "stopped" : "failed";
                    robot = robot with { IsConnected = false };
                }
                else if (!robot.IsConnected) state = DateTime.UtcNow - process.StartTime.ToUniversalTime() < TimeSpan.FromSeconds(15)
                    ? "starting" : "unresponsive";
            }
            return robot with
            {
                ConnectionState = state,
                LocalProcessRunning = running,
                LocalControlAvailable = environment.IsDevelopment() && File.Exists(AssemblyPath) && ServerAddress is not null
            };
        }
    }

    public bool TryPlaceRobot(string id, RobotPosition position)
    {
        lock (_gate)
        {
            if (IsRunning(id) || robots.GetById(id)?.IsConnected == true) return false;
            return robots.TrySetPosition(id, position);
        }
    }

    public IReadOnlyList<string> StartWarehouse(long warehouseId)
    {
        var errors = new List<string>();
        foreach (var robot in robots.GetAll(warehouseId).Where(robot => robot.ClientKind == "local" && robot.ConnectionEnabled))
        {
            // Recheck the persisted intention under the same lock as StopRobot.
            lock (_gate)
            {
                if (robots.GetById(robot.Id) is not { ClientKind: "local", ConnectionEnabled: true }) continue;
                var error = StartRobot(robot.Id);
                if (error is not null) errors.Add($"{robot.Name ?? robot.Id}: {error}");
            }
        }
        return errors;
    }

    public string? StartRobot(string id)
    {
        lock (_gate)
        {
            if (lifetime.ApplicationStopping.IsCancellationRequested) return "El servidor se está cerrando. Reintenta cuando vuelva a estar disponible.";
            var robot = robots.GetById(id);
            if (robot is null) return "No existe el robot.";
            if (IsRunning(id)) return robot.ConnectionEnabled ? null : "El proceso anterior todavía no se ha detenido. Reintenta la desconexión.";
            if (_processes.ContainsKey(id))
            {
                events.Signal(id, "offline"); // A child whose exit we know does not need the heartbeat timeout.
                robot = robots.GetById(id)!;
            }
            if (robot.IsConnected) return "Ya hay un cliente en comunicación. Desconéctalo antes de cambiar su ejecución.";
            if (!environment.IsDevelopment()) return "El lanzador de procesos simulados está disponible en Desarrollo. Puedes usar clientes externos con HTTPS.";
            if (robot.Position is not { } position) return "Coloca el robot en el plano antes de conectarlo.";
            // Preparing a local client initially requires charging; reconnecting must preserve an unfinished route.
            if (robot.ClientKind != "local" && !warehouses.GetZones(robot.WarehouseId).Any(zone =>
                zone.Kind == "charging" && position.Row >= zone.StartRow && position.Row < zone.StartRow + zone.Rows
                && position.Column >= zone.StartColumn && position.Column < zone.StartColumn + zone.Columns))
                return "Sin carga inicial. Coloca el robot en una estación de carga antes de conectarlo.";
            var address = ServerAddress;
            if (!File.Exists(AssemblyPath) || address is null)
                return "Compila la solución y configura una escucha HTTP de bucle local o HTTPS para iniciar clientes locales.";
            try
            {
                if (_processes.Remove(id, out var previous)) previous.Dispose();
                var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add(AssemblyPath);
                start.ArgumentList.Add("--auto");
                start.ArgumentList.Add(id);
                start.ArgumentList.Add(address.ToString());
                start.Environment["SWITCHYARD_ROBOT_TOKEN"] = accounts.IssueRobotToken(id, "local");
                var process = Process.Start(start) ?? throw new InvalidOperationException("No se pudo iniciar el cliente robot.");
                _processes[id] = process;
                // On Windows, Process can raise Exited while holding its own lock.
                // StopProcess holds _gate while waiting for Process. Never wait for _gate in the callback.
                process.Exited += (_, _) => ThreadPool.QueueUserWorkItem(_ => RecordExit(id, process));
                process.EnableRaisingEvents = true;
                logger.LogInformation("Cliente local iniciado para {RobotId}.", id);
                return null;
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                logger.LogError(exception, "No se pudo iniciar el robot {RobotId}.", id);
                return "No se pudo iniciar el robot. Comprueba dotnet y el registro del servidor antes de reintentar.";
            }
        }
    }

    public string? DeleteRobot(string id)
    {
        lock (_gate)
        {
            if (IsRunning(id)) return "Hay un proceso local activo. Desconecta el robot primero.";
            var error = robots.Delete(id);
            if (error is null && _processes.Remove(id, out var exited)) exited.Dispose();
            return error;
        }
    }

    public string? StopRobot(string id)
    {
        lock (_gate)
        {
            if (robots.GetById(id) is null) return "No existe el robot.";
            accounts.SuspendRobot(id);
            return StopProcess(id);
        }
    }

    public string? RestartRobot(string id)
    {
        lock (_gate)
        {
            if (robots.GetById(id)?.ClientKind != "local") return "El cliente externo se reinicia en su propio equipo.";
            if (!environment.IsDevelopment() || !File.Exists(AssemblyPath) || ServerAddress is null)
                return "El lanzador local no está disponible. Se conserva la conexión actual.";
            var error = StopRobot(id);
            return error ?? StartRobot(id);
        }
    }

    public string? RevokeExternalCredential(string id)
    {
        lock (_gate)
        {
            if (robots.GetById(id) is not { ClientKind: "external" })
                return "El robot ya no tiene un cliente externo.";
            accounts.SuspendRobot(id);
            return null;
        }
    }

    public (string? Token, string? Error) CreateExternalCredential(string id)
    {
        lock (_gate)
        {
            if (robots.GetById(id) is null) return (null, "El robot ya no existe.");
            if (IsRunning(id)) return (null, "Desconecta primero el proceso local antes de preparar un cliente externo.");
            if (_processes.Remove(id, out var previous)) previous.Dispose();
            return (accounts.IssueRobotToken(id), null);
        }
    }

    private void RecordExit(string id, Process exited)
    {
        lock (_gate)
        {
            // An old callback must not change the signal of a replacement or external client.
            if (!_processes.TryGetValue(id, out var current) || !ReferenceEquals(current, exited)) return;
            try { events.Signal(id, "offline"); }
            catch (Microsoft.Data.Sqlite.SqliteException exception)
            { logger.LogWarning(exception, "No se pudo guardar la salida del cliente {RobotId}.", id); }
        }
    }

    private string? StopProcess(string id)
    {
        if (!_processes.TryGetValue(id, out var process)) return null;
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            if (!process.WaitForExit(3000))
            {
                logger.LogWarning("El proceso del robot {RobotId} no confirmó su salida en tres segundos.", id);
                return "La parada no se ha confirmado. Reintenta antes de iniciar otro cliente.";
            }
            events.Signal(id, "offline");
            _processes.Remove(id);
            process.Dispose();
            return null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or Microsoft.Data.Sqlite.SqliteException)
        {
            logger.LogWarning(exception, "No se pudo confirmar la parada del robot local {RobotId}.", id);
            return "No se pudo confirmar la parada del proceso. Consulta el registro del servidor y reintenta.";
        }
    }

    public static Uri? GetClientAddress(IEnumerable<string> addresses)
    {
        var candidates = new List<Uri>();
        foreach (var value in addresses)
        {
            if (!Uri.TryCreate(value.Replace("://*:", "://localhost:").Replace("://+:", "://localhost:"), UriKind.Absolute, out var uri)) continue;
            if (uri.Host is "0.0.0.0" or "[::]")
                uri = new UriBuilder(uri) { Host = uri.Scheme == "https" ? "localhost" : uri.Host == "[::]" ? "::1" : "127.0.0.1" }.Uri;
            if (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) candidates.Add(uri);
        }
        return candidates.FirstOrDefault(uri => uri.Scheme == "http") ?? candidates.FirstOrDefault();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => ready.TrySetResult());
        try
        {
            await ready.Task.WaitAsync(stoppingToken);
            if (environment.IsDevelopment() && configuration.GetValue<bool>("LocalRobots:AutoStart"))
            {
                foreach (var warehouse in warehouses.GetAll())
                    foreach (var error in StartWarehouse(warehouse.Id))
                        logger.LogWarning("Arranque local: {Reason}", error);
            }
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            lock (_gate)
            {
                foreach (var id in _processes.Keys.ToArray()) StopProcess(id);
                // Dispose even if the OS could not confirm a child's exit. Never claim that it stopped.
                foreach (var process in _processes.Values) process.Dispose();
                _processes.Clear();
            }
        }
    }
}
