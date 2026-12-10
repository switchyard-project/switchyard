using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class WarehouseActivityRepository
{
    private readonly string _connectionString;

    public WarehouseActivityRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            DefaultTimeout = 5,
            ForeignKeys = true
        }.ToString();
    }

    public WarehouseActivityResponse? Get(long warehouseId, bool parallel)
    {
        var snapshot = ReadSnapshot(warehouseId);
        if (snapshot is null) return null;
        var (warehouse, zones, robots, tasks) = snapshot.Value;
        var positions = new Dictionary<string, RobotPosition>();
        foreach (var robot in robots)
        {
            if (robot.Position is not null) positions.Add(robot.Id, robot.Position);
        }

        var requests = new List<RouteRequest>();
        foreach (var task in tasks)
        {
            var target = task.PickedUp ? task.DestinationCell : task.PickupCell;
            if (task.Status == TransportTaskResponse.Assigned && target is not null && task.RobotId is not null
                && positions.TryGetValue(task.RobotId, out var start))
            {
                requests.Add(new RouteRequest(task.RobotId, start, target));
            }
        }

        var shelves = new bool[warehouse.Rows + 1, warehouse.Columns + 1];
        foreach (var zone in zones.Where(zone => zone.Kind == "shelf"))
        {
            for (var row = zone.StartRow; row < zone.StartRow + zone.Rows; row++)
            {
                for (var column = zone.StartColumn; column < zone.StartColumn + zone.Columns; column++)
                {
                    shelves[row, column] = true;
                }
            }
        }

        var routes = new RobotRouteResponse[requests.Count];
        void CalculateRoute(int index)
        {
            var request = requests[index];
            var blocked = (bool[,])shelves.Clone();
            foreach (var position in positions.Values)
            {
                if (position != request.Start) blocked[position.Row, position.Column] = true;
            }

            routes[index] = new RobotRouteResponse(request.RobotId, GridPath.FindPath(request.Start, request.Target, blocked));
        }

        var runInParallel = parallel && requests.Count > 1;
        var timer = Stopwatch.StartNew();
        if (runInParallel)
        {
            Parallel.ForEach(Enumerable.Range(0, requests.Count), CalculateRoute);
        }
        else
        {
            for (var index = 0; index < requests.Count; index++) CalculateRoute(index);
        }

        timer.Stop();
        return new WarehouseActivityResponse(zones, robots, tasks, routes, runInParallel, timer.Elapsed.TotalMilliseconds, warehouse);
    }

    private (WarehouseResponse, IReadOnlyList<ZoneResponse>, IReadOnlyList<RobotResponse>, IReadOnlyList<TransportTaskResponse>)?
        ReadSnapshot(long warehouseId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Keep dimensions, zones, robots and tasks on the same snapshot, and leave SQLite before running any BFS.
        using var transaction = connection.BeginTransaction(deferred: true);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var warehouse = WarehouseRepository.ReadById(command, warehouseId);
        if (warehouse is null) return null;
        var zones = WarehouseRepository.ReadZones(command, warehouseId);
        var robots = RobotRepository.ReadAll(command, warehouseId);
        var tasks = TransportTaskRepository.ReadAll(command, warehouseId, includeCompleted: false);
        return (warehouse, zones, robots, tasks);
    }

    private sealed record RouteRequest(string RobotId, RobotPosition Start, RobotPosition Target);
}
