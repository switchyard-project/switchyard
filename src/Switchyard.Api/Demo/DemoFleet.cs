using System.Diagnostics;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Switchyard.Api.Security;
using Switchyard.Api.Data;

namespace Switchyard.Api.Demo;

// Owns only the child processes it creates. No shell, user-supplied executable or synthetic movement.
public sealed class DemoFleet(IHostApplicationLifetime lifetime, IServer server, AccountRepository accounts,
    ILogger<DemoFleet> logger, IHostEnvironment environment, RobotRepository robots, WarehouseRepository warehouses) : BackgroundService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Process> _processes = [];
    public DemoWarehouse? Warehouse { get; set; }
    public string? Error { get; private set; }

    public int RunningCount
    {
        get { lock (_gate) return _processes.Count(entry => Warehouse?.RobotIds.Contains(entry.Key) == true && !entry.Value.HasExited); }
    }

    public bool IsRunning(string id)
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

    public bool Start()
    {
        if (Warehouse is null) return false;
        var started = true;
        foreach (var id in Warehouse.RobotIds) started = StartRobot(id) && started;
        return started;
    }

    public bool StartRobot(string id)
    {
        lock (_gate)
        {
            var robot = robots.GetById(id);
            if (robot is null) { Error = "No existe el robot."; return false; }
            if (IsRunning(id) || robot.IsConnected) return true;
            if (!environment.IsDevelopment())
            { Error = "La conexión de procesos simulados está disponible en Desarrollo."; return false; }
            var position = robot.Position;
            var charged = position is not null && warehouses.GetZones(robot.WarehouseId).Any(zone =>
                zone.Kind == "charging" && position.Row >= zone.StartRow && position.Row < zone.StartRow + zone.Rows
                && position.Column >= zone.StartColumn && position.Column < zone.StartColumn + zone.Columns);
            if (!charged)
            { Error = "Sin carga inicial. Coloca el robot en una estación de carga antes de conectarlo."; return false; }
            var assembly = Path.Combine(AppContext.BaseDirectory, "robots", "Switchyard.Robot.dll");
            var address = server.Features.Get<IServerAddressesFeature>()?.Addresses
                .Select(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null)
                .FirstOrDefault(uri => uri is { Scheme: "http", IsLoopback: true });
            if (!File.Exists(assembly) || address is null)
            { Error = "Compila la solución y sirve la API en una dirección HTTP local para conectar la simulación."; return false; }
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
                Error = null;
                return true;
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                logger.LogError(exception, "No se pudo iniciar el robot {RobotId}.", id);
                Error = "No se pudo conectar el robot. Comprueba que dotnet está disponible y reintenta.";
                return false;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => ready.TrySetResult());
        await ready.Task.WaitAsync(stoppingToken);
        if (Warehouse is not null) Start();
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            lock (_gate)
            {
                foreach (var process in _processes.Values)
                {
                    try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) { /* The process exited while stopping. */ }
                    process.Dispose();
                }
                _processes.Clear();
            }
        }
    }
}
