using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Switchyard.Api;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class RobotLifecycleTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "switchyard-lifecycle", Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _factory;
    private readonly HttpClient _admin;
    public RobotLifecycleTests()
    {
        _factory = new TestApiFactory(Path.Combine(_directory, "test.db"));
        _admin = _factory.CreateClient();
    }

    [Theory]
    [InlineData("http://0.0.0.0:5080", "http://127.0.0.1:5080/")]
    [InlineData("http://[::]:5080", "http://[::1]:5080/")]
    [InlineData("http://*:5080", "http://localhost:5080/")]
    [InlineData("http://+:5080", "http://localhost:5080/")]
    [InlineData("https://0.0.0.0:7080", "https://localhost:7080/")]
    [InlineData("https://192.168.1.20:7080", "https://192.168.1.20:7080/")]
    [InlineData("http://192.168.1.20:5080", null)]
    public void ListenerAddressesAreNotUsedAsWildcardClientDestinations(string listener, string? expected)
    {
        Assert.Equal(expected, LocalRobotFleet.GetClientAddress([listener])?.AbsoluteUri);
        Assert.Equal("http://localhost:5080/", LocalRobotFleet.GetClientAddress(["https://0.0.0.0:7080", "http://localhost:5080"])!.AbsoluteUri);
    }

    [Fact]
    public async Task SuspendingAnExternalClientRevokesItsTokenAndPreservesItsTaskAndPositionAfterRestart()
    {
        var robot = await Robot();
        (await _admin.PutAsJsonAsync($"/api/robots/{robot.Id}/position", new RobotPosition(2, 1))).EnsureSuccessStatusCode();
        var task = await (await _admin.PostAsJsonAsync("/api/tasks", new { pickup = "A", destination = "B" })).Content.ReadFromJsonAsync<TransportTaskResponse>();
        (await _admin.PutAsJsonAsync($"/api/tasks/{task!.Id}/assignment", new { robotId = robot.Id })).EnsureSuccessStatusCode();
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(robot.Id));
        (await machine.GetAsync($"/api/robots/{robot.Id}/tasks/assigned")).EnsureSuccessStatusCode();
        for (var attempt = 0; attempt < 2; attempt++)
            (await _admin.DeleteAsync($"/api/robots/{robot.Id}/connection")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.PostAsync($"/api/robots/{robot.Id}/tasks/claim", null)).StatusCode);
        var repository = new EventRepository(Path.Combine(_directory, "test.db"));
        repository.Touch(robot.Id); // A late signal from a previously authorised request cannot revive a suspension.
        Assert.Single(repository.Get(1, 0), item => item.Kind == "disconnected");
        var stopped = (await _admin.GetFromJsonAsync<RobotResponse>($"/api/robots/{robot.Id}"))!;
        Assert.False(stopped.IsConnected);
        Assert.False(stopped.ConnectionEnabled);
        Assert.Equal("suspended", stopped.ConnectionState);
        Assert.Equal(new RobotPosition(2, 1), stopped.Position);
        Assert.Equal(HttpStatusCode.Conflict, (await _admin.PostAsync($"/api/robots/{robot.Id}/restart", null)).StatusCode);
        _admin.Dispose(); _factory.Dispose();
        using var restarted = new TestApiFactory(Path.Combine(_directory, "test.db"));
        using var client = restarted.CreateClient();
        Assert.False((await client.GetFromJsonAsync<RobotResponse>($"/api/robots/{robot.Id}"))!.ConnectionEnabled);
        Assert.Equal("assigned", (await client.GetFromJsonAsync<TransportTaskResponse>($"/api/tasks/{task.Id}"))!.Status);
    }

    [Fact]
    public async Task NewExternalCredentialReenablesAccessAndInvalidatesThePreviousOne()
    {
        var robot = await Robot();
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(robot.Id));
        (await machine.GetAsync($"/api/robots/{robot.Id}/tasks/assigned")).EnsureSuccessStatusCode();
        var replacement = await Token(robot.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await machine.GetAsync($"/api/robots/{robot.Id}")).StatusCode);
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", replacement);
        (await machine.GetAsync($"/api/robots/{robot.Id}")).EnsureSuccessStatusCode();
        var saved = (await _admin.GetFromJsonAsync<RobotResponse>($"/api/robots/{robot.Id}"))!;
        Assert.True(saved.ConnectionEnabled);
        Assert.Equal("external", saved.ClientKind);
    }

    [Fact]
    public async Task LifecycleWritesRequireScopedManagementAndAntiforgery()
    {
        var robot = await Robot();
        using var machine = _factory.CreateAnonymousClient();
        machine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(robot.Id));
        foreach (var role in new[] { "employee", "manager" })
        {
            var email = role + "@lifecycle.local";
            (await _admin.PostAsJsonAsync("/api/users", new { email, name = role, role, password = "Lifecycle.Tests-2026!", warehouseIds = role == "employee" ? new[] { 1 } : [] })).EnsureSuccessStatusCode();
            using var user = _factory.CreateAnonymousClient();
            await TestApiFactory.SignInAsync(user, email, "Lifecycle.Tests-2026!");
            Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync($"/api/robots/{robot.Id}/connection")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsync($"/api/robots/{robot.Id}/restart", null)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.DeleteAsync($"/api/robots/{robot.Id}/connection")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await machine.PostAsync($"/api/robots/{robot.Id}/restart", null)).StatusCode);
        _admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await _admin.DeleteAsync($"/api/robots/{robot.Id}/connection")).StatusCode);
    }

    [Fact]
    public async Task ProductionKeepsExternalCredentialsButDoesNotLaunchLocalProcesses()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var admin = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        await TestApiFactory.SignInAsync(admin, "tests@switchyard.local", "Tests.Password-2026!");
        var robot = await (await admin.PostAsJsonAsync("/api/robots", new { name = "Externo" })).Content.ReadFromJsonAsync<RobotResponse>();
        Assert.False(robot!.LocalControlAvailable);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/robots/{robot.Id}/connection", null)).StatusCode);
        (await admin.PostAsync($"/api/robots/{robot.Id}/credential", null)).EnsureSuccessStatusCode();
    }

    private async Task<RobotResponse> Robot() => (await (await _admin.PostAsJsonAsync("/api/robots", new { name = "Cliente propio" })).Content.ReadFromJsonAsync<RobotResponse>())!;
    private async Task<string> Token(string id) => (await (await _admin.PostAsync($"/api/robots/{id}/credential", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
    public void Dispose() { _admin.Dispose(); _factory.Dispose(); if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
