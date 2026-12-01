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
        Assert.Equal(task.Id, (await robot.ClaimTaskAsync("R01"))!.Id);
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

    [Fact]
    public async Task ChargingUsesAReachableFreeCellAndRejectsDuplicateStepsFromTheSamePosition()
    {
        var warehouse = await CreateWarehouseAsync(3, 5);
        var robot = new RobotApiClient(_client);
        var start = new RobotPosition(2, 1);
        await RegisterAsync("R01", warehouse);
        await RegisterAsync("R02", warehouse);
        await PlaceAsync("R01", start);
        await PlaceAsync("R02", new RobotPosition(1, 1));
        using var shelf = await AddShelfAsync(warehouse, 2, 2);
        shelf.EnsureSuccessStatusCode();
        await AddChargingAsync(warehouse, 1, 1);
        await AddChargingAsync(warehouse, 2, 4);
        var delivery = await FinishAtAsync(warehouse, robot, start);

        var attempts = await Task.WhenAll(RequestChargingStepAsync(start), RequestChargingStepAsync(start));
        try
        {
            var move = Assert.Single(attempts, attempt => attempt.StatusCode == HttpStatusCode.OK);
            Assert.Single(attempts, attempt => attempt.StatusCode == HttpStatusCode.NoContent);
            Assert.Equal(new RobotPosition(3, 1), await move.Content.ReadFromJsonAsync<RobotPosition>());
        }
        finally
        {
            foreach (var attempt in attempts) attempt.Dispose();
        }

        Assert.Equal(new RobotPosition(3, 2), await robot.MoveTowardsChargingAsync("R01"));
        Assert.Equal(new RobotPosition(3, 3), await robot.MoveTowardsChargingAsync("R01"));
        Assert.Equal(new RobotPosition(2, 3), await robot.MoveTowardsChargingAsync("R01"));
        Assert.Equal(new RobotPosition(2, 4), await robot.MoveTowardsChargingAsync("R01"));
        Assert.Null(await robot.MoveTowardsChargingAsync("R01"));
        var completed = await _client.GetFromJsonAsync<TransportTaskResponse>($"/api/tasks/{delivery}");
        Assert.Equal(TransportTaskResponse.Completed, completed!.Status);
    }

    [Fact]
    public async Task RobotReturnsOnlyAfterADeliveryAndAnAssignmentInterruptsCharging()
    {
        var warehouse = await CreateWarehouseAsync(1, 5);
        var robot = new RobotApiClient(_client);
        var start = new RobotPosition(1, 1);
        var middle = new RobotPosition(1, 2);
        await RegisterAsync("R01", warehouse);
        await AddChargingAsync(warehouse, 1, 5);
        await PlaceAsync("R01", start);

        Assert.Null(await robot.MoveTowardsChargingAsync("R01"));
        await FinishAtAsync(warehouse, robot, start);
        Assert.Equal(middle, await robot.MoveTowardsChargingAsync("R01"));

        var next = await CreateTaskAsync(warehouse, middle, start);
        await AssignAsync(next.Id, "R01");
        using var stale = await RequestChargingStepAsync(middle);
        Assert.Equal(HttpStatusCode.NoContent, stale.StatusCode);
        Assert.Equal(RobotStepResponse.Completed, (await robot.AdvanceTaskAsync("R01", next.Id, 1)).Status);
        Assert.Equal(middle, await robot.MoveTowardsChargingAsync("R01"));
    }

    [Fact]
    public async Task ChargingWaitsForAPassageAndLeavesUnfinishedTaskEndpointsFree()
    {
        var warehouse = await CreateWarehouseAsync(2, 4);
        var robot = new RobotApiClient(_client);
        var start = new RobotPosition(1, 1);
        var charger = new RobotPosition(1, 4);
        await RegisterAsync("R01", warehouse);
        await RegisterAsync("R02", warehouse);
        await PlaceAsync("R01", start);
        await PlaceAsync("R02", new RobotPosition(1, 3));
        using var shelf = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse}/zones", new
        {
            name = "Lateral",
            kind = "shelf",
            startRow = 2,
            startColumn = 2,
            rows = 1,
            columns = 3
        });
        shelf.EnsureSuccessStatusCode();
        await AddChargingAsync(warehouse, charger.Row, charger.Column);
        await FinishAtAsync(warehouse, robot, start);

        Assert.Null(await robot.MoveTowardsChargingAsync("R01"));
        await PlaceAsync("R02", new RobotPosition(2, 1));
        var pending = await CreateTaskAsync(warehouse, new RobotPosition(1, 3), charger);
        Assert.Null(await robot.MoveTowardsChargingAsync("R01"));

        await AssignAsync(pending.Id, "R01");
        await robot.AdvanceTaskAsync("R01", pending.Id, 1);
        await robot.AdvanceTaskAsync("R01", pending.Id, 2);
        Assert.Equal(RobotStepResponse.Completed, (await robot.AdvanceTaskAsync("R01", pending.Id, 3)).Status);
        Assert.Null(await robot.MoveTowardsChargingAsync("R01"));
    }

    private async Task<long> FinishAtAsync(long warehouse, RobotApiClient robot, RobotPosition cell)
    {
        var task = await CreateTaskAsync(warehouse, cell, cell);
        await AssignAsync(task.Id, "R01");
        Assert.Equal(RobotStepResponse.Completed, (await robot.AdvanceTaskAsync("R01", task.Id, 1)).Status);
        return task.Id;
    }

    private Task<HttpResponseMessage> RequestChargingStepAsync(RobotPosition from) =>
        _client.PutAsJsonAsync("/api/robots/R01/charging-step", from);

    private async Task AddChargingAsync(long warehouse, int row, int column)
    {
        using var response = await _client.PostAsJsonAsync($"/api/warehouses/{warehouse}/zones", new
        {
            name = $"Carga {row} {column}",
            kind = "charging",
            startRow = row,
            startColumn = column,
            rows = 1,
            columns = 1
        });
        response.EnsureSuccessStatusCode();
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
