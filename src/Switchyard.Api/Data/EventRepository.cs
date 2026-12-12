using Microsoft.Data.Sqlite;

namespace Switchyard.Api.Data;

public sealed record WarehouseEvent(long Id, long WarehouseId, string RobotName, long? TaskId, string Kind, string Message, string CreatedAt);

public sealed class EventRepository(string databasePath)
{
    internal const string CommunicationWindow = "-15 seconds";

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = databasePath, ForeignKeys = true, Pooling = false, DefaultTimeout = 5 }.ToString());
        connection.Open();
        return connection;
    }

    public IReadOnlyList<WarehouseEvent> Get(long warehouseId, long after)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT e.id,e.warehouse_id,COALESCE(r.name,r.id,'Sistema'),e.task_id,e.kind,e.message,e.created_at
            FROM warehouse_events e LEFT JOIN robots r ON r.id=e.robot_id
            WHERE e.warehouse_id=$warehouse AND e.id>$after
                AND ($after<>0 OR e.id IN (SELECT id FROM warehouse_events WHERE warehouse_id=$warehouse ORDER BY id DESC LIMIT 100))
            ORDER BY e.id LIMIT 100;
            """;
        command.Parameters.AddWithValue("$warehouse", warehouseId);
        command.Parameters.AddWithValue("$after", after);
        using var reader = command.ExecuteReader();
        var events = new List<WarehouseEvent>();
        while (reader.Read()) events.Add(new(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetInt64(3), reader.GetString(4), reader.GetString(5), reader.GetString(6)));
        return events;
    }

    public void Signal(string robotId, string status, long? taskId = null)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO warehouse_events(warehouse_id,robot_id,task_id,kind,message)
            SELECT warehouse_id,id,$task,$status,$message FROM robots WHERE id=$robot AND (connection_enabled=1 OR $status='offline')
            AND NOT EXISTS(SELECT 1 FROM robot_signals WHERE robot_id=$robot AND status=$status);
            INSERT INTO robot_signals(robot_id,status) SELECT id,$status FROM robots WHERE id=$robot AND (connection_enabled=1 OR $status='offline')
            ON CONFLICT(robot_id) DO UPDATE SET status=excluded.status,last_seen=strftime('%Y-%m-%dT%H:%M:%fZ','now');
            """;
        command.Parameters.AddWithValue("$robot", robotId);
        command.Parameters.AddWithValue("$task", (object?)taskId ?? DBNull.Value);
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$message", status switch
        {
            "blocked" => "No hay camino libre. El robot espera y volverá a intentarlo.",
            "unplaced" => "El robot necesita una posición en el plano.",
            "offline" => "El robot ha dejado de responder.",
            _ => "Robot en comunicación con el servidor"
        });
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void Touch(string robotId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT status FROM robot_signals WHERE robot_id=$id;";
        command.Parameters.AddWithValue("$id", robotId);
        var status = command.ExecuteScalar() as string;
        Signal(robotId, status is null or "offline" ? "online" : status);
    }

    public void DetectDisconnected()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO warehouse_events(warehouse_id,robot_id,kind,message)
            SELECT r.warehouse_id,r.id,'offline','Sin comunicación durante más de 15 segundos.'
            FROM robot_signals s JOIN robots r ON r.id=s.robot_id
            WHERE s.status<>'offline' AND s.last_seen<strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow);
            UPDATE robot_signals SET status='offline' WHERE status<>'offline'
                AND last_seen<strftime('%Y-%m-%dT%H:%M:%fZ','now',$communicationWindow);
            """;
        command.Parameters.AddWithValue("$communicationWindow", CommunicationWindow);
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
