using System.Globalization;
using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class RobotRepository
{
    private readonly string _connectionString;

    private const string RobotSelect = """
            SELECT r.id, r.registered_at, r.warehouse_id, p.row_index, p.column_index, COALESCE(r.name,r.id), r.control_mode,
                r.connection_enabled AND EXISTS (SELECT 1 FROM robot_signals s WHERE s.robot_id=r.id AND s.status<>'offline'
                    AND s.last_seen>=strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow)), r.client_kind, r.connection_enabled,
                EXISTS (SELECT 1 FROM robot_credentials c WHERE c.robot_id=r.id),
                (SELECT t.id FROM transport_tasks t WHERE t.robot_id=r.id AND t.completed=0)
            FROM robots r LEFT JOIN robot_positions p ON p.robot_id = r.id
            """;

    public RobotRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            DefaultTimeout = 5,
            ForeignKeys = true
        }.ToString();
    }

    public bool TryAdd(RobotResponse robot)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO robots (id, registered_at, warehouse_id, name, control_mode)
            SELECT $id, $registeredAt, id, $name, $controlMode FROM warehouses WHERE id=$warehouseId
                AND NOT EXISTS (SELECT 1 FROM retired_robot_ids WHERE id=$id)
            ON CONFLICT(id) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", robot.Id);
        command.Parameters.AddWithValue("$name", robot.Name ?? robot.Id);
        command.Parameters.AddWithValue("$controlMode", robot.ControlMode);
        command.Parameters.AddWithValue("$warehouseId", robot.WarehouseId);
        command.Parameters.AddWithValue("$registeredAt",
            robot.RegisteredAt.ToString("O", CultureInfo.InvariantCulture));

        return command.ExecuteNonQuery() == 1;
    }

    public RobotResponse? GetById(string id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = RobotSelect + " WHERE r.id = $id;";
        command.Parameters.AddWithValue("$id", id);

        command.Parameters.AddWithValue("$communicationWindow", EventRepository.CommunicationWindow);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRobot(reader) : null;
    }

    public IReadOnlyList<RobotResponse> GetAll(long warehouseId = 1)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        return ReadAll(command, warehouseId);
    }

    internal static IReadOnlyList<RobotResponse> ReadAll(SqliteCommand command, long warehouseId)
    {
        command.Parameters.Clear();
        command.CommandText = RobotSelect + " WHERE r.warehouse_id = $warehouseId ORDER BY r.id;";

        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        command.Parameters.AddWithValue("$communicationWindow", EventRepository.CommunicationWindow);
        using var reader = command.ExecuteReader();
        var robots = new List<RobotResponse>();
        while (reader.Read())
        {
            robots.Add(ReadRobot(reader));
        }

        return robots;
    }

    public bool Rename(string id, string name)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE robots SET name=$name WHERE id=$id;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name.Trim());
        return command.ExecuteNonQuery() == 1;
    }

    internal string? Delete(string id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$window", EventRepository.CommunicationWindow);
        command.CommandText = """
            SELECT CASE
              WHEN NOT EXISTS (SELECT 1 FROM robots WHERE id=$id) THEN 'El robot ya no existe.'
              WHEN EXISTS (SELECT 1 FROM robots r JOIN robot_signals s ON s.robot_id=r.id
                WHERE r.id=$id AND r.connection_enabled=1 AND s.status<>'offline'
                AND s.last_seen>=strftime('%Y-%m-%dT%H:%M:%fZ','now',$window)) THEN 'El robot está conectado.'
              WHEN EXISTS (SELECT 1 FROM transport_tasks WHERE robot_id=$id AND completed=0)
                THEN 'El robot tiene una tarea asignada.'
              WHEN EXISTS (SELECT 1 FROM transport_tasks WHERE robot_id=$id)
                THEN 'El robot tiene tareas completadas en el historial.'
              WHEN EXISTS (SELECT 1 FROM warehouse_events WHERE robot_id=$id)
                THEN 'El historial de eventos conserva referencias a este robot.'
            END;
            """;
        if (command.ExecuteScalar() is string error) return error;
        command.CommandText = """
            INSERT INTO retired_robot_ids(id) VALUES($id);
            DELETE FROM robot_credentials WHERE robot_id=$id;
            DELETE FROM robot_signals WHERE robot_id=$id;
            DELETE FROM robot_positions WHERE robot_id=$id;
            DELETE FROM robots WHERE id=$id;
            """;
        try { command.ExecuteNonQuery(); }
        catch (SqliteException exception) when (exception.SqliteExtendedErrorCode == 787)
        { return "Otros registros de la base de datos hacen referencia a este robot."; }
        transaction.Commit();
        return null;
    }

    public bool SetControlMode(string id, string controlMode)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // A single write serializes mode changes with automatic assignment transactions.
        command.CommandText = "UPDATE robots SET control_mode=$mode WHERE id=$id;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$mode", controlMode);
        return command.ExecuteNonQuery() == 1;
    }

    public bool TrySetPosition(string id, RobotPosition position)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        // Validate and write together so concurrent placements cannot claim the same cell.
        command.CommandText = """
            INSERT INTO robot_positions (robot_id, warehouse_id, row_index, column_index)
            SELECT r.id, r.warehouse_id, $row, $column
            FROM robots r JOIN warehouses w ON w.id = r.warehouse_id
            WHERE r.id = $id AND $row BETWEEN 1 AND w.rows AND $column BETWEEN 1 AND w.columns
                AND NOT EXISTS (
                    SELECT 1 FROM robot_positions p
                    WHERE p.warehouse_id = r.warehouse_id AND p.row_index = $row
                        AND p.column_index = $column AND p.robot_id <> r.id
                )
                AND NOT EXISTS (
                    SELECT 1 FROM warehouse_zones z
                    WHERE z.warehouse_id = r.warehouse_id AND z.kind = 'shelf'
                        AND $row >= z.start_row AND $row < z.start_row + z.rows
                        AND $column >= z.start_column AND $column < z.start_column + z.columns
                )
            ON CONFLICT(robot_id) DO UPDATE SET row_index = excluded.row_index, column_index = excluded.column_index;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$row", position.Row);
        command.Parameters.AddWithValue("$column", position.Column);

        return command.ExecuteNonQuery() == 1;
    }

    private static RobotResponse ReadRobot(SqliteDataReader reader)
    {
        var position = reader.IsDBNull(3) ? null : new RobotPosition(reader.GetInt32(3), reader.GetInt32(4));
        return new RobotResponse(
            reader.GetString(0),
            DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture), reader.GetInt64(2), position, reader.GetString(5), reader.GetString(6), reader.GetBoolean(7), reader.GetString(8), reader.GetBoolean(9),
            HasCredential: reader.GetBoolean(10), AssignedTaskId: reader.IsDBNull(11) ? null : reader.GetInt64(11));
    }
}
