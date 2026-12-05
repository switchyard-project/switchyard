using System.Globalization;
using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class RobotRepository
{
    private readonly string _connectionString;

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
            VALUES ($id, $registeredAt, $warehouseId, $name, $controlMode)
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
        command.CommandText = """
            SELECT r.id, r.registered_at, r.warehouse_id, p.row_index, p.column_index, COALESCE(r.name,r.id), r.control_mode,
                r.connection_enabled AND EXISTS (SELECT 1 FROM robot_signals s WHERE s.robot_id=r.id AND s.status<>'offline'
                    AND s.last_seen>=strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow)), r.client_kind, r.connection_enabled
            FROM robots r LEFT JOIN robot_positions p ON p.robot_id = r.id
            WHERE r.id = $id;
            """;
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
        command.CommandText = """
            SELECT r.id, r.registered_at, r.warehouse_id, p.row_index, p.column_index, COALESCE(r.name,r.id), r.control_mode,
                r.connection_enabled AND EXISTS (SELECT 1 FROM robot_signals s WHERE s.robot_id=r.id AND s.status<>'offline'
                    AND s.last_seen>=strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow)), r.client_kind, r.connection_enabled
            FROM robots r LEFT JOIN robot_positions p ON p.robot_id = r.id
            WHERE r.warehouse_id = $warehouseId ORDER BY r.id;
            """;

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
            DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture), reader.GetInt64(2), position, reader.GetString(5), reader.GetString(6), reader.GetBoolean(7), reader.GetString(8), reader.GetBoolean(9));
    }
}
