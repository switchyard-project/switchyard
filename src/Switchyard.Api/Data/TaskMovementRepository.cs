using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class TaskMovementRepository
{
    private readonly string _connectionString;

    public TaskMovementRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            DefaultTimeout = 5,
            ForeignKeys = true
        }.ToString();
    }

    public RobotStepResponse? Advance(string robotId, long taskId, long step)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Keep the map snapshot and the position write in the same writer transaction.
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$robotId", robotId);
        command.Parameters.AddWithValue("$taskId", taskId);

        var task = ReadMovement(command);
        if (task is null) return null;
        if (step > task.Step && step - task.Step != 1)
            return new RobotStepResponse(RobotStepResponse.OutOfOrder, task.Position, task.PickedUp);
        if (task.Completed) return new RobotStepResponse(RobotStepResponse.Completed, task.Position, true);
        if (task.Position is not { } current)
            return new RobotStepResponse(RobotStepResponse.Unplaced, null, task.PickedUp);
        if (step <= task.Step) return new RobotStepResponse(RobotStepResponse.Moving, current, task.PickedUp);

        var pickedUp = task.PickedUp || current == task.Pickup;
        var target = pickedUp ? task.Destination : task.Pickup;
        command.Parameters.AddWithValue("$warehouseId", task.WarehouseId);
        var next = GridPath.FindNext(current, target, ReadObstacles(command, task.Rows, task.Columns));
        if (next is null && pickedUp == task.PickedUp)
            return new RobotStepResponse(RobotStepResponse.Blocked, current, pickedUp);

        var position = next ?? current;
        pickedUp |= position == task.Pickup;
        var completed = pickedUp && position == task.Destination;

        command.CommandText = """
            UPDATE robot_positions SET row_index = $row, column_index = $column WHERE robot_id = $robotId;
            UPDATE transport_tasks SET route_step = $step, picked_up = $pickedUp, completed = $completed
                WHERE id = $taskId;
            """;
        command.Parameters.AddWithValue("$row", position.Row);
        command.Parameters.AddWithValue("$column", position.Column);
        command.Parameters.AddWithValue("$step", step);
        command.Parameters.AddWithValue("$pickedUp", pickedUp);
        command.Parameters.AddWithValue("$completed", completed);
        command.ExecuteNonQuery();
        transaction.Commit();

        return new RobotStepResponse(
            completed ? RobotStepResponse.Completed : next is null ? RobotStepResponse.Blocked : RobotStepResponse.Moving,
            position, pickedUp);
    }

    public RobotPosition? AdvanceTowardsCharging(string robotId, RobotPosition expectedPosition)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$robotId", robotId);
        command.Parameters.AddWithValue("$expectedRow", expectedPosition.Row);
        command.Parameters.AddWithValue("$expectedColumn", expectedPosition.Column);

        // A task assigned between the client's GET and PUT must take priority.
        var warehouse = ReadIdleWarehouse(command);
        if (warehouse is null) return null;
        command.Parameters.AddWithValue("$warehouseId", warehouse.Id);
        var chargingCells = ReadChargingCells(command);
        if (chargingCells.Count == 0 || chargingCells.Contains(expectedPosition)) return null;

        var obstacles = ReadObstacles(command, warehouse.Rows, warehouse.Columns);
        var next = GridPath.FindNext(expectedPosition, obstacles, chargingCells.Contains);
        if (next is null) return null;

        command.CommandText = """
            UPDATE robot_positions SET row_index = $row, column_index = $column WHERE robot_id = $robotId;
            """;
        command.Parameters.AddWithValue("$row", next.Row);
        command.Parameters.AddWithValue("$column", next.Column);
        command.ExecuteNonQuery();
        transaction.Commit();
        return next;
    }

    private static ChargingWarehouse? ReadIdleWarehouse(SqliteCommand command)
    {
        command.CommandText = """
            SELECT w.id, w.rows, w.columns
            FROM robot_positions p JOIN warehouses w ON w.id = p.warehouse_id
            WHERE EXISTS (SELECT 1 FROM robots WHERE id=$robotId AND connection_enabled=1)
                AND p.robot_id = $robotId AND p.row_index = $expectedRow AND p.column_index = $expectedColumn
                AND EXISTS (SELECT 1 FROM transport_tasks WHERE robot_id = $robotId AND completed = 1)
                AND NOT EXISTS (SELECT 1 FROM transport_tasks WHERE robot_id = $robotId AND completed = 0);
            """;
        using var reader = command.ExecuteReader();
        return reader.Read() ? new ChargingWarehouse(reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2)) : null;
    }

    private static HashSet<RobotPosition> ReadChargingCells(SqliteCommand command)
    {
        command.CommandText = """
            SELECT start_row, start_column, rows, columns FROM warehouse_zones
            WHERE warehouse_id = $warehouseId AND kind = 'charging';
            """;
        var cells = new HashSet<RobotPosition>(ReadRectangleCells(command));
        if (cells.Count == 0) return cells;

        // Leave pickup and delivery cells clear for known unfinished tasks.
        command.CommandText = """
            SELECT pickup_row, pickup_column, destination_row, destination_column FROM transport_tasks
            WHERE warehouse_id = $warehouseId AND completed = 0 AND pickup_row IS NOT NULL;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            cells.Remove(new RobotPosition(reader.GetInt32(0), reader.GetInt32(1)));
            cells.Remove(new RobotPosition(reader.GetInt32(2), reader.GetInt32(3)));
        }

        return cells;
    }

    private static Movement? ReadMovement(SqliteCommand command)
    {
        command.CommandText = """
            SELECT t.warehouse_id, w.rows, w.columns, t.pickup_row, t.pickup_column,
                t.destination_row, t.destination_column, t.route_step, t.picked_up, t.completed,
                p.row_index, p.column_index
            FROM transport_tasks t JOIN warehouses w ON w.id = t.warehouse_id
            LEFT JOIN robot_positions p ON p.robot_id = t.robot_id
            WHERE t.id = $taskId AND t.robot_id = $robotId AND t.pickup_row IS NOT NULL
                AND EXISTS (SELECT 1 FROM robots WHERE id=$robotId AND connection_enabled=1);
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;

        return new Movement(
            reader.GetInt64(0), reader.GetInt32(1), reader.GetInt32(2),
            new RobotPosition(reader.GetInt32(3), reader.GetInt32(4)),
            new RobotPosition(reader.GetInt32(5), reader.GetInt32(6)),
            reader.GetInt64(7), reader.GetBoolean(8), reader.GetBoolean(9),
            reader.IsDBNull(10) ? null : new RobotPosition(reader.GetInt32(10), reader.GetInt32(11)));
    }

    private static bool[,] ReadObstacles(SqliteCommand command, int rows, int columns)
    {
        command.CommandText = """
            SELECT start_row, start_column, rows, columns FROM warehouse_zones
                WHERE warehouse_id = $warehouseId AND kind = 'shelf'
            UNION ALL
            SELECT row_index, column_index, 1, 1 FROM robot_positions
                WHERE warehouse_id = $warehouseId AND robot_id <> $robotId;
            """;
        var blocked = new bool[rows + 1, columns + 1];
        foreach (var cell in ReadRectangleCells(command)) blocked[cell.Row, cell.Column] = true;
        return blocked;
    }

    internal static IEnumerable<RobotPosition> ReadRectangleCells(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var startRow = reader.GetInt32(0);
            var startColumn = reader.GetInt32(1);
            var endRow = startRow + reader.GetInt32(2);
            var endColumn = startColumn + reader.GetInt32(3);
            for (var row = startRow; row < endRow; row++)
            {
                for (var column = startColumn; column < endColumn; column++)
                {
                    yield return new RobotPosition(row, column);
                }
            }
        }
    }

    private sealed record ChargingWarehouse(long Id, int Rows, int Columns);

    private sealed record Movement(long WarehouseId, int Rows, int Columns, RobotPosition Pickup,
        RobotPosition Destination, long Step, bool PickedUp, bool Completed, RobotPosition? Position);
}
