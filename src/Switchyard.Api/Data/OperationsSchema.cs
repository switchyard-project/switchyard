using Microsoft.Data.Sqlite;

namespace Switchyard.Api.Data;

internal static class OperationsSchema
{
    public static void Initialize(SqliteCommand command)
    {
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('robots') WHERE name = 'name';";
        if ((long)command.ExecuteScalar()! == 0)
        {
            command.CommandText = "ALTER TABLE robots ADD COLUMN name TEXT; UPDATE robots SET name = id;";
            command.ExecuteNonQuery();
        }
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('robots') WHERE name = 'control_mode';";
        if ((long)command.ExecuteScalar()! == 0)
        {
            command.CommandText = "ALTER TABLE robots ADD COLUMN control_mode TEXT NOT NULL DEFAULT 'automatic' CHECK(control_mode IN ('manual','automatic'));";
            command.ExecuteNonQuery();
        }
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('robots') WHERE name = 'client_kind';";
        if ((long)command.ExecuteScalar()! == 0)
        {
            // Old registrations may belong to another machine: never adopt them automatically.
            command.CommandText = """
                ALTER TABLE robots ADD COLUMN client_kind TEXT NOT NULL DEFAULT 'external' CHECK(client_kind IN ('local','external'));
                ALTER TABLE robots ADD COLUMN connection_enabled INTEGER NOT NULL DEFAULT 1 CHECK(connection_enabled IN (0,1));
                """;
            command.ExecuteNonQuery();
        }
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS retired_warehouse_ids (id INTEGER PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS retired_robot_ids (id TEXT PRIMARY KEY NOT NULL);
            CREATE TABLE IF NOT EXISTS users (
                id INTEGER PRIMARY KEY, email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                name TEXT NOT NULL, role TEXT NOT NULL CHECK(role IN ('admin','manager','employee')),
                password_hash TEXT NOT NULL, version INTEGER NOT NULL DEFAULT 1,
                active INTEGER NOT NULL DEFAULT 1 CHECK(active IN (0,1))
            );
            CREATE TABLE IF NOT EXISTS user_warehouses (
                user_id INTEGER NOT NULL REFERENCES users(id), warehouse_id INTEGER NOT NULL REFERENCES warehouses(id),
                PRIMARY KEY(user_id, warehouse_id)
            );
            CREATE TABLE IF NOT EXISTS robot_credentials (
                robot_id TEXT PRIMARY KEY REFERENCES robots(id), token_hash TEXT NOT NULL UNIQUE
            );
            CREATE TABLE IF NOT EXISTS warehouse_events (
                id INTEGER PRIMARY KEY AUTOINCREMENT, warehouse_id INTEGER NOT NULL REFERENCES warehouses(id),
                robot_id TEXT REFERENCES robots(id), task_id INTEGER, kind TEXT NOT NULL, message TEXT NOT NULL,
                created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
            );
            CREATE INDEX IF NOT EXISTS warehouse_events_cursor ON warehouse_events(warehouse_id,id);
            CREATE INDEX IF NOT EXISTS warehouse_completed_tasks ON warehouse_events(warehouse_id,task_id,robot_id,created_at)
                WHERE kind='completed';
            CREATE TABLE IF NOT EXISTS robot_signals (
                robot_id TEXT PRIMARY KEY REFERENCES robots(id), status TEXT NOT NULL,
                last_seen TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now'))
            );
            CREATE TRIGGER IF NOT EXISTS task_assigned_event AFTER UPDATE OF robot_id ON transport_tasks
            WHEN OLD.robot_id IS NULL AND NEW.robot_id IS NOT NULL
            BEGIN
                INSERT INTO warehouse_events(warehouse_id, robot_id, task_id, kind, message)
                VALUES(NEW.warehouse_id, NEW.robot_id, NEW.id, 'assigned', 'Tarea asignada');
            END;
            CREATE TRIGGER IF NOT EXISTS task_completed_event AFTER UPDATE OF completed ON transport_tasks
            WHEN OLD.completed=0 AND NEW.completed=1
            BEGIN
                INSERT INTO warehouse_events(warehouse_id, robot_id, task_id, kind, message)
                VALUES(NEW.warehouse_id, NEW.robot_id, NEW.id, 'completed', 'Entrega completada');
            END;
            """;
        command.ExecuteNonQuery();
    }
}
