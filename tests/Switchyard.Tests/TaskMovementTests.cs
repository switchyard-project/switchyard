using System.Net;
using System.Net.Http.Json;
using Switchyard.Contracts;
using Switchyard.Robot;

namespace Switchyard.Tests;

public sealed class TaskMovementTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public TaskMovementTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task TakesTheShortestDetourAndFinishesAfterPickupEvenAcrossRestart()
    {
        var warehouse = await CreateWarehouseAsync(3, 5);
        var robot = new RobotApiClient(_client);
        await RegisterAsync("R01", warehouse);
        await PlaceAsync("R01", new RobotPosition(2, 1));
        using var shelf = await AddShelfAsync(warehouse, 2, 2);
        Assert.Equal(HttpStatusCode.Created, shelf.StatusCode);
        var task = await CreateTaskAsync(warehouse, new RobotPosition(2, 3), new RobotPosition(2, 4));
        Assert.Null(await robot.ClaimTaskAsync("R01"));
        await AssignAsync(task.Id, "R01");

        using var earlyCompletion = await _client.PutAsync($"/api/robots/R01/tasks/{task.Id}/completion", null);
        Assert.Equal(HttpStatusCode.Conflict, earlyCompletion.StatusCode);
        using var outOfOrder = await _client.PutAsync($"/api/robots/R01/tasks/{task.Id}/steps/2", null);
        Assert.Equal(HttpStatusCode.Conflict, outOfOrder.StatusCode);
        using var foreign = await _client.PutAsync($"/api/robots/R02/tasks/{task.Id}/steps/1", null);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        using var newShelf = await AddShelfAsync(warehouse, 2, 4);
        Assert.Equal(HttpStatusCode.Conflict, newShelf.StatusCode);

        var copies = await Task.WhenAll(robot.AdvanceTaskAsync("R01", task.Id, 1),
            robot.AdvanceTaskAsync("R01", task.Id, 1));
        Assert.All(copies, step => Assert.Equal(
            new RobotStepResponse(RobotStepResponse.Moving, new RobotPosition(1, 1), false), step));

        Assert.Equal(new RobotPosition(1, 2), (await robot.AdvanceTaskAsync("R01", task.Id, 2)).Position);
        Assert.Equal(new RobotPosition(1, 3), (await robot.AdvanceTaskAsync("R01", task.Id, 3)).Position);
        var pickup = await robot.AdvanceTaskAsync("R01", task.Id, 4);
        Assert.Equal(new RobotStepResponse(RobotStepResponse.Moving, task.PickupCell, true), pickup);
        Assert.Equal(new RobotPosition(2, 3), (await _client.GetFromJsonAsync<RobotResponse>("/api/robots/R01"))!.Position);
        _factory.Dispose();

        using var restarted = new TestApiFactory(Path.Combine(_directory, "switchyard.db"));
        using var afterRestart = restarted.CreateClient();
        var resumedRobot = new RobotApiClient(afterRestart);
        Assert.Equal(4L, (await resumedRobot.GetAssignedTaskAsync("R01"))!.Step);
        var delivery = await resumedRobot.AdvanceTaskAsync("R01", task.Id, 5);
        Assert.Equal(new RobotStepResponse(RobotStepResponse.Completed, task.DestinationCell, true), delivery);
        Assert.Equal(delivery, await resumedRobot.AdvanceTaskAsync("R01", task.Id, 5));
        Assert.Null(await resumedRobot.GetAssignedTaskAsync("R01"));
        Assert.Equal(TransportTaskResponse.Completed, (await resumedRobot.CompleteTaskAsync("R01", task.Id)).Status);
    }

    [Fact]
    public async Task WaitsForInitialPlacementAndForAnOccupiedCellToClear()
    {
        var warehouse = await CreateWarehouseAsync(2, 2);
        var robot = new RobotApiClient(_client);
        await RegisterAsync("R01", warehouse);
        await RegisterAsync("R02", warehouse);
        await PlaceAsync("R02", new RobotPosition(1, 2));
        var task = await CreateTaskAsync(warehouse, new RobotPosition(1, 1), new RobotPosition(1, 2));
        await AssignAsync(task.Id, "R01");

        Assert.Equal(RobotStepResponse.Unplaced, (await robot.AdvanceTaskAsync("R01", task.Id, 1)).Status);
        await PlaceAsync("R01", new RobotPosition(1, 1));
        var waitingWithPickup = await robot.AdvanceTaskAsync("R01", task.Id, 1);
        Assert.Equal(new RobotStepResponse(RobotStepResponse.Blocked, new RobotPosition(1, 1), true), waitingWithPickup);
        Assert.Equal(1L, (await robot.GetAssignedTaskAsync("R01"))!.Step);
        Assert.Equal(waitingWithPickup, await robot.AdvanceTaskAsync("R01", task.Id, 2));
        Assert.Equal(1L, (await robot.GetAssignedTaskAsync("R01"))!.Step);

        await PlaceAsync("R02", new RobotPosition(2, 1));
        Assert.Equal(new RobotStepResponse(RobotStepResponse.Completed, task.DestinationCell, true),
            await robot.AdvanceTaskAsync("R01", task.Id, 2));
    }

    [Fact]
    public async Task ConcurrentMovesCannotEnterTheSameCell()
    {
        var warehouse = await CreateWarehouseAsync(1, 3);
        var robot = new RobotApiClient(_client);
        await RegisterAsync("R01", warehouse);
        await RegisterAsync("R02", warehouse);
        var left = new RobotPosition(1, 1);
        var right = new RobotPosition(1, 3);
        var center = new RobotPosition(1, 2);
        await PlaceAsync("R01", left);
        await PlaceAsync("R02", right);
        var first = await CreateTaskAsync(warehouse, left, center);
        var second = await CreateTaskAsync(warehouse, right, center);
        await AssignAsync(first.Id, "R01");
        await AssignAsync(second.Id, "R02");

        var results = await Task.WhenAll(robot.AdvanceTaskAsync("R01", first.Id, 1),
            robot.AdvanceTaskAsync("R02", second.Id, 1));
        var completed = Assert.Single(results, step => step.Status == RobotStepResponse.Completed);
        var blocked = Assert.Single(results, step => step.Status == RobotStepResponse.Blocked);
        Assert.Equal(center, completed.Position);
        Assert.NotEqual(center, blocked.Position);
    }

    [Fact]
    public async Task CreateRejectsPartialOutOfBoundsAndShelfCoordinates()
    {
        var warehouse = await CreateWarehouseAsync(3, 3);
        using var shelf = await AddShelfAsync(warehouse, 2, 2);
        Assert.Equal(HttpStatusCode.Created, shelf.StatusCode);

        var free = new RobotPosition(1, 1);
        using var partial = await PostTaskAsync(warehouse, free, null);
        using var outside = await PostTaskAsync(warehouse, free, new RobotPosition(4, 1));
        using var occupied = await PostTaskAsync(warehouse, new RobotPosition(2, 2), free);
        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, occupied.StatusCode);
    }

    private async Task<long> CreateWarehouseAsync(int rows, int columns)
    {
        using var response = await _client.PostAsJsonAsync("/api/warehouses", new { name = "Prueba", rows, columns });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WarehouseResponse>())!.Id;
    }

    private async Task RegisterAsync(string id, long warehouseId)
    {
        using var response = await _client.PostAsJsonAsync("/api/robots", new { id, warehouseId });
        response.EnsureSuccessStatusCode();
    }

    private async Task PlaceAsync(string id, RobotPosition position)
    {
        using var response = await _client.PutAsJsonAsync($"/api/robots/{id}/position", position);
        response.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> AddShelfAsync(long warehouseId, int row, int column) =>
        _client.PostAsJsonAsync($"/api/warehouses/{warehouseId}/zones", new
        {
            name = $"Estantería {row} {column}",
            kind = "shelf",
            startRow = row,
            startColumn = column,
            rows = 1,
            columns = 1
        });

    private Task<HttpResponseMessage> PostTaskAsync(long warehouseId, RobotPosition pickupCell, RobotPosition? destinationCell) =>
        _client.PostAsJsonAsync("/api/tasks", new { pickup = "Recogida", destination = "Entrega", warehouseId, pickupCell, destinationCell });

    private async Task<TransportTaskResponse> CreateTaskAsync(long warehouseId, RobotPosition pickupCell, RobotPosition destinationCell)
    {
        using var response = await PostTaskAsync(warehouseId, pickupCell, destinationCell);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransportTaskResponse>())!;
    }

    private async Task AssignAsync(long taskId, string robotId)
    {
        using var response = await _client.PutAsJsonAsync($"/api/tasks/{taskId}/assignment", new { robotId });
        response.EnsureSuccessStatusCode();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
