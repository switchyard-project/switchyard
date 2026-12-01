namespace Switchyard.Api.Data;

public sealed class RobotMonitor(EventRepository events, ILogger<RobotMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { events.DetectDisconnected(); }
            catch (Microsoft.Data.Sqlite.SqliteException exception) { logger.LogWarning(exception, "No se pudo consultar la comunicación de la flota."); }
        }
    }
}
