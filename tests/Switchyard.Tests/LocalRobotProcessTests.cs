using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class LocalRobotProcessTests
{
    [Fact]
    public async Task RestartAndDisconnect_AllowFurtherRegistrationsAndFleetReads()
    {
        var directory = Directory.CreateTempSubdirectory("switchyard-process-");
        try
        {
            using var factory = new TestApiFactory(Path.Combine(directory.FullName, "test.db"));
            factory.UseKestrel(0);
            var server = factory.Services.GetRequiredService<IServer>();
            var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var client = factory.CreateClient(new() { BaseAddress = new Uri(address) });
            client.Timeout = TimeSpan.FromSeconds(10);
            await TestApiFactory.SignInAsync(client, "tests@switchyard.local", "Tests.Password-2026!");
            (await client.PostAsJsonAsync("/api/warehouses/1/zones", new
            {
                name = "Carga",
                kind = "charging",
                startRow = 1,
                startColumn = 1,
                rows = 1,
                columns = 1
            })).EnsureSuccessStatusCode();
            (await client.PostAsJsonAsync("/api/robots", new { id = "LOCAL" })).EnsureSuccessStatusCode();
            const string robot = "/api/robots/LOCAL";
            (await client.PutAsJsonAsync($"{robot}/position", new RobotPosition(1, 1))).EnsureSuccessStatusCode();
            (await client.PostAsync($"{robot}/connection", null)).EnsureSuccessStatusCode();
            await WaitForCommunication();
            (await client.PostAsync($"{robot}/restart", null)).EnsureSuccessStatusCode();
            await WaitForCommunication();
            (await client.DeleteAsync($"{robot}/connection")).EnsureSuccessStatusCode();

            using var registration = await client.PostAsJsonAsync("/api/robots", new { name = "Nuevo" });
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            var robots = await client.GetFromJsonAsync<RobotResponse[]>("/api/robots");
            Assert.Contains(robots!, r => r.Id == "LOCAL" && !r.LocalProcessRunning && !r.ConnectionEnabled);
            Assert.Contains(robots!, r => r.Name == "Nuevo");

            async Task WaitForCommunication()
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                while (await client.GetFromJsonAsync<RobotResponse>(robot, timeout.Token)
                    is not { IsConnected: true, LocalProcessRunning: true })
                    await Task.Delay(100, timeout.Token);
            }
        }
        finally { directory.Delete(true); }
    }
}
