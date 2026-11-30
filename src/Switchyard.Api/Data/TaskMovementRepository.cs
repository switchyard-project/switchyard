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
        var next = GridPath.FindNext(current, target, ReadObstacles(command, task));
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

    private static Movement? ReadMovement(SqliteCommand command)
    {
        command.CommandText = """
            SELECT t.warehouse_id, w.rows, w.columns, t.pickup_row, t.pickup_column,
                t.destination_row, t.destination_column, t.route_step, t.picked_up, t.completed,
                p.row_index, p.column_index
            FROM transport_tasks t JOIN warehouses w ON w.id = t.warehouse_id
            LEFT JOIN robot_positions p ON p.robot_id = t.robot_id
            WHERE t.id = $taskId AND t.robot_id = $robotId AND t.pickup_row IS NOT NULL;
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

    private static bool[,] ReadObstacles(SqliteCommand command, Movement task)
    {
        command.CommandText = """
            SELECT start_row, start_column, rows, columns FROM warehouse_zones
                WHERE warehouse_id = $warehouseId AND kind = 'shelf'
            UNION ALL
            SELECT row_index, column_index, 1, 1 FROM robot_positions
                WHERE warehouse_id = $warehouseId AND robot_id <> $robotId;
            """;
        command.Parameters.AddWithValue("$warehouseId", task.WarehouseId);

        var blocked = new bool[task.Rows + 1, task.Columns + 1];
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
                    blocked[row, column] = true;
                }
            }
        }

        return blocked;
    }

    private sealed record Movement(long WarehouseId, int Rows, int Columns, RobotPosition Pickup,
        RobotPosition Destination, long Step, bool PickedUp, bool Completed, RobotPosition? Position);
}
