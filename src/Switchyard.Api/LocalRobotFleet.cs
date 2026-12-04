using System.Diagnostics;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Switchyard.Api.Security;
using Switchyard.Api.Data;

namespace Switchyard.Api;

// Owns only the child processes it creates. No shell, user-supplied executable or synthetic movement.
public sealed class LocalRobotFleet(IHostApplicationLifetime lifetime, IServer server, AccountRepository accounts,
    ILogger<LocalRobotFleet> logger, IHostEnvironment environment, RobotRepository robots, WarehouseRepository warehouses,
    IConfiguration configuration, EventRepository events) : BackgroundService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Process> _processes = [];
    private bool IsRunning(string id)
    {
        lock (_gate) return _processes.TryGetValue(id, out var process) && !process.HasExited;
    }

    public bool TryPlaceRobot(string id, Switchyard.Contracts.RobotPosition position)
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
        foreach (var robot in robots.GetAll(warehouseId))
        {
            var error = StartRobot(robot.Id);
            if (error is not null) errors.Add($"{robot.Name ?? robot.Id}: {error}");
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
            if (IsRunning(id) || robot.IsConnected) return null;
            if (!environment.IsDevelopment())
                return "La conexión de procesos simulados está disponible en Desarrollo.";
            var position = robot.Position;
            var charged = position is not null && warehouses.GetZones(robot.WarehouseId).Any(zone =>
                zone.Kind == "charging" && position.Row >= zone.StartRow && position.Row < zone.StartRow + zone.Rows
                && position.Column >= zone.StartColumn && position.Column < zone.StartColumn + zone.Columns);
            if (!charged)
                return "Sin carga inicial. Coloca el robot en una estación de carga antes de conectarlo.";
            var assembly = Path.Combine(AppContext.BaseDirectory, "robots", "Switchyard.Robot.dll");
            var address = server.Features.Get<IServerAddressesFeature>()?.Addresses
                .Select(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null)
                .FirstOrDefault(uri => uri is { Scheme: "http", IsLoopback: true });
            if (!File.Exists(assembly) || address is null)
                return "Compila la solución y sirve la API en una dirección HTTP local para conectar la simulación.";
            try
            {
                if (_processes.Remove(id, out var previous)) previous.Dispose();
                var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add(assembly);
                start.ArgumentList.Add("--auto");
                start.ArgumentList.Add(id);
                start.ArgumentList.Add(address.ToString());
                start.Environment["SWITCHYARD_ROBOT_TOKEN"] = accounts.IssueRobotToken(id);
                _processes[id] = Process.Start(start) ?? throw new InvalidOperationException("No se pudo iniciar el cliente robot.");
                return null;
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                logger.LogError(exception, "No se pudo iniciar el robot {RobotId}.", id);
                return "No se pudo conectar el robot. Comprueba que dotnet está disponible y reintenta.";
            }
        }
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
                foreach (var (id, process) in _processes)
                {
                    try
                    {
                        if (!process.HasExited) process.Kill(entireProcessTree: true);
                        // A stopped child must not look connected on an immediate API restart.
                        if (process.WaitForExit(5000)) events.Signal(id, "offline");
                    }
                    catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or Microsoft.Data.Sqlite.SqliteException)
                    { logger.LogWarning(exception, "No se pudo confirmar la parada del robot local {RobotId}.", id); }
                    finally { process.Dispose(); }
                }
                _processes.Clear();
            }
        }
    }
}
