using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Api.Data;

public sealed class WarehouseRepository
{
    private readonly string _connectionString;

    public WarehouseRepository(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false,
            ForeignKeys = true,
            DefaultTimeout = 5
        }.ToString();
    }

    // A stale request for a deleted warehouse must never address a newly created one.
    internal const string InsertWarehouse = """
        INSERT INTO warehouses (id, name, rows, columns)
        SELECT MAX(COALESCE((SELECT MAX(id) FROM warehouses),0), COALESCE((SELECT MAX(id) FROM retired_warehouse_ids),0))+1,
            $name, $rows, $columns WHERE true
        ON CONFLICT(name) DO NOTHING RETURNING id;
        """;

    public WarehouseResponse? Create(CreateWarehouseRequest request)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = InsertWarehouse;
        command.Parameters.AddWithValue("$name", request.Name.Trim());
        command.Parameters.AddWithValue("$rows", request.Rows);
        command.Parameters.AddWithValue("$columns", request.Columns);
        var id = command.ExecuteScalar();
        return id is long value ? new WarehouseResponse(value, request.Name.Trim(), request.Rows, request.Columns, 0) : null;
    }

    public IReadOnlyList<WarehouseResponse> GetAll()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT w.id, w.name, w.rows, w.columns, COUNT(r.id)
            FROM warehouses w LEFT JOIN robots r ON r.warehouse_id = w.id
            GROUP BY w.id ORDER BY w.id;
            """;
        using var reader = command.ExecuteReader();
        var warehouses = new List<WarehouseResponse>();
        while (reader.Read()) warehouses.Add(ReadWarehouse(reader));
        return warehouses;
    }

    public WarehouseResponse? GetById(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        return ReadById(command, id);
    }

    internal static WarehouseResponse? ReadById(SqliteCommand command, long id)
    {
        command.CommandText = """
            SELECT w.id, w.name, w.rows, w.columns, COUNT(r.id)
            FROM warehouses w LEFT JOIN robots r ON r.warehouse_id = w.id
            WHERE w.id = $id GROUP BY w.id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadWarehouse(reader) : null;
    }

    public string? Update(long id, CreateWarehouseRequest request)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE warehouses SET name=$name, rows=$rows, columns=$columns
            WHERE id=$id
              AND NOT EXISTS (SELECT 1 FROM warehouse_zones WHERE warehouse_id=$id
                AND (start_row+rows-1>$rows OR start_column+columns-1>$columns))
              AND NOT EXISTS (SELECT 1 FROM robot_positions WHERE warehouse_id=$id
                AND (row_index>$rows OR column_index>$columns))
              AND NOT EXISTS (SELECT 1 FROM transport_tasks WHERE warehouse_id=$id
                AND (pickup_row>$rows OR destination_row>$rows OR pickup_column>$columns OR destination_column>$columns));
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", request.Name.Trim());
        command.Parameters.AddWithValue("$rows", request.Rows);
        command.Parameters.AddWithValue("$columns", request.Columns);
        try
        {
            return command.ExecuteNonQuery() == 1 ? null
                : "El almacén ha desaparecido o las nuevas dimensiones dejarían fuera una zona, un robot o una tarea.";
        }
        catch (SqliteException error) when (error.SqliteExtendedErrorCode == 2067)
        { return "Ya existe un almacén con ese nombre."; }
    }

    public string? Delete(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$id", id);
        command.CommandText = """
            SELECT CASE
                WHEN NOT EXISTS (SELECT 1 FROM warehouses WHERE id=$id) THEN 'El almacén ya no existe.'
                WHEN EXISTS (SELECT 1 FROM robots WHERE warehouse_id=$id) THEN 'El almacén tiene robots registrados.'
                WHEN EXISTS (SELECT 1 FROM transport_tasks WHERE warehouse_id=$id) THEN 'El almacén conserva tareas activas o históricas.'
                WHEN EXISTS (SELECT 1 FROM warehouse_events WHERE warehouse_id=$id) THEN 'El almacén conserva eventos históricos.'
            END;
            """;
        if (command.ExecuteScalar() is string error) return error;
        command.CommandText = """
            INSERT INTO retired_warehouse_ids(id) VALUES($id);
            DELETE FROM warehouse_zones WHERE warehouse_id=$id;
            DELETE FROM user_warehouses WHERE warehouse_id=$id;
            DELETE FROM warehouses WHERE id=$id;
            """;
        try { command.ExecuteNonQuery(); }
        catch (SqliteException exception) when (exception.SqliteExtendedErrorCode == 787)
        { return "El almacén está referenciado por otros datos, como la configuración de demostración."; }
        transaction.Commit();
        return null;
    }

    public IReadOnlyList<ZoneResponse> GetZones(long warehouseId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        return ReadZones(command, warehouseId);
    }

    internal static IReadOnlyList<ZoneResponse> ReadZones(SqliteCommand command, long warehouseId)
    {
        command.Parameters.Clear();
        command.CommandText = """
            SELECT id, name, kind, start_row, start_column, rows, columns
            FROM warehouse_zones WHERE warehouse_id = $warehouseId ORDER BY id;
            """;
        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        using var reader = command.ExecuteReader();
        var zones = new List<ZoneResponse>();
        while (reader.Read()) zones.Add(new ZoneResponse(reader.GetInt64(0), reader.GetString(1),
            reader.GetString(2), reader.GetInt32(3), reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6)));
        return zones;
    }

    public ZoneResponse? CreateZone(long warehouseId, CreateZoneRequest request) => SaveZone(warehouseId, request, null);

    public ZoneResponse? UpdateZone(long warehouseId, long zoneId, CreateZoneRequest request) => SaveZone(warehouseId, request, zoneId);

    private ZoneResponse? SaveZone(long warehouseId, CreateZoneRequest request, long? zoneId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // Checking overlap and inserting share one write, so concurrent requests cannot both win.
        command.CommandText = """
            INSERT INTO warehouse_zones (id, warehouse_id, name, kind, start_row, start_column, rows, columns)
            SELECT $zoneId, $warehouseId, $name, $kind, $startRow, $startColumn, $rows, $columns
            FROM warehouses w WHERE w.id = $warehouseId
                AND ($zoneId IS NULL OR EXISTS (SELECT 1 FROM warehouse_zones WHERE id = $zoneId AND warehouse_id = w.id))
                AND ($zoneId IS NULL OR NOT EXISTS (
                    SELECT 1 FROM warehouse_zones old JOIN transport_tasks t ON t.warehouse_id = old.warehouse_id
                    WHERE old.id = $zoneId AND t.completed = 0
                        AND (old.kind <> $kind OR old.start_row <> $startRow OR old.start_column <> $startColumn
                            OR old.rows <> $rows OR old.columns <> $columns)
                        AND ((t.pickup_row >= old.start_row AND t.pickup_row < old.start_row + old.rows
                            AND t.pickup_column >= old.start_column AND t.pickup_column < old.start_column + old.columns)
                        OR (t.destination_row >= old.start_row AND t.destination_row < old.start_row + old.rows
                            AND t.destination_column >= old.start_column AND t.destination_column < old.start_column + old.columns))
                ))
                AND $startRow + $rows - 1 <= w.rows AND $startColumn + $columns - 1 <= w.columns
                AND NOT EXISTS (
                    SELECT 1 FROM warehouse_zones z WHERE z.warehouse_id = w.id AND z.id <> COALESCE($zoneId, 0)
                    AND z.start_row < $startRow + $rows AND z.start_row + z.rows > $startRow
                    AND z.start_column < $startColumn + $columns AND z.start_column + z.columns > $startColumn
                )
                AND ($kind <> 'shelf' OR NOT EXISTS (
                    SELECT 1 FROM robot_positions p WHERE p.warehouse_id = w.id
                        AND p.row_index >= $startRow AND p.row_index < $startRow + $rows
                        AND p.column_index >= $startColumn AND p.column_index < $startColumn + $columns
                ))
                AND ($kind <> 'shelf' OR NOT EXISTS (
                    SELECT 1 FROM transport_tasks t WHERE t.warehouse_id = w.id AND t.completed = 0
                        AND ((t.pickup_row >= $startRow AND t.pickup_row < $startRow + $rows
                            AND t.pickup_column >= $startColumn AND t.pickup_column < $startColumn + $columns)
                        OR (t.destination_row >= $startRow AND t.destination_row < $startRow + $rows
                            AND t.destination_column >= $startColumn AND t.destination_column < $startColumn + $columns))
                ))
            ON CONFLICT(id) DO UPDATE SET name = excluded.name, kind = excluded.kind,
                start_row = excluded.start_row, start_column = excluded.start_column,
                rows = excluded.rows, columns = excluded.columns
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        command.Parameters.AddWithValue("$zoneId", (object?)zoneId ?? DBNull.Value);
        command.Parameters.AddWithValue("$name", request.Name.Trim());
        command.Parameters.AddWithValue("$kind", request.Kind);
        command.Parameters.AddWithValue("$startRow", request.StartRow);
        command.Parameters.AddWithValue("$startColumn", request.StartColumn);
        command.Parameters.AddWithValue("$rows", request.Rows);
        command.Parameters.AddWithValue("$columns", request.Columns);
        object? id;
        try { id = command.ExecuteScalar(); }
        catch (SqliteException error) when (error.SqliteErrorCode == 19) { return null; }
        return id is long value ? new ZoneResponse(value, request.Name.Trim(), request.Kind,
            request.StartRow, request.StartColumn, request.Rows, request.Columns) : null;
    }

    public bool DeleteZone(long warehouseId, long zoneId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM warehouse_zones WHERE id = $id AND warehouse_id = $warehouseId
            AND NOT EXISTS (
                SELECT 1 FROM transport_tasks t WHERE t.warehouse_id = $warehouseId AND t.completed = 0
                AND ((t.pickup_row >= start_row AND t.pickup_row < start_row + rows
                    AND t.pickup_column >= start_column AND t.pickup_column < start_column + columns)
                OR (t.destination_row >= start_row AND t.destination_row < start_row + rows
                    AND t.destination_column >= start_column AND t.destination_column < start_column + columns))
            );
            """;
        command.Parameters.AddWithValue("$id", zoneId);
        command.Parameters.AddWithValue("$warehouseId", warehouseId);
        return command.ExecuteNonQuery() == 1;
    }

    private static WarehouseResponse ReadWarehouse(SqliteDataReader reader) =>
        new(reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetInt32(4));
}
