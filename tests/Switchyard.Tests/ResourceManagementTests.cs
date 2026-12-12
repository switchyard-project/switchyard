using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class ResourceManagementTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "switchyard-resources", Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(_directory, "test.db");
    private readonly TestApiFactory _factory;
    private readonly HttpClient _admin;

    public ResourceManagementTests()
    {
        _factory = new TestApiFactory(DatabasePath);
        _admin = _factory.CreateClient();
    }

    private async Task<HttpClient> User(string role, bool assigned = true)
    {
        var email = role + "@resource.test";
        (await _admin.PostAsJsonAsync("/api/users", new
        { email, name = role, role, password = "Resource.Tests-2026!", warehouseIds = assigned ? new[] { 1 } : [] })).EnsureSuccessStatusCode();
        var user = _factory.CreateAnonymousClient();
        await TestApiFactory.SignInAsync(user, email, "Resource.Tests-2026!");
        return user;
    }

    private async Task Register(string id = "R", bool manual = false, long warehouseId = 1)
    {
        (await _admin.PostAsJsonAsync("/api/robots", new { id, warehouseId })).EnsureSuccessStatusCode();
        if (manual) (await _admin.PutAsJsonAsync($"/api/robots/{id}/control-mode", new { controlMode = "manual" })).EnsureSuccessStatusCode();
    }

    private static object Size(string name, int rows = 8, int columns = 8) => new { name, rows, columns };
    private static object Order(string? robotId) => new { pickup = "A", destination = "B", manualRobotId = robotId };
    private async Task<string> Token() => (await (await _admin.PostAsync("/api/robots/R/credential", null))
        .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

    [Theory]
    [InlineData("employee", true)]
    [InlineData("manager", true)]
    [InlineData("manager", false)]
    public async Task ManagementChecksRoleAndWarehouse(string role, bool assigned)
    {
        using var user = await User(role, assigned);
        await Register(manual: true);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync("/api/warehouses/1", Size("Norte"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync("/api/warehouses/1")).StatusCode);
        Assert.Equal(assigned ? HttpStatusCode.OK : HttpStatusCode.Forbidden, (await user.GetAsync("/api/warehouses/1/history")).StatusCode);
        var manager = assigned && role == "manager";
        Assert.Equal(manager ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden,
            (await user.PutAsJsonAsync("/api/robots/R", new { name = "Nuevo" })).StatusCode);
        Assert.Equal(manager ? HttpStatusCode.Created : HttpStatusCode.Forbidden,
            (await user.PostAsJsonAsync("/api/tasks", Order("R"))).StatusCode);
        await Register("EMPTY");
        Assert.Equal(manager ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden, (await user.DeleteAsync("/api/robots/EMPTY")).StatusCode);
        Assert.Equal(manager ? 1 : 0, (await _admin.GetFromJsonAsync<TransportTaskResponse[]>("/api/tasks"))!.Length);
    }

    [Fact]
    public async Task WarehouseUpdatesValidateAndDeletionRemovesOnlyDisposableRelations()
    {
        await _admin.PostAsJsonAsync("/api/warehouses", Size("Otro"));
        using var employee = await User("employee");
        (await _admin.PostAsJsonAsync("/api/warehouses/1/zones", new
        { name = "Recepción", kind = "dock", startRow = 5, startColumn = 7, rows = 2, columns = 2 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size(" "))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size("Norte", 0, 51))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size(" Otro "))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size("Norte", 6, 7))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size(" Norte ", 6, 8))).StatusCode);
        var warehouse = await employee.GetFromJsonAsync<WarehouseResponse>("/api/warehouses/1");
        Assert.Equal(new WarehouseResponse(1, "Norte", 6, 8, 0), warehouse);
        Assert.Single((await employee.GetFromJsonAsync<ZoneResponse[]>("/api/warehouses/1/zones"))!);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
        Assert.Empty((await employee.GetFromJsonAsync<WarehouseResponse[]>("/api/warehouses"))!);
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM warehouse_zones WHERE warehouse_id=1"));
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM pragma_foreign_key_check"));
    }

    [Fact]
    public async Task ResizeAndDeletionProtectPositionsTasksAndEvents()
    {
        await Register();
        (await _admin.PutAsJsonAsync("/api/robots/R/position", new { row = 10, column = 2 })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size("Norte"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
        (await _admin.DeleteAsync("/api/robots/R")).EnsureSuccessStatusCode();
        var task = await _admin.PostAsJsonAsync("/api/tasks", new
        {
            pickup = "A",
            destination = "B",
            pickupCell = new RobotPosition(1, 1),
            destinationCell = new RobotPosition(12, 12)
        });
        task.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync("/api/warehouses/1", Size("Norte"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
        (await _admin.DeleteAsync("/api/tasks/1")).EnsureSuccessStatusCode();
        Scalar("INSERT INTO warehouse_events(warehouse_id,kind,message) VALUES(1,'system','Ensayo')");
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
    }

    [Fact]
    public async Task RenameAndRevokePreserveLiveClientAndItsAssignment()
    {
        await Register(manual: true);
        (await _admin.PutAsJsonAsync("/api/robots/R/position", new RobotPosition(2, 1))).EnsureSuccessStatusCode();
        (await _admin.PostAsJsonAsync("/api/tasks", Order("R"))).EnsureSuccessStatusCode();
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token());
        (await machine.GetAsync("/api/robots/R/tasks/assigned")).EnsureSuccessStatusCode();
        var before = await machine.GetFromJsonAsync<RobotResponse>("/api/robots/R");
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PutAsJsonAsync("/api/robots/R", new { name = "  " })).StatusCode);
        (await _admin.PutAsJsonAsync("/api/robots/R", new { name = " Atlas ", id = "OTHER", warehouseId = 2 })).EnsureSuccessStatusCode();
        var after = await machine.GetFromJsonAsync<RobotResponse>("/api/robots/R");
        Assert.Equal(before! with { Name = "Atlas" }, after);
        Assert.True(after!.IsConnected);
        Assert.Contains("conectado", await (await _admin.DeleteAsync("/api/robots/R")).Content.ReadAsStringAsync());
        (await _admin.DeleteAsync("/api/robots/R/credential")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync("/api/robots/R")).StatusCode);
        Assert.Contains("asignada", await (await _admin.DeleteAsync("/api/robots/R")).Content.ReadAsStringAsync());
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token());
        var renewed = await machine.GetFromJsonAsync<RobotResponse>("/api/robots/R");
        Assert.Equal(after.Position, renewed!.Position);
        Assert.Equal(after.AssignedTaskId, renewed.AssignedTaskId);
    }

    [Fact]
    public async Task DirectCreationCommitsAssignmentAndEventTogetherAndRejectsRacingOrders()
    {
        await Register(manual: true);
        await Register("AUTO");
        await _admin.PostAsJsonAsync("/api/warehouses", Size("Otro"));
        await Register("FOREIGN", manual: true, warehouseId: 2);
        foreach (var id in new[] { "AUTO", "FOREIGN", "MISSING" })
            Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync("/api/tasks", Order(id))).StatusCode);

        using var machine = _factory.CreateAnonymousClient();
        var credential = await (await _admin.PostAsync("/api/robots/AUTO/credential", null)).Content.ReadFromJsonAsync<JsonElement>();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credential.GetProperty("token").GetString());
        var attempts = Enumerable.Range(0, 8).Select(_ => _admin.PostAsJsonAsync("/api/tasks", Order("R"))).ToArray();
        var claims = Enumerable.Range(0, 4).Select(_ => machine.PostAsync("/api/robots/AUTO/tasks/claim", null)).ToArray();
        Assert.All(await Task.WhenAll(claims), response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode));
        var responses = await Task.WhenAll(attempts);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        var task = Assert.Single((await _admin.GetFromJsonAsync<TransportTaskResponse[]>("/api/tasks"))!);
        Assert.Equal("assigned", task.Status);
        Assert.Equal("R", task.RobotId);
        Assert.Single(new EventRepository(DatabasePath).Get(1, 0), e => e.Kind == "assigned" && e.TaskId == task.Id);
    }

    [Fact]
    public async Task DeleteAndAssignmentHaveOnlyOneWinner()
    {
        await Register(manual: true);
        (await _admin.PutAsJsonAsync("/api/robots/R/position", new RobotPosition(1, 1))).EnsureSuccessStatusCode();
        var credential = await Token();
        var results = await Task.WhenAll(_admin.DeleteAsync("/api/robots/R"), _admin.PostAsJsonAsync("/api/tasks", Order("R")));
        Assert.Single(results, response => response.IsSuccessStatusCode);
        Assert.Single(results, response => response.StatusCode == HttpStatusCode.Conflict);
        if (results[0].IsSuccessStatusCode)
        {
            foreach (var table in new[] { "robots", "robot_positions", "robot_credentials", "transport_tasks" })
                Assert.Equal(0L, Scalar($"SELECT COUNT(*) FROM {table}"));
            Assert.Null(new Switchyard.Api.Security.AccountRepository(DatabasePath).FindRobot(credential));
        }
        else Assert.Equal("R", Assert.Single((await _admin.GetFromJsonAsync<TransportTaskResponse[]>("/api/tasks"))!).RobotId);
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM pragma_foreign_key_check"));
    }

    [Fact]
    public async Task DeleteCleansTechnicalRowsAndRetiresIdentitiesWithoutLosingHistory()
    {
        await Register();
        (await _admin.PutAsJsonAsync("/api/robots/R/position", new RobotPosition(1, 1))).EnsureSuccessStatusCode();
        var token = await Token();
        Scalar("INSERT INTO robot_signals(robot_id,status) VALUES('R','offline')");
        (await _admin.DeleteAsync("/api/robots/R")).EnsureSuccessStatusCode();
        foreach (var table in new[] { "robot_signals", "robot_credentials", "robot_positions" })
            Assert.Equal(0L, Scalar($"SELECT COUNT(*) FROM {table}"));
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync("/api/robots/R")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsJsonAsync("/api/robots", new { id = "R" })).StatusCode);
        (await _admin.DeleteAsync("/api/warehouses/1")).EnsureSuccessStatusCode();
        var replacement = await (await _admin.PostAsJsonAsync("/api/warehouses", Size("Nave nueva"))).Content.ReadFromJsonAsync<WarehouseResponse>();
        Assert.True(replacement!.Id > 1);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
        await Register("EVENTS", warehouseId: replacement.Id);
        var events = new EventRepository(DatabasePath);
        events.Signal("EVENTS", "online");
        events.Signal("EVENTS", "offline");
        Assert.Contains("historial de eventos", await (await _admin.DeleteAsync("/api/robots/EVENTS")).Content.ReadAsStringAsync());
        Assert.Equal(2, events.Get(replacement.Id, 0).Count);
    }

    [Fact]
    public async Task LegacyForeignKeyRollsBackWarehouseCleanup()
    {
        using var manager = await User("manager");
        (await _admin.PostAsJsonAsync("/api/warehouses/1/zones", new
        { name = "Carga", kind = "charging", startRow = 1, startColumn = 1, rows = 1, columns = 1 })).EnsureSuccessStatusCode();
        Scalar("""
            CREATE TABLE demo_configuration(id INTEGER PRIMARY KEY, warehouse_id INTEGER REFERENCES warehouses(id));
            INSERT INTO demo_configuration VALUES(1,1);
            """);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync("/api/warehouses/1")).StatusCode);
        Assert.Single((await manager.GetFromJsonAsync<ZoneResponse[]>("/api/warehouses/1/zones"))!);
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM retired_warehouse_ids"));
    }

    [Fact]
    public async Task ConcurrentShrinkAndCreationCannotCommitAnOutOfBoundsTask()
    {
        var order = new { pickup = "A", destination = "B", pickupCell = new RobotPosition(1, 1), destinationCell = new RobotPosition(12, 12) };
        var results = await Task.WhenAll(_admin.PutAsJsonAsync("/api/warehouses/1", Size("Pequeño")), _admin.PostAsJsonAsync("/api/tasks", order));
        Assert.Single(results, response => response.IsSuccessStatusCode);
        Assert.Contains(results.Single(response => !response.IsSuccessStatusCode).StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.BadRequest });
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM transport_tasks t JOIN warehouses w ON w.id=t.warehouse_id WHERE t.destination_row>w.rows"));
    }

    [Fact]
    public async Task HistoryOrdersByCompletionAndLeavesLegacyDatesUnknown()
    {
        await Register(manual: true);
        Scalar("""
            INSERT INTO transport_tasks(id,pickup,destination,robot_id,completed,warehouse_id)
                VALUES(1,'A','B','R',1,1),(2,'C','D','R',1,1),(3,'E','F','R',1,1),(4,'G','H','R',1,1);
            INSERT INTO warehouse_events(warehouse_id,robot_id,task_id,kind,message,created_at) VALUES
                (1,'R',3,'completed','Fecha heredada inválida','now'),
                (1,'R',2,'completed','Entrega','2026-01-02T09:00:00.000Z'),
                (1,'R',1,'completed','Entrega','2026-01-02T11:00:00.000Z');
            """);
        var history = (await _admin.GetFromJsonAsync<CompletedTaskResponse[]>("/api/warehouses/1/history"))!;
        Assert.Equal([1L, 2L, 4L, 3L], history.Select(task => task.Id));
        Assert.Equal("2026-01-02T11:00:00.000Z", history[0].CompletedAt);
        Assert.Null(history[2].CompletedAt);
        Assert.Null(history[3].CompletedAt);
        Assert.Contains("completadas", await (await _admin.DeleteAsync("/api/robots/R")).Content.ReadAsStringAsync());
        Assert.Equal(4, (await _admin.GetFromJsonAsync<CompletedTaskResponse[]>("/api/warehouses/1/history"))!.Length);
    }

    private object? Scalar(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False;Foreign Keys=True");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public void Dispose()
    {
        _admin.Dispose();
        _factory.Dispose();
        Directory.Delete(_directory, true);
    }
}
