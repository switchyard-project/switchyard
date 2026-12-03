using System.Net;
using System.Net.Http.Json;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class ParallelRouteTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public ParallelRouteTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "activity.db"));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task ParallelAndSequentialReadTheSameRoutesWithoutMovingAnyRobot()
    {
        var warehouse = await CreateWarehouseAsync();
        var left = new RobotPosition(3, 1);
        var top = new RobotPosition(1, 5);
        var pickup = new RobotPosition(3, 6);
        await AddRobotAsync(warehouse, "R01", left);
        await AddRobotAsync(warehouse, "R02", top);
        using var shelf = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse}/zones", new
        {
            name = "Estantería",
            kind = "shelf",
            startRow = 2,
            startColumn = 3,
            rows = 3,
            columns = 1
        });
        shelf.EnsureSuccessStatusCode();
        await AssignTaskAsync(warehouse, "R01", pickup, new RobotPosition(5, 6));
        var target = new RobotPosition(2, 7);
        var secondTask = await AssignTaskAsync(warehouse, "R02", new RobotPosition(1, 6), target);

        var parallel = await ReadActivityAsync(warehouse);
        var sequential = await ReadActivityAsync(warehouse, false);
        Assert.True(parallel.Parallel);
        Assert.False(sequential.Parallel);
        Assert.Equal(2, parallel.Routes.Count);
        for (var index = 0; index < parallel.Routes.Count; index++)
        {
            Assert.Equal(sequential.Routes[index].RobotId, parallel.Routes[index].RobotId);
            Assert.Equal(sequential.Routes[index].Cells, parallel.Routes[index].Cells);
        }

        var path = parallel.Routes[0].Cells;
        Assert.Equal(left, path[0]);
        Assert.Equal(pickup, path[^1]);
        Assert.Equal(10, path.Count);
        Assert.DoesNotContain(top, path);
        Assert.DoesNotContain(path, cell => cell.Column == 3 && cell.Row is >= 2 and <= 4);
        Assert.Equal([top, new RobotPosition(1, 6)], parallel.Routes[1].Cells);
        Assert.Equal(left, sequential.Robots.Single(robot => robot.Id == "R01").Position);
        Assert.Equal(top, sequential.Robots.Single(robot => robot.Id == "R02").Position);
        Assert.All(sequential.Tasks, task => Assert.Equal(0, task.Step));

        using var move = await _client.PutAsync($"/api/robots/R02/tasks/{secondTask}/steps/1", null);
        move.EnsureSuccessStatusCode();
        var afterPickup = await ReadActivityAsync(warehouse);
        Assert.Equal(target, afterPickup.Routes[1].Cells[^1]);
        Assert.True(afterPickup.Tasks.Single(task => task.Id == secondTask).PickedUp);

        await AddRobotAsync(warehouse, "R03", target);
        var blocked = await ReadActivityAsync(warehouse);
        Assert.Empty(blocked.Routes[1].Cells);
        Assert.Equal(target, blocked.Robots.Single(robot => robot.Id == "R03").Position);
    }

    [Fact]
    public async Task RequestWithoutRoutesUsesTheSequentialModeAndRequiresAuthorization()
    {
        var activity = await ReadActivityAsync(1);
        Assert.Empty(activity.Routes);
        Assert.False(activity.Parallel);

        using var anonymous = _factory.CreateAnonymousClient();
        using var response = await anonymous.GetAsync("/api/warehouses/1/activity");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<long> CreateWarehouseAsync()
    {
        using var response = await _client.PostAsJsonAsync("/api/warehouses", new { name = "Rutas", rows = 5, columns = 7 });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!.Id;
    }

    private async Task AddRobotAsync(long warehouseId, string id, RobotPosition cell)
    {
        using var registered = await _client.PostAsJsonAsync("/api/robots", new { id, warehouseId });
        registered.EnsureSuccessStatusCode();
        using var positioned = await _client.PutAsJsonAsync($"/api/robots/{id}/position", cell);
        positioned.EnsureSuccessStatusCode();
    }

    private async Task<long> AssignTaskAsync(long warehouseId, string robotId, RobotPosition pickupCell, RobotPosition destinationCell)
    {
        using var created = await _client.PostAsJsonAsync("/api/tasks", new
        {
            warehouseId,
            pickup = "Recogida",
            destination = "Entrega",
            pickupCell,
            destinationCell
        });
        created.EnsureSuccessStatusCode();
        var task = (await created.Content.ReadFromJsonAsync<TransportTaskResponse>())!;
        using var assigned = await _client.PutAsJsonAsync($"/api/tasks/{task.Id}/assignment", new { robotId });
        assigned.EnsureSuccessStatusCode();
        return task.Id;
    }

    private async Task<WarehouseActivityResponse> ReadActivityAsync(long warehouseId, bool parallel = true) =>
        (await _client.GetFromJsonAsync<WarehouseActivityResponse>($"/api/warehouses/{warehouseId}/activity?parallel={parallel}"))!;

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
