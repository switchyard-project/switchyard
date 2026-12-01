using Microsoft.Data.Sqlite;
using Switchyard.Api.Security;

namespace Switchyard.Api.Demo;

public sealed record DemoWarehouse(long Id, IReadOnlyList<string> RobotIds);

public static class DemoInitializer
{
    public static DemoWarehouse? Initialize(string path, IHostEnvironment environment, IConfiguration configuration, AccountRepository accounts)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("Demo:Enabled"))
        {
            var email = configuration["Bootstrap:AdminEmail"];
            var password = configuration["Bootstrap:AdminPassword"];
            if (accounts.List().Count == 0 && !string.IsNullOrWhiteSpace(email) && password is { Length: >= 12 })
                accounts.Save(null, new SaveUserRequest { Email = email, Password = password, Name = "Administrador", Role = "admin" });
            return null;
        }
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = path, ForeignKeys = true, Pooling = false }.ToString());
        connection.Open();
        long warehouseId;
        var robotIds = new List<string>();
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "CREATE TABLE IF NOT EXISTS demo_robots(robot_id TEXT PRIMARY KEY REFERENCES robots(id)); SELECT warehouse_id FROM demo_configuration WHERE id=1;";
            var existing = command.ExecuteScalar();
            if (existing is long value) warehouseId = value;
            else
            {
                command.CommandText = """
                    SELECT id FROM warehouses WHERE id=1 AND name='Almacén de demostración' AND rows=12 AND columns=12
                        AND NOT EXISTS(SELECT 1 FROM robots WHERE warehouse_id=1)
                        AND NOT EXISTS(SELECT 1 FROM warehouse_zones WHERE warehouse_id=1)
                        AND NOT EXISTS(SELECT 1 FROM transport_tasks WHERE warehouse_id=1);
                    """;
                if (command.ExecuteScalar() is long emptyId) warehouseId = emptyId;
                else
                {
                    command.CommandText = "INSERT INTO warehouses(name,rows,columns) VALUES($name,12,12) RETURNING id;";
                    command.Parameters.AddWithValue("$name", $"Demostración preparada {Guid.NewGuid().ToString("N")[..6]}");
                    warehouseId = (long)command.ExecuteScalar()!;
                    command.Parameters.Clear();
                }
                command.Parameters.AddWithValue("$warehouse", warehouseId);
                command.CommandText = """
                    INSERT INTO demo_configuration(id,warehouse_id) VALUES(1,$warehouse);
                    INSERT INTO warehouse_zones(warehouse_id,name,kind,start_row,start_column,rows,columns) VALUES
                    ($warehouse,'Estantería A','shelf',3,3,6,2),
                    ($warehouse,'Estantería B','shelf',3,7,6,2),
                    ($warehouse,'Recepción','dock',1,5,1,3),
                    ($warehouse,'Expedición','dock',11,5,2,3),
                    ($warehouse,'Carga oeste','charging',1,1,1,1),
                    ($warehouse,'Carga este','charging',1,12,1,1),
                    ($warehouse,'Carga sur','charging',12,12,1,1);
                    """;
                command.ExecuteNonQuery();
                foreach (var (name, row, column) in new[] { ("Atlas", 1, 1), ("Boreal", 1, 12), ("Cometa", 12, 12) })
                {
                    command.Parameters.Clear();
                    command.CommandText = """
                        INSERT INTO robots(id,name,registered_at,warehouse_id) VALUES($id,$name,$date,$warehouse);
                        INSERT INTO robot_positions(robot_id,warehouse_id,row_index,column_index) VALUES($id,$warehouse,$row,$column);
                        INSERT INTO demo_robots(robot_id) VALUES($id);
                        """;
                    command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N").ToUpperInvariant());
                    command.Parameters.AddWithValue("$name", name);
                    command.Parameters.AddWithValue("$date", DateTimeOffset.UtcNow.ToString("O"));
                    command.Parameters.AddWithValue("$warehouse", warehouseId);
                    command.Parameters.AddWithValue("$row", row);
                    command.Parameters.AddWithValue("$column", column);
                    command.ExecuteNonQuery();
                }
            }
            command.Parameters.Clear();
            command.CommandText = "SELECT robot_id FROM demo_robots ORDER BY robot_id;";
            using (var reader = command.ExecuteReader()) while (reader.Read()) robotIds.Add(reader.GetString(0));
            transaction.Commit();
        }
        var existingEmails = accounts.List().Select(user => user.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (email, name, role, password) in new[] {
            ("admin@switchyard.local", "Administración demo", "admin", "Demo.Admin-2026!"),
            ("gestor@switchyard.local", "Gestión demo", "manager", "Demo.Gestor-2026!"),
            ("empleado@switchyard.local", "Empleado demo", "employee", "Demo.Empleado-2026!") })
        {
            if (!existingEmails.Contains(email)) accounts.Save(null, new SaveUserRequest
            { Email = email, Name = name, Role = role, Password = password, WarehouseIds = [warehouseId] });
        }
        return new DemoWarehouse(warehouseId, robotIds);
    }
}
