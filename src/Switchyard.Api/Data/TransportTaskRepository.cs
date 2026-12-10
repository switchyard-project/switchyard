using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class TransportTaskRepository
{
    private readonly string _connectionString;

    public TransportTaskRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            DefaultTimeout = 5,
            ForeignKeys = true
        }.ToString();
    }

    public TransportTaskResponse? Create(CreateTransportTaskRequest request, string? manualRobotId = null)
    {
        var pickup = request.Pickup.Trim();
        var destination = request.Destination.Trim();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var transaction = manualRobotId is null ? null : connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO transport_tasks (
                pickup, destination, warehouse_id, pickup_row, pickup_column, destination_row, destination_column)
            SELECT $pickup, $destination, $warehouseId, $pickupRow, $pickupColumn, $destinationRow, $destinationColumn
            FROM warehouses w WHERE w.id=$warehouseId
              AND ($pickupRow IS NULL OR ($pickupRow BETWEEN 1 AND w.rows AND $destinationRow BETWEEN 1 AND w.rows
                AND $pickupColumn BETWEEN 1 AND w.columns AND $destinationColumn BETWEEN 1 AND w.columns))
              AND NOT EXISTS (
                SELECT 1 FROM warehouse_zones z
                WHERE z.warehouse_id = $warehouseId AND z.kind = 'shelf'
                    AND (($pickupRow >= z.start_row AND $pickupRow < z.start_row + z.rows
                        AND $pickupColumn >= z.start_column AND $pickupColumn < z.start_column + z.columns)
                    OR ($destinationRow >= z.start_row AND $destinationRow < z.start_row + z.rows
                        AND $destinationColumn >= z.start_column AND $destinationColumn < z.start_column + z.columns))
            )
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$warehouseId", request.WarehouseId);
        command.Parameters.AddWithValue("$pickup", pickup);
        command.Parameters.AddWithValue("$destination", destination);

        command.Parameters.AddWithValue("$pickupRow", (object?)request.PickupCell?.Row ?? DBNull.Value);
        command.Parameters.AddWithValue("$pickupColumn", (object?)request.PickupCell?.Column ?? DBNull.Value);
        command.Parameters.AddWithValue("$destinationRow", (object?)request.DestinationCell?.Row ?? DBNull.Value);
        command.Parameters.AddWithValue("$destinationColumn", (object?)request.DestinationCell?.Column ?? DBNull.Value);

        if (command.ExecuteScalar() is not long id) return null;
        if (manualRobotId is null)
            return new TransportTaskResponse(id, pickup, destination, TransportTaskResponse.Pending, null,
                request.WarehouseId, request.PickupCell, request.DestinationCell);

        var assigned = Assign(command, id, manualRobotId, manualOnly: true);
        if (assigned is not null) transaction!.Commit();
        return assigned;
    }

    public TransportTaskResponse? GetById(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up
            FROM transport_tasks
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public IReadOnlyList<TransportTaskResponse> GetAll(long warehouseId = 1)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        return ReadAll(command, warehouseId, includeCompleted: true);
    }

    public IReadOnlyList<CompletedTaskResponse> GetHistory(long warehouseId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.id, t.pickup, t.destination, t.pickup_row, t.pickup_column, t.destination_row, t.destination_column,
                r.id, COALESCE(r.name,r.id), MIN(strftime('%Y-%m-%dT%H:%M:%fZ',e.created_at)) AS completed_at
            FROM transport_tasks t JOIN robots r ON r.id=t.robot_id
            LEFT JOIN warehouse_events e ON e.warehouse_id=t.warehouse_id AND e.task_id=t.id
                AND e.robot_id=t.robot_id AND e.kind='completed' AND e.created_at GLOB '????-??-??[T ]??:??:??*'
            WHERE t.warehouse_id=$warehouse AND t.completed=1
            GROUP BY t.id ORDER BY completed_at DESC, t.id DESC;
            """;
        command.Parameters.AddWithValue("$warehouse", warehouseId);
        using var reader = command.ExecuteReader();
        var history = new List<CompletedTaskResponse>();
        while (reader.Read())
        {
            history.Add(new(reader.GetInt64(0), TransportTaskResponse.Completed, reader.GetString(7), reader.GetString(8),
                reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) || reader.IsDBNull(4) ? null : new RobotPosition(reader.GetInt32(3), reader.GetInt32(4)),
                reader.IsDBNull(5) || reader.IsDBNull(6) ? null : new RobotPosition(reader.GetInt32(5), reader.GetInt32(6)),
                reader.IsDBNull(9) ? null : reader.GetString(9)));
        }
        return history;
    }

    internal static IReadOnlyList<TransportTaskResponse> ReadAll(SqliteCommand command, long warehouseId, bool includeCompleted)
    {
        command.Parameters.Clear();
        command.CommandText = """
            SELECT id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up
            FROM transport_tasks
            WHERE warehouse_id = $warehouseId AND ($includeCompleted OR completed = 0)
            ORDER BY id;
            """;

        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        command.Parameters.AddWithValue("$includeCompleted", includeCompleted);
        using var reader = command.ExecuteReader();
        var tasks = new List<TransportTaskResponse>();
        while (reader.Read())
        {
            tasks.Add(ReadTask(reader));
        }

        return tasks;
    }

    public TransportTaskResponse? GetAssignedTask(string robotId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.Parameters.AddWithValue("$robotId", robotId);
        return ReadAssignedTask(command);
    }

    private static TransportTaskResponse? ReadAssignedTask(SqliteCommand command)
    {
        command.CommandText = """
            SELECT id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up
            FROM transport_tasks
            WHERE robot_id = $robotId AND completed = 0;
            """;

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public TransportTaskResponse? Claim(string robotId, bool useShortestPath)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // Read availability, routes and save the assignment under the same SQLite write lock.
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$robotId", robotId);
        var assigned = ReadAssignedTask(command);
        if (assigned is not null) return assigned;
        if (useShortestPath)
        {
            command.CommandText = "SELECT control_mode FROM robots WHERE id=$robotId;";
            if (command.ExecuteScalar() as string != RobotControlMode.Automatic) return null;
        }

        command.CommandText = "SELECT connection_enabled FROM robots WHERE id=$robotId;";
        if (command.ExecuteScalar() is not long enabled || enabled == 0) return null;

        AssignmentMap? map = null;
        foreach (var task in ReadPendingTasks(command, useShortestPath))
        {
            var nextRobot = robotId;
            if (useShortestPath && task.Pickup is not null)
            {
                map ??= ReadAssignmentMap(command, task.WarehouseId);
                if (map.Available.Count == 0) continue;
                var nearest = GridPath.FindNearest(task.Pickup, map.Blocked, map.Available.ContainsKey);
                if (nearest is null) continue;
                nextRobot = map.Available[nearest];
            }

            var result = Assign(command, task.Id, nextRobot);
            transaction.Commit();
            return nextRobot == robotId ? result : null;
        }

        return null;
    }

    public TransportTaskResponse? Assign(long id, string robotId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        return Assign(command, id, robotId);
    }

    private static TransportTaskResponse? Assign(SqliteCommand command, long id, string robotId, bool manualOnly = false)
    {
        command.Parameters.Clear();
        command.CommandText = """
            UPDATE transport_tasks SET robot_id = $robotId
            WHERE id = $id AND completed = 0 AND (robot_id IS NULL OR robot_id = $robotId)
                AND warehouse_id = (SELECT warehouse_id FROM robots WHERE id = $robotId AND (NOT $manualOnly OR control_mode='manual'))
                AND NOT EXISTS (
                    SELECT 1 FROM transport_tasks other
                    WHERE other.robot_id = $robotId AND other.completed = 0 AND other.id <> $id
                )
            RETURNING id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$robotId", robotId);
        command.Parameters.AddWithValue("$manualOnly", manualOnly);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public TransportTaskResponse? Complete(long id, string robotId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE transport_tasks
            SET completed = 1
            WHERE id = $id AND robot_id = $robotId AND (pickup_row IS NULL OR completed = 1)
                AND (completed = 1 OR EXISTS (SELECT 1 FROM robots WHERE id=$robotId AND connection_enabled=1))
            RETURNING id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$robotId", robotId);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public TransportTaskResponse? Update(long id, CreateTransportTaskRequest request)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE transport_tasks SET pickup = $pickup, destination = $destination,
                pickup_row = $pickupRow, pickup_column = $pickupColumn,
                destination_row = $destinationRow, destination_column = $destinationColumn
            WHERE id = $id AND warehouse_id = $warehouseId AND robot_id IS NULL AND completed = 0
            AND ($pickupRow IS NULL OR EXISTS (SELECT 1 FROM warehouses w WHERE w.id=$warehouseId
                AND $pickupRow BETWEEN 1 AND w.rows AND $destinationRow BETWEEN 1 AND w.rows
                AND $pickupColumn BETWEEN 1 AND w.columns AND $destinationColumn BETWEEN 1 AND w.columns))
            AND NOT EXISTS (
                SELECT 1 FROM warehouse_zones z WHERE z.warehouse_id = $warehouseId AND z.kind = 'shelf'
                AND (($pickupRow >= z.start_row AND $pickupRow < z.start_row + z.rows
                    AND $pickupColumn >= z.start_column AND $pickupColumn < z.start_column + z.columns)
                OR ($destinationRow >= z.start_row AND $destinationRow < z.start_row + z.rows
                    AND $destinationColumn >= z.start_column AND $destinationColumn < z.start_column + z.columns))
            )
            RETURNING id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$warehouseId", request.WarehouseId);
        command.Parameters.AddWithValue("$pickup", request.Pickup.Trim());
        command.Parameters.AddWithValue("$destination", request.Destination.Trim());
        command.Parameters.AddWithValue("$pickupRow", (object?)request.PickupCell?.Row ?? DBNull.Value);
        command.Parameters.AddWithValue("$pickupColumn", (object?)request.PickupCell?.Column ?? DBNull.Value);
        command.Parameters.AddWithValue("$destinationRow", (object?)request.DestinationCell?.Row ?? DBNull.Value);
        command.Parameters.AddWithValue("$destinationColumn", (object?)request.DestinationCell?.Column ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public bool Delete(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM transport_tasks WHERE id = $id AND robot_id IS NULL AND completed = 0;";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    private static List<PendingTask> ReadPendingTasks(SqliteCommand command, bool useShortestPath)
    {
        command.CommandText = """
            SELECT id, warehouse_id, pickup_row, pickup_column
            FROM transport_tasks
            WHERE warehouse_id = (SELECT warehouse_id FROM robots WHERE id = $robotId)
                AND robot_id IS NULL AND completed = 0
                AND ($useShortestPath OR pickup_row IS NULL
                    OR EXISTS (SELECT 1 FROM robot_positions WHERE robot_id = $robotId))
            ORDER BY id;
            """;
        command.Parameters.AddWithValue("$useShortestPath", useShortestPath);
        using var reader = command.ExecuteReader();
        var tasks = new List<PendingTask>();
        while (reader.Read())
        {
            var pickup = reader.IsDBNull(2) ? null : new RobotPosition(reader.GetInt32(2), reader.GetInt32(3));
            tasks.Add(new PendingTask(reader.GetInt64(0), reader.GetInt64(1), pickup));
        }

        return tasks;
    }

    private static AssignmentMap ReadAssignmentMap(SqliteCommand command, long warehouseId)
    {
        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        command.CommandText = "SELECT rows, columns FROM warehouses WHERE id = $warehouseId;";
        bool[,] blocked;
        using (var warehouse = command.ExecuteReader())
        {
            warehouse.Read();
            blocked = new bool[warehouse.GetInt32(0) + 1, warehouse.GetInt32(1) + 1];
        }

        command.CommandText = """
            SELECT start_row, start_column, rows, columns FROM warehouse_zones
            WHERE warehouse_id = $warehouseId AND kind = 'shelf';
            """;
        foreach (var cell in TaskMovementRepository.ReadRectangleCells(command)) blocked[cell.Row, cell.Column] = true;

        command.CommandText = """
            SELECT p.robot_id, p.row_index, p.column_index,
                EXISTS (
                    SELECT 1 FROM robot_signals s WHERE s.robot_id = p.robot_id AND s.status <> 'offline'
                        AND s.last_seen >= strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow)
                ) AND EXISTS (
                    SELECT 1 FROM robots r WHERE r.id = p.robot_id AND r.control_mode = 'automatic' AND r.connection_enabled = 1
                ) AND NOT EXISTS (
                    SELECT 1 FROM transport_tasks t WHERE t.robot_id = p.robot_id AND t.completed = 0
                )
            FROM robot_positions p WHERE p.warehouse_id = $warehouseId;
            """;
        command.Parameters.AddWithValue("$communicationWindow", EventRepository.CommunicationWindow);
        using var reader = command.ExecuteReader();
        var available = new Dictionary<RobotPosition, string>();
        while (reader.Read())
        {
            var cell = new RobotPosition(reader.GetInt32(1), reader.GetInt32(2));
            if (reader.GetBoolean(3)) available.Add(cell, reader.GetString(0));
            else blocked[cell.Row, cell.Column] = true;
        }

        return new AssignmentMap(blocked, available);
    }

    private sealed record PendingTask(long Id, long WarehouseId, RobotPosition? Pickup);

    private sealed record AssignmentMap(bool[,] Blocked, Dictionary<RobotPosition, string> Available);

    private static TransportTaskResponse ReadTask(SqliteDataReader reader)
    {
        var robotId = reader.IsDBNull(3) ? null : reader.GetString(3);
        var status = reader.GetBoolean(4)
            ? TransportTaskResponse.Completed
            : robotId is null ? TransportTaskResponse.Pending : TransportTaskResponse.Assigned;

        var pickupCell = reader.IsDBNull(6) ? null : new RobotPosition(reader.GetInt32(6), reader.GetInt32(7));
        var destinationCell = reader.IsDBNull(8) ? null : new RobotPosition(reader.GetInt32(8), reader.GetInt32(9));
        return new TransportTaskResponse(
            reader.GetInt64(0), reader.GetString(1), reader.GetString(2), status, robotId,
            reader.GetInt64(5), pickupCell, destinationCell, reader.GetInt64(10), reader.GetBoolean(11));
    }
}
