using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Switchyard.Contracts;
using Switchyard.Robot;

namespace Switchyard.Tests;

public sealed class ShortestAssignmentTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _admin;

    public ShortestAssignmentTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        _admin = _factory.CreateClient();
    }

    [Fact]
    public async Task AssignsTheShortestWalkEvenWhenTheOtherRobotAsksFirst()
    {
        var warehouse = await CreateWarehouseAsync(6, 7);
        using var near = await AddRobotAsync(warehouse, "NEAR", new RobotPosition(2, 2));
        using var far = await AddRobotAsync(warehouse, "FAR", new RobotPosition(5, 6));
        await AddWallAsync(warehouse, 5);
        var task = await CreateTaskAsync(warehouse, new RobotPosition(2, 4));
        var nearRobot = new RobotApiClient(near);
        var farRobot = new RobotApiClient(far);

        Assert.Null(await nearRobot.ClaimTaskAsync("NEAR"));
        Assert.Equal("FAR", (await ReadTaskAsync(task.Id)).RobotId);
        Assert.Equal(task.Id, (await farRobot.ClaimTaskAsync("FAR"))!.Id);
        Assert.Null(await nearRobot.GetAssignedTaskAsync("NEAR"));
    }

    [Fact]
    public async Task ExcludesBusyAndStaleRobotsAndAssignsOnlyOnceWhenRobotsPollTogether()
    {
        var warehouse = await CreateWarehouseAsync(4, 7);
        using var left = await AddRobotAsync(warehouse, "LEFT", new RobotPosition(3, 1));
        using var upper = await AddRobotAsync(warehouse, "UPPER", new RobotPosition(2, 3));
        using var stale = await AddRobotAsync(warehouse, "STALE", new RobotPosition(2, 4));
        using var busy = await AddRobotAsync(warehouse, "BUSY", new RobotPosition(3, 5));
        using (var connection = new SqliteConnection($"Data Source={Path.Combine(_directory, "switchyard.db")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE robot_signals SET last_seen='2000-01-01T00:00:00.000Z' WHERE robot_id='STALE';";
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        var reserved = await CreateTaskAsync(warehouse, new RobotPosition(4, 5));
        using var assignment = await _admin.PutAsJsonAsync($"/api/tasks/{reserved.Id}/assignment", new { robotId = "BUSY" });
        assignment.EnsureSuccessStatusCode();
        var task = await CreateTaskAsync(warehouse, new RobotPosition(3, 4));

        var leftRobot = new RobotApiClient(left);
        var upperRobot = new RobotApiClient(upper);
        var claims = await Task.WhenAll(leftRobot.ClaimTaskAsync("LEFT"), upperRobot.ClaimTaskAsync("UPPER"));
        var winner = Assert.Single(claims.OfType<TransportTaskResponse>());
        Assert.Equal(task.Id, winner.Id);
        Assert.Equal("UPPER", winner.RobotId);
        Assert.Equal(winner, await ReadTaskAsync(task.Id));
        Assert.Equal("BUSY", (await ReadTaskAsync(reserved.Id)).RobotId);
    }

    [Fact]
    public async Task LeavesBlockedWorkPendingAndTriesTheNextTask()
    {
        var warehouse = await CreateWarehouseAsync(3, 5);
        using var left = await AddRobotAsync(warehouse, "LEFT", new RobotPosition(2, 1));
        await AddWallAsync(warehouse, 3);
        var blocked = await CreateTaskAsync(warehouse, new RobotPosition(2, 4));
        var reachable = await CreateTaskAsync(warehouse, new RobotPosition(2, 2));

        var robot = new RobotApiClient(left);
        Assert.Equal(reachable.Id, (await robot.ClaimTaskAsync("LEFT"))!.Id);
        Assert.Equal(blocked, await ReadTaskAsync(blocked.Id));
        Assert.Equal(reachable.Id, (await robot.ClaimTaskAsync("LEFT"))!.Id);
    }

    [Fact]
    public async Task ManualRobotIsExcludedEvenWhenItIsNearestAndKeepsItsExplicitAssignment()
    {
        var warehouse = await CreateWarehouseAsync(4, 7);
        using var manual = await AddRobotAsync(warehouse, "MANUAL", new RobotPosition(2, 2));
        using var automatic = await AddRobotAsync(warehouse, "AUTOMATIC", new RobotPosition(2, 6));
        (await _admin.PutAsJsonAsync("/api/robots/MANUAL/control-mode", new { controlMode = "manual" })).EnsureSuccessStatusCode();
        var task = await CreateTaskAsync(warehouse, new RobotPosition(2, 3));
        var manualClient = new RobotApiClient(manual);
        Assert.Null(await manualClient.ClaimTaskAsync("MANUAL"));
        Assert.Equal(TransportTaskResponse.Pending, (await ReadTaskAsync(task.Id)).Status);
        Assert.Equal(task.Id, (await new RobotApiClient(automatic).ClaimTaskAsync("AUTOMATIC"))!.Id);
        Assert.Equal("AUTOMATIC", (await ReadTaskAsync(task.Id)).RobotId);

        var assigned = await CreateTaskAsync(warehouse, new RobotPosition(3, 2));
        (await _admin.PutAsJsonAsync($"/api/tasks/{assigned.Id}/assignment", new { robotId = "MANUAL" })).EnsureSuccessStatusCode();
        Assert.Equal(assigned.Id, (await manualClient.ClaimTaskAsync("MANUAL"))!.Id);
        (await _admin.PutAsJsonAsync("/api/robots/MANUAL/control-mode", new { controlMode = "automatic" })).EnsureSuccessStatusCode();
        Assert.Equal(assigned.Id, (await manualClient.ClaimTaskAsync("MANUAL"))!.Id);
    }

    [Fact]
    public async Task ManualModeDoesNotClaimTextTasksAndSwitchingBackResumesAutomaticWork()
    {
        var warehouse = await CreateWarehouseAsync(4, 7);
        using var client = await AddRobotAsync(warehouse, "ROBOT", new RobotPosition(1, 1));
        var robot = new RobotApiClient(client);
        (await _admin.PutAsJsonAsync("/api/robots/ROBOT/control-mode", new { controlMode = "manual" })).EnsureSuccessStatusCode();
        (await _admin.PostAsJsonAsync("/api/tasks", new { warehouseId = warehouse, pickup = "Origen", destination = "Destino" })).EnsureSuccessStatusCode();
        Assert.Null(await robot.ClaimTaskAsync("ROBOT"));
        (await _admin.PutAsJsonAsync("/api/robots/ROBOT/control-mode", new { controlMode = "automatic" })).EnsureSuccessStatusCode();
        Assert.NotNull(await robot.ClaimTaskAsync("ROBOT"));
        // Switching to manual does not abandon work that has already been accepted.
        (await _admin.PutAsJsonAsync("/api/robots/ROBOT/control-mode", new { controlMode = "manual" })).EnsureSuccessStatusCode();
        Assert.NotNull(await robot.ClaimTaskAsync("ROBOT"));
    }

    private async Task<HttpClient> AddRobotAsync(long warehouseId, string id, RobotPosition position)
    {
        using var registered = await _admin.PostAsJsonAsync("/api/robots", new { id, warehouseId });
        registered.EnsureSuccessStatusCode();
        using var placed = await _admin.PutAsJsonAsync($"/api/robots/{id}/position", position);
        placed.EnsureSuccessStatusCode();
        using var credentials = await _admin.PostAsync($"/api/robots/{id}/credential", null);
        credentials.EnsureSuccessStatusCode();
        var json = await credentials.Content.ReadFromJsonAsync<JsonElement>();
        var client = _factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("token").GetString());
        Assert.Null(await new RobotApiClient(client).GetAssignedTaskAsync(id));
        return client;
    }

    private async Task<long> CreateWarehouseAsync(int rows, int columns)
    {
        using var response = await _admin.PostAsJsonAsync("/api/warehouses", new { name = "Prueba de asignación", rows, columns });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!.Id;
    }

    private async Task AddWallAsync(long warehouseId, int rows)
    {
        using var response = await _admin.PostAsJsonAsync($"/api/warehouses/{warehouseId}/zones", new
        {
            name = "Estantería",
            kind = "shelf",
            startRow = 1,
            startColumn = 3,
            rows,
            columns = 1
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task<TransportTaskResponse> CreateTaskAsync(long warehouseId, RobotPosition pickupCell)
    {
        using var response = await _admin.PostAsJsonAsync("/api/tasks", new
        {
            warehouseId,
            pickup = "Recogida",
            destination = "Entrega",
            pickupCell,
            destinationCell = pickupCell
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransportTaskResponse>())!;
    }

    private async Task<TransportTaskResponse> ReadTaskAsync(long id) =>
        (await _admin.GetFromJsonAsync<TransportTaskResponse>($"/api/tasks/{id}"))!;

    public void Dispose()
    {
        _admin.Dispose();
        _factory.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
