using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class WarehouseTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public WarehouseTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Warehouses_SeparateRobotsTasksAndClaims()
    {
        var warehouse = await CreateWarehouseAsync();
        await _client.PostAsJsonAsync("/api/robots", new { id = "R01" });
        await _client.PostAsJsonAsync("/api/robots", new { id = "R02", warehouseId = warehouse.Id });
        await _client.PostAsJsonAsync("/api/tasks", new { pickup = "A", destination = "B" });
        using var created = await _client.PostAsJsonAsync("/api/tasks", new { pickup = "C", destination = "D", warehouseId = warehouse.Id });
        var task = await created.Content.ReadFromJsonAsync<TransportTaskResponse>();
        var robots = await _client.GetFromJsonAsync<RobotResponse[]>($"/api/robots?warehouseId={warehouse.Id}");
        Assert.Equal("R02", Assert.Single(robots!).Id);
        Assert.Single((await _client.GetFromJsonAsync<TransportTaskResponse[]>($"/api/tasks?warehouseId={warehouse.Id}"))!);
        using var claim = await _client.PostAsync("/api/robots/R02/tasks/claim", null);
        Assert.Equal(task!.Id, (await claim.Content.ReadFromJsonAsync<TransportTaskResponse>())!.Id);
        Assert.Equal(1, (await _client.GetFromJsonAsync<WarehouseResponse>($"/api/warehouses/{warehouse.Id}"))!.RobotCount);
    }

    [Theory]
    [InlineData(0, 4, "A")]
    [InlineData(4, 51, "A")]
    [InlineData(4, 4, "  ")]
    public async Task CreateWarehouse_RejectsInvalidLayout(int rows, int columns, string name)
    {
        using var response = await _client.PostAsJsonAsync("/api/warehouses", new { name, rows, columns });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateWarehouse_RejectsDuplicateTrimmedName()
    {
        await CreateWarehouseAsync();
        using var response = await _client.PostAsJsonAsync("/api/warehouses", new { name = " Norte ", rows = 4, columns = 4 });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateZone_RejectsOverlapIncludingConcurrentRequestsButAllowsAdjacentZones()
    {
        var warehouse = await CreateWarehouseAsync();
        var path = $"/api/warehouses/{warehouse.Id}/zones";
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            _client.PostAsJsonAsync(path, new { name = $"Zona {i}", kind = "shelf", startRow = 1, startColumn = 1, rows = 2, columns = 2 })));
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        foreach (var response in responses) response.Dispose();
        using var adjacent = await _client.PostAsJsonAsync(path, new { name = "Bahía", kind = "dock", startRow = 1, startColumn = 3, rows = 2, columns = 2 });
        Assert.Equal(HttpStatusCode.Created, adjacent.StatusCode);
    }

    [Theory]
    [InlineData(4, 4, 2, 1, "shelf")]
    [InlineData(1, 1, 1, 1, "unknown")]
    [InlineData(0, 1, 1, 1, "dock")]
    public async Task CreateZone_RejectsInvalidBoundsOrKind(int startRow, int startColumn, int rows, int columns, string kind)
    {
        var warehouse = await CreateWarehouseAsync();
        using var response = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse.Id}/zones", new { name = "Zona", kind, startRow, startColumn, rows, columns });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MissingWarehouse_RejectsDependentRecords()
    {
        using var robot = await _client.PostAsJsonAsync("/api/robots", new { id = "R01", warehouseId = 999 });
        using var task = await _client.PostAsJsonAsync("/api/tasks", new { pickup = "A", destination = "B", warehouseId = 999 });
        using var zones = await _client.GetAsync("/api/warehouses/999/zones");
        Assert.Equal(HttpStatusCode.NotFound, robot.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, task.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, zones.StatusCode);
    }

    [Fact]
    public async Task Layout_PersistsAfterRestart()
    {
        var warehouse = await CreateWarehouseAsync();
        using var response = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse.Id}/zones", new { name = "Carga", kind = "charging", startRow = 2, startColumn = 2, rows = 1, columns = 1 });
        response.EnsureSuccessStatusCode();
        _client.Dispose();
        _factory.Dispose();
        using var restarted = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        using var client = restarted.CreateClient();
        Assert.Equal(warehouse, await client.GetFromJsonAsync<WarehouseResponse>($"/api/warehouses/{warehouse.Id}"));
        Assert.Equal("Carga", Assert.Single((await client.GetFromJsonAsync<ZoneResponse[]>($"/api/warehouses/{warehouse.Id}/zones"))!).Name);
    }

    [Fact]
    public async Task LegacyDatabase_MigratesTwiceWithoutLosingAssignmentsOrCompletion()
    {
        var path = Path.Combine(_directory, "legacy.db");
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE robots (id TEXT PRIMARY KEY NOT NULL, registered_at TEXT NOT NULL);
                CREATE TABLE transport_tasks (id INTEGER PRIMARY KEY, pickup TEXT NOT NULL, destination TEXT NOT NULL,
                    robot_id TEXT REFERENCES robots(id), completed INTEGER NOT NULL DEFAULT 0);
                INSERT INTO robots VALUES ('OLD', '2026-11-27T12:00:00+00:00');
                INSERT INTO transport_tasks VALUES (1, 'A', 'B', 'OLD', 1), (2, 'C', 'D', 'OLD', 0);
                """;
            command.ExecuteNonQuery();
        }
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var factory = new TestApiFactory(path);
            using var client = factory.CreateClient();
            var robot = Assert.Single((await client.GetFromJsonAsync<RobotResponse[]>("/api/robots"))!);
            Assert.Equal(1, robot.WarehouseId);
            Assert.Null(robot.Position);
            var tasks = await client.GetFromJsonAsync<TransportTaskResponse[]>("/api/tasks");
            Assert.Equal(new[] { "completed", "assigned" }, tasks!.Select(task => task.Status));
            Assert.All(tasks!, task => { Assert.Equal("OLD", task.RobotId); Assert.Equal(1, task.WarehouseId); });
        }
    }

    [Fact]
    public async Task Position_ValidatesWarehouseBoundsAndRejectsShelfCells()
    {
        var warehouse = await CreateWarehouseAsync();
        await RegisterRobotAsync("R01", warehouse.Id);
        using var shelf = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse.Id}/zones",
            new { name = "Estantería", kind = "shelf", startRow = 2, startColumn = 2, rows = 2, columns = 2 });
        shelf.EnsureSuccessStatusCode();
        using var dock = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse.Id}/zones",
            new { name = "Bahía", kind = "dock", startRow = 4, startColumn = 4, rows = 1, columns = 1 });
        dock.EnsureSuccessStatusCode();

        using var outside = await SetPositionAsync("R01", 5, 1);
        using var unknown = await SetPositionAsync("MISSING", 1, 1);
        using var blocked = await SetPositionAsync("R01", 3, 3);
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Null((await _client.GetFromJsonAsync<RobotResponse>("/api/robots/R01"))!.Position);

        using var saved = await SetPositionAsync("R01", 4, 4);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(new RobotPosition(4, 4), await saved.Content.ReadFromJsonAsync<RobotPosition>());
    }

    [Fact]
    public async Task Position_ConcurrentPlacementsAllowOnlyOneRobotPerCellInEachWarehouse()
    {
        await RegisterRobotAsync("R01", 1);
        await RegisterRobotAsync("R02", 1);
        var otherWarehouse = await CreateWarehouseAsync();
        await RegisterRobotAsync("R03", otherWarehouse.Id);

        var requests = await Task.WhenAll(
            Task.Run(() => SetPositionAsync("R01", 2, 3)),
            Task.Run(() => SetPositionAsync("R02", 2, 3)));
        try
        {
            Assert.Single(requests, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var response in requests) response.Dispose();
        }

        using var other = await SetPositionAsync("R03", 2, 3);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        var robots = await _client.GetFromJsonAsync<RobotResponse[]>("/api/robots?warehouseId=1");
        Assert.Equal(new RobotPosition(2, 3), Assert.Single(robots!, robot => robot.Position is not null).Position);
        var otherRobots = await _client.GetFromJsonAsync<RobotResponse[]>($"/api/robots?warehouseId={otherWarehouse.Id}");
        Assert.Equal(new RobotPosition(2, 3), Assert.Single(otherRobots!).Position);
    }

    [Fact]
    public async Task PositionAndShelf_CompeteSafelyForTheSameCell()
    {
        await RegisterRobotAsync("R01", 1);
        const string zonesPath = "/api/warehouses/1/zones";
        var place = Task.Run(() => SetPositionAsync("R01", 4, 5));
        var addShelf = Task.Run(() => _client.PostAsJsonAsync(zonesPath,
            new { name = "Estantería", kind = "shelf", startRow = 4, startColumn = 5, rows = 1, columns = 1 }));
        await Task.WhenAll(place, addShelf);
        using var position = await place;
        using var shelf = await addShelf;

        Assert.Single(new[] { position, shelf }, response => response.IsSuccessStatusCode);
        Assert.Single(new[] { position, shelf }, response => response.StatusCode == HttpStatusCode.Conflict);
        var saved = await _client.GetFromJsonAsync<RobotResponse>("/api/robots/R01");
        var zones = await _client.GetFromJsonAsync<ZoneResponse[]>(zonesPath);
        Assert.Equal(position.IsSuccessStatusCode, saved!.Position is not null);
        Assert.Equal(shelf.IsSuccessStatusCode ? 1 : 0, zones!.Length);
    }

    [Fact]
    public async Task Position_RepositioningFreesTheOldCellAndPersistsAfterRestart()
    {
        await RegisterRobotAsync("R01", 1);
        await RegisterRobotAsync("R02", 1);
        using var first = await SetPositionAsync("R01", 1, 1);
        using var moved = await SetPositionAsync("R01", 2, 1);
        using var repeated = await SetPositionAsync("R01", 2, 1);
        using var other = await SetPositionAsync("R02", 1, 1);
        Assert.All(new[] { first, moved, repeated, other }, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

        _client.Dispose();
        _factory.Dispose();
        using var restarted = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        using var client = restarted.CreateClient();
        var robot = await client.GetFromJsonAsync<RobotResponse>("/api/robots/R01");
        Assert.Equal(new RobotPosition(2, 1), robot!.Position);
    }

    private async Task RegisterRobotAsync(string id, long warehouseId)
    {
        using var response = await _client.PostAsJsonAsync("/api/robots", new { id, warehouseId });
        response.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> SetPositionAsync(string id, int row, int column) =>
        _client.PutAsJsonAsync($"/api/robots/{id}/position", new RobotPosition(row, column));

    private async Task<WarehouseResponse> CreateWarehouseAsync()
    {
        using var response = await _client.PostAsJsonAsync("/api/warehouses", new { name = "Norte", rows = 4, columns = 4 });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }
}
