using System.Diagnostics;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Switchyard.Api.Security;

namespace Switchyard.Api.Demo;

// Owns only the child processes it creates. No shell, user-supplied executable or synthetic movement.
public sealed class DemoFleet(IHostApplicationLifetime lifetime, IServer server, AccountRepository accounts,
    ILogger<DemoFleet> logger) : BackgroundService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Process> _processes = [];
    public DemoWarehouse? Warehouse { get; set; }
    public string? Error { get; private set; }

    public int RunningCount
    {
        get { lock (_gate) return _processes.Values.Count(process => !process.HasExited); }
    }

    public bool Start()
    {
        lock (_gate)
        {
            if (Warehouse is null) return false;
            var assembly = Path.Combine(AppContext.BaseDirectory, "robots", "Switchyard.Robot.dll");
            var address = server.Features.Get<IServerAddressesFeature>()?.Addresses
                .Select(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null)
                .FirstOrDefault(uri => uri is { Scheme: "http", IsLoopback: true });
            if (!File.Exists(assembly) || address is null)
            {
                Error = "La demo necesita compilar la solución y servir la API en una dirección HTTP local.";
                return false;
            }
            try
            {
                foreach (var id in Warehouse.RobotIds)
                {
                    if (_processes.TryGetValue(id, out var previous))
                    {
                        if (!previous.HasExited) continue;
                        previous.Dispose();
                    }
                    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
                    start.ArgumentList.Add(assembly);
                    start.ArgumentList.Add("--auto");
                    start.ArgumentList.Add(id);
                    start.ArgumentList.Add(address.ToString());
                    start.Environment["SWITCHYARD_ROBOT_TOKEN"] = accounts.IssueRobotToken(id);
                    _processes[id] = Process.Start(start) ?? throw new InvalidOperationException("No se pudo iniciar el cliente robot.");
                }
                Error = null;
                return true;
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                logger.LogError(exception, "No se pudo iniciar la flota de demostración.");
                Error = "No se pudieron iniciar todos los robots. Comprueba que dotnet está disponible y pulsa Reintentar.";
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
