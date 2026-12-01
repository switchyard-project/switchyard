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

    public TransportTaskResponse? Create(CreateTransportTaskRequest request)
    {
        var pickup = request.Pickup.Trim();
        var destination = request.Destination.Trim();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO transport_tasks (
                pickup, destination, warehouse_id, pickup_row, pickup_column, destination_row, destination_column)
            SELECT $pickup, $destination, $warehouseId, $pickupRow, $pickupColumn, $destinationRow, $destinationColumn
            WHERE $pickupRow IS NULL OR NOT EXISTS (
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

        return command.ExecuteScalar() is long id
            ? new TransportTaskResponse(id, pickup, destination, TransportTaskResponse.Pending, null,
                request.WarehouseId, request.PickupCell, request.DestinationCell)
            : null;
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
        command.CommandText = """
            SELECT id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up
            FROM transport_tasks
            WHERE warehouse_id = $warehouseId
            ORDER BY id;
            """;

        command.Parameters.AddWithValue("$warehouseId", warehouseId);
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
        command.CommandText = """
            SELECT id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up
            FROM transport_tasks
            WHERE robot_id = $robotId AND completed = 0;
            """;
        command.Parameters.AddWithValue("$robotId", robotId);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public TransportTaskResponse? Claim(string robotId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        // Elegir y asignar en una misma escritura para que dos peticiones no elijan la misma tarea.
        command.CommandText = """
            UPDATE transport_tasks
            SET robot_id = $robotId
            WHERE id = (
                SELECT id FROM transport_tasks
                WHERE warehouse_id = (SELECT warehouse_id FROM robots WHERE id = $robotId)
                    AND completed = 0 AND (robot_id = $robotId OR (robot_id IS NULL AND (pickup_row IS NULL OR EXISTS (SELECT 1 FROM robot_positions WHERE robot_id=$robotId))))
                ORDER BY robot_id IS NULL, id
                LIMIT 1
            )
            RETURNING id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up;
            """;
        command.Parameters.AddWithValue("$robotId", robotId);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadTask(reader) : null;
    }

    public TransportTaskResponse? Assign(long id, string robotId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // One atomic write competes safely with Claim and other manual assignments.
        command.CommandText = """
            UPDATE transport_tasks SET robot_id = $robotId
            WHERE id = $id AND completed = 0 AND (robot_id IS NULL OR robot_id = $robotId)
                AND warehouse_id = (SELECT warehouse_id FROM robots WHERE id = $robotId)
                AND NOT EXISTS (
                    SELECT 1 FROM transport_tasks other
                    WHERE other.robot_id = $robotId AND other.completed = 0 AND other.id <> $id
                )
            RETURNING id, pickup, destination, robot_id, completed, warehouse_id,
                pickup_row, pickup_column, destination_row, destination_column, route_step, picked_up;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$robotId", robotId);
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
