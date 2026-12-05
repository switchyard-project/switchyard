using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;

namespace Switchyard.Api.Security;

public sealed class AccountRepository(string databasePath)
{
    private readonly PasswordHasher<string> _hasher = new();
    private readonly string _dummyHash = new PasswordHasher<string>().HashPassword("", Guid.NewGuid().ToString());

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = databasePath, ForeignKeys = true, Pooling = false, DefaultTimeout = 5 }.ToString());
        connection.Open();
        return connection;
    }

    public UserAccount? Get(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,email,name,role,version,active FROM users WHERE id=$id;";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public UserAccount? Verify(string email, string password)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,email,name,role,version,active,password_hash FROM users WHERE email=$email;";
        command.Parameters.AddWithValue("$email", email.Trim());
        using var reader = command.ExecuteReader();
        var exists = reader.Read();
        var result = _hasher.VerifyHashedPassword("", exists ? reader.GetString(6) : _dummyHash, password);
        return exists && reader.GetBoolean(5) && result != PasswordVerificationResult.Failed ? Read(reader) : null;
    }

    public IReadOnlyList<long> Warehouses(long userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT warehouse_id FROM user_warehouses WHERE user_id=$id ORDER BY warehouse_id;";
        command.Parameters.AddWithValue("$id", userId);
        using var reader = command.ExecuteReader();
        var ids = new List<long>();
        while (reader.Read()) ids.Add(reader.GetInt64(0));
        return ids;
    }

    public UserView View(UserAccount user) => new(user.Id, user.Email, user.Name, user.Role, user.Active, Warehouses(user.Id));

    public IReadOnlyList<UserView> List()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,email,name,role,version,active FROM users ORDER BY id;";
        using var reader = command.ExecuteReader();
        var users = new List<UserView>();
        while (reader.Read()) users.Add(View(Read(reader)));
        return users;
    }

    public long? Save(long? id, SaveUserRequest request)
    {
        if (id is null && request.Password is null) return null;
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = id is null
            ? "INSERT INTO users(email,name,role,password_hash,active) VALUES($email,$name,$role,$hash,$active) RETURNING id;"
            : "UPDATE users SET email=$email,name=$name,role=$role,password_hash=COALESCE($hash,password_hash),active=$active,version=version+CASE WHEN $hash IS NOT NULL OR active<>$active THEN 1 ELSE 0 END WHERE id=$id RETURNING id;";
        command.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
        command.Parameters.AddWithValue("$email", request.Email.Trim());
        command.Parameters.AddWithValue("$name", request.Name.Trim());
        command.Parameters.AddWithValue("$role", request.Role);
        command.Parameters.AddWithValue("$hash", request.Password is null ? DBNull.Value : _hasher.HashPassword("", request.Password));
        command.Parameters.AddWithValue("$active", request.Active);
        try
        {
            if (command.ExecuteScalar() is not long savedId) return null;
            command.Parameters.Clear();
            command.CommandText = "DELETE FROM user_warehouses WHERE user_id=$id;";
            command.Parameters.AddWithValue("$id", savedId);
            command.ExecuteNonQuery();
            command.CommandText = "INSERT INTO user_warehouses(user_id,warehouse_id) VALUES($id,$warehouse);";
            var parameter = command.Parameters.Add("$warehouse", SqliteType.Integer);
            foreach (var warehouse in request.WarehouseIds.Distinct())
            {
                parameter.Value = warehouse;
                command.ExecuteNonQuery();
            }
            transaction.Commit();
            return savedId;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19) { return null; }
    }

    public void RevokeSessions(long userId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE users SET version=version+1 WHERE id=$id;";
        command.Parameters.AddWithValue("$id", userId);
        command.ExecuteNonQuery();
    }

    public string IssueRobotToken(string robotId, string clientKind = "external")
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction(deferred: false);
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO robot_credentials(robot_id,token_hash) VALUES($id,$hash) ON CONFLICT(robot_id) DO UPDATE SET token_hash=excluded.token_hash;
            UPDATE robots SET client_kind=$kind, connection_enabled=1 WHERE id=$id;
            UPDATE robot_signals SET status='offline' WHERE robot_id=$id;
            """;
        command.Parameters.AddWithValue("$kind", clientKind);
        command.Parameters.AddWithValue("$id", robotId);
        command.Parameters.AddWithValue("$hash", Hash(token));
        command.ExecuteNonQuery();
        transaction.Commit();
        return token;
    }

    public void SuspendRobot(string robotId)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO warehouse_events(warehouse_id,robot_id,kind,message)
                SELECT warehouse_id,id,'disconnected','Conexión suspendida por un gestor.' FROM robots WHERE id=$id AND connection_enabled=1;
            UPDATE robots SET connection_enabled=0 WHERE id=$id;
            DELETE FROM robot_credentials WHERE robot_id=$id;
            UPDATE robot_signals SET status='offline' WHERE robot_id=$id;
            """;
        command.Parameters.AddWithValue("$id", robotId);
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public string? FindRobot(string token)
    {
        if (token.Length != 64) return null;
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT c.robot_id FROM robot_credentials c JOIN robots r ON r.id=c.robot_id WHERE c.token_hash=$hash AND r.connection_enabled=1;";
        command.Parameters.AddWithValue("$hash", Hash(token));
        return command.ExecuteScalar() as string;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static UserAccount Read(SqliteDataReader reader) => new(reader.GetInt64(0), reader.GetString(1),
        reader.GetString(2), reader.GetString(3), reader.GetInt32(4), reader.GetBoolean(5));
}
