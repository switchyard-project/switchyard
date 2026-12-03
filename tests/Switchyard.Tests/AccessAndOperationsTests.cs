using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Switchyard.Api.Data;
using Switchyard.Api.Demo;
using Switchyard.Contracts;
using Switchyard.Api.Security;

namespace Switchyard.Tests;

public sealed class AccessAndOperationsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "switchyard-access", Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _admin;
    public AccessAndOperationsTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "test.db"));
        _admin = _factory.CreateClient();
    }

    [Fact]
    public async Task AnonymousRequestsAndForgedFormsCannotChangeState()
    {
        using var anonymous = _factory.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/warehouses")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/tasks", TaskRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/auth/login",
            new { email = "tests@switchyard.local", password = "Tests.Password-2026!" })).StatusCode);
        _admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.PostAsJsonAsync("/api/tasks", TaskRequest())).StatusCode);
    }

    [Theory]
    [InlineData("employee")]
    [InlineData("manager")]
    public async Task WarehouseAssignmentsProtectListsIdsAndWrites(string role)
    {
        var other = await Warehouse("Privado");
        var robot = await Robot(other.Id);
        var task = await Task(other.Id);
        using var user = await User(role, [1]);
        Assert.Single((await user.GetFromJsonAsync<WarehouseResponse[]>("/api/warehouses"))!);
        foreach (var route in new[] { $"/api/warehouses/{other.Id}", $"/api/warehouses/{other.Id}/zones",
            $"/api/warehouses/{other.Id}/activity", $"/api/robots/{robot.Id}", $"/api/tasks/{task.Id}", $"/api/tasks?warehouseId={other.Id}",
            $"/api/warehouses/{other.Id}/events", "/api/users" })
            Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/tasks", TaskRequest(other.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync($"/api/tasks/{task.Id}", TaskRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await user.PostAsJsonAsync("/api/tasks", TaskRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/warehouses", new { name = "No", rows = 4, columns = 4 })).StatusCode);
        Assert.Equal(role == "manager" ? HttpStatusCode.Created : HttpStatusCode.Forbidden,
            (await user.PostAsJsonAsync("/api/robots", new { name = "Robot autorizado" })).StatusCode);
    }

    [Fact]
    public async Task ManagerMayWorkInSeveralAssignedWarehouses()
    {
        var second = await Warehouse("Segundo");
        using var manager = await User("manager", [1, second.Id]);
        Assert.Equal(2, (await manager.GetFromJsonAsync<WarehouseResponse[]>("/api/warehouses"))!.Length);
        Assert.Equal(HttpStatusCode.Created, (await manager.PostAsJsonAsync($"/api/warehouses/{second.Id}/zones", Zone())).StatusCode);
    }

    [Fact]
    public async Task EmployeeCannotAssignEditOrDeleteEvenInAuthorizedWarehouse()
    {
        var task = await Task();
        var robot = await Robot();
        using var employee = await User("employee", [1]);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PutAsJsonAsync($"/api/tasks/{task.Id}", TaskRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PutAsJsonAsync($"/api/tasks/{task.Id}/assignment", new { robotId = robot.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsJsonAsync("/api/warehouses/1/zones", Zone())).StatusCode);
    }

    [Fact]
    public async Task PermissionChangesKeepTheSessionAndImmediatelyApplyNewAccess()
    {
        var second = await Warehouse("Segundo");
        using var manager = await User("manager", [1]);
        var me = (await manager.GetFromJsonAsync<UserView>("/api/auth/me"))!;
        using var update = await _admin.PutAsJsonAsync($"/api/users/{me.Id}", new SaveUserRequest
        { Email = me.Email, Name = "Nombre actualizado", Role = "employee", WarehouseIds = [second.Id] });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var refreshed = (await manager.GetFromJsonAsync<UserView>("/api/auth/me"))!;
        Assert.Equal("employee", refreshed.Role);
        Assert.Equal("Nombre actualizado", refreshed.Name);
        Assert.Equal([second.Id], refreshed.WarehouseIds);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync("/api/warehouses/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync($"/api/warehouses/{second.Id}/zones", Zone())).StatusCode);
        // The original cookie and antiforgery token remain valid after changing name and role.
        Assert.Equal(HttpStatusCode.Created, (await manager.PostAsJsonAsync("/api/tasks", TaskRequest(second.Id))).StatusCode);
    }

    [Fact]
    public async Task RemovingAdministratorRoleDoesNotKeepCookiePrivileges()
    {
        using var administrator = await User("admin", []);
        var me = (await administrator.GetFromJsonAsync<UserView>("/api/auth/me"))!;
        (await _admin.PutAsJsonAsync($"/api/users/{me.Id}", new SaveUserRequest
        { Email = me.Email, Name = me.Name, Role = "employee", WarehouseIds = [1] })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await administrator.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await administrator.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PasswordResetOrDeactivationRevokesExistingSessions(bool resetPassword)
    {
        using var employee = await User("employee", [1]);
        var me = (await employee.GetFromJsonAsync<UserView>("/api/auth/me"))!;
        var request = new SaveUserRequest
        {
            Email = me.Email,
            Name = me.Name,
            Role = me.Role,
            WarehouseIds = [1],
            Active = resetPassword,
            Password = resetPassword ? "Replacement.Password-2026!" : null
        };
        (await _admin.PutAsJsonAsync($"/api/users/{me.Id}", request)).EnsureSuccessStatusCode();
        // Reactivation must not restore a cookie issued before deactivation.
        (await _admin.PutAsJsonAsync($"/api/users/{me.Id}", new SaveUserRequest
        { Email = me.Email, Name = me.Name, Role = me.Role, WarehouseIds = [1] })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await employee.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task LoggingOutInvalidatesTheSession()
    {
        using var logout = await _admin.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _admin.GetAsync("/api/warehouses")).StatusCode);
    }

    [Fact]
    public async Task MachineCredentialOnlyControlsItsOwnRobotAndRotationRevokesIt()
    {
        var robot = await Robot();
        var other = await Robot();
        var token = await Token(robot.Id);
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.OK, (await machine.GetAsync($"/api/robots/{robot.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await machine.PostAsync($"/api/robots/{robot.Id}/tasks/claim", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync($"/api/robots/{other.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.GetAsync("/api/warehouses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.PostAsJsonAsync("/api/tasks", TaskRequest())).StatusCode);
        var foreignTask = await Task();
        await _admin.PutAsJsonAsync($"/api/tasks/{foreignTask.Id}/assignment", new { robotId = other.Id });
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.PutAsync($"/api/robots/{robot.Id}/tasks/{foreignTask.Id}/completion", null)).StatusCode);
        await Token(robot.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync($"/api/robots/{robot.Id}")).StatusCode);
    }

    [Fact]
    public async Task FriendlyNamesHaveIndependentGeneratedIdentities()
    {
        var first = await Robot();
        var second = await Robot();
        Assert.Equal("Águila norte", first.Name);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(32, first.Id.Length);
    }

    [Fact]
    public async Task PendingTasksCanChangeButAssignmentAtomicallyPreventsEditingAndDeletion()
    {
        var task = await Task();
        var robot = await Robot();
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/tasks/{task.Id}", TaskRequest(pickup: "Nueva"))).StatusCode);
        await _admin.PutAsJsonAsync($"/api/tasks/{task.Id}/assignment", new { robotId = robot.Id });
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync($"/api/tasks/{task.Id}", TaskRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
        var pending = await Task();
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/tasks/{pending.Id}")).StatusCode);
    }

    [Fact]
    public async Task ZoneChangesRespectOtherZonesRobotsAndLiveTaskCoordinates()
    {
        var zone = (await (await _admin.PostAsJsonAsync("/api/warehouses/1/zones", Zone())).Content.ReadFromJsonAsync<ZoneResponse>())!;
        var robot = await Robot();
        await _admin.PutAsJsonAsync($"/api/robots/{robot.Id}/position", new RobotPosition(3, 3));
        var path = $"/api/warehouses/1/zones/{zone.Id}";
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync(path, Zone("shelf", 3, 3))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(path, Zone("dock", 3, 3))).StatusCode);
        await _admin.PostAsJsonAsync("/api/tasks", new { pickup = "Bahía", destination = "Salida", pickupCell = new RobotPosition(3, 3), destinationCell = new RobotPosition(4, 4) });
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PutAsJsonAsync(path, Zone("dock", 5, 5))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(path, Zone("dock", 3, 3))).StatusCode);
    }

    [Fact]
    public async Task CompletedTasksAndEventsRemainAvailableWithoutDuplicateCompletionEvents()
    {
        var task = await Task();
        var robot = await Robot();
        await _admin.PutAsJsonAsync($"/api/tasks/{task.Id}/assignment", new { robotId = robot.Id });
        for (var i = 0; i < 2; i++) await _admin.PutAsync($"/api/robots/{robot.Id}/tasks/{task.Id}/completion", null);
        Assert.Equal("completed", (await _admin.GetFromJsonAsync<TransportTaskResponse>($"/api/tasks/{task.Id}"))!.Status);
        var events = await _admin.GetFromJsonAsync<JsonElement[]>("/api/warehouses/1/events");
        Assert.Single(events!, item => item.GetProperty("kind").GetString() == "completed");
        Assert.Single(events!, item => item.GetProperty("kind").GetString() == "assigned");
    }

    [Fact]
    public void DemoPreparationPreservesExistingDataAndDoesNotDuplicateItsFleet()
    {
        var path = Path.Combine(_directory, "demo.db");
        DatabaseInitializer.Initialize(path);
        var warehouses = new WarehouseRepository(path);
        warehouses.CreateZone(1, Zone());
        var accounts = new AccountRepository(path);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Demo:Enabled"] = "true" }).Build();
        var environment = new HostingEnvironment { EnvironmentName = Environments.Development };
        var first = DemoInitializer.Initialize(path, environment, configuration, accounts)!;
        Assert.NotEqual(1, first.Id);
        Assert.Single(warehouses.GetZones(1));
        Assert.Equal(7, warehouses.GetZones(first.Id).Count);
        Assert.Equal(3, new RobotRepository(path).GetAll(first.Id).Count);
        var second = DemoInitializer.Initialize(path, environment, configuration, accounts)!;
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.RobotIds, second.RobotIds);
        Assert.Equal(2, warehouses.GetAll().Count);
        Assert.Equal(3, accounts.List().Count);
    }

    [Fact]
    public void ProductionDoesNotCreateDemoAccountsEvenWhenDemoFlagIsSet()
    {
        var path = Path.Combine(_directory, "production.db");
        DatabaseInitializer.Initialize(path);
        var accounts = new AccountRepository(path);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Demo:Enabled"] = "true" }).Build();
        Assert.Null(DemoInitializer.Initialize(path, new HostingEnvironment { EnvironmentName = Environments.Production }, configuration, accounts));
        Assert.Empty(accounts.List());
        Assert.Empty(new RobotRepository(path).GetAll());
    }

    [Fact]
    public async Task MissingCommunicationEmitsOneEventAndReconnectClearsIt()
    {
        var robot = await Robot();
        var path = Path.Combine(_directory, "test.db");
        var events = new EventRepository(path);
        events.Touch(robot.Id);
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE robot_signals SET last_seen='2000-01-01T00:00:00.000Z';";
            command.ExecuteNonQuery();
        }
        events.DetectDisconnected();
        events.DetectDisconnected();
        Assert.Single(events.Get(1, 0), item => item.Kind == "offline");
        events.Touch(robot.Id);
        Assert.Equal("online", events.Get(1, 0).Last().Kind);
    }

    [Fact]
    public async Task RobotModeRequiresManagementPermissionAndSurvivesDatabaseInitialization()
    {
        var robot = await Robot();
        var mode = new { controlMode = "manual" };
        using var employee = await User("employee", [1]);
        using var otherManager = await User("manager", []);
        using var manager = await User("manager", [1]);
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(robot.Id));
        foreach (var forbidden in new[] { employee, otherManager, machine })
            Assert.Equal(HttpStatusCode.Forbidden, (await forbidden.PutAsJsonAsync($"/api/robots/{robot.Id}/control-mode", mode)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync($"/api/robots/{robot.Id}/control-mode", new { controlMode = "unknown" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/api/robots/{robot.Id}/control-mode", mode)).StatusCode);
        DatabaseInitializer.Initialize(Path.Combine(_directory, "test.db"));
        var stored = (await _admin.GetFromJsonAsync<RobotResponse>($"/api/robots/{robot.Id}"))!;
        Assert.Equal(RobotControlMode.Manual, stored.ControlMode);
        Assert.False(stored.IsConnected);
        await machine.GetAsync($"/api/robots/{robot.Id}/tasks/assigned");
        Assert.True((await _admin.GetFromJsonAsync<RobotResponse>($"/api/robots/{robot.Id}"))!.IsConnected);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/robots/{robot.Id}/control-mode", new { controlMode = "automatic" })).StatusCode);
    }

    [Fact]
    public async Task StartingLocalRobotRequiresManagementPermissionAndInitialCharge()
    {
        var robot = await Robot();
        using var employee = await User("employee", [1]);
        using var foreignManager = await User("manager", []);
        using var manager = await User("manager", [1]);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await foreignManager.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        (await manager.PutAsJsonAsync($"/api/robots/{robot.Id}/position", new RobotPosition(2, 2))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(robot.Id));
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        await machine.GetAsync($"/api/robots/{robot.Id}/tasks/assigned");
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PutAsJsonAsync($"/api/robots/{robot.Id}/position", new RobotPosition(3, 3))).StatusCode);
    }

    private async Task<HttpClient> User(string role, long[] warehouses)
    {
        var email = $"{Guid.NewGuid():N}@switchyard.local";
        var request = new SaveUserRequest { Email = email, Name = role, Role = role, Password = "Tests.User-2026!", WarehouseIds = warehouses };
        (await _admin.PostAsJsonAsync("/api/users", request)).EnsureSuccessStatusCode();
        var client = _factory.CreateAnonymousClient();
        await TestApiFactory.SignInAsync(client, email, request.Password);
        return client;
    }
    private async Task<string> Token(string robotId) => (await (await _admin.PostAsync($"/api/robots/{robotId}/credential", null))
        .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    private async Task<RobotResponse> Robot(long warehouseId = 1) => (await (await _admin.PostAsJsonAsync("/api/robots",
        new { name = "Águila norte", warehouseId })).Content.ReadFromJsonAsync<RobotResponse>())!;
    private async Task<WarehouseResponse> Warehouse(string name) => (await (await _admin.PostAsJsonAsync("/api/warehouses",
        new { name, rows = 8, columns = 8 })).Content.ReadFromJsonAsync<WarehouseResponse>())!;
    private async Task<TransportTaskResponse> Task(long warehouseId = 1) => (await (await _admin.PostAsJsonAsync("/api/tasks", TaskRequest(warehouseId)))
        .Content.ReadFromJsonAsync<TransportTaskResponse>())!;
    private static CreateTransportTaskRequest TaskRequest(long warehouseId = 1, string pickup = "Origen") => new() { WarehouseId = warehouseId, Pickup = pickup, Destination = "Destino" };
    private static CreateZoneRequest Zone(string kind = "dock", int row = 1, int column = 1) => new() { Name = "Zona", Kind = kind, StartRow = row, StartColumn = column, Rows = 1, Columns = 1 };
    public void Dispose() { _admin.Dispose(); _factory.Dispose(); if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
