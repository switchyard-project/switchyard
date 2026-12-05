using Microsoft.AspNetCore.Hosting;
using Switchyard.Api.Data;
using Switchyard.Contracts;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Switchyard.Tests;

internal sealed class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath;

    public TestApiFactory(string databasePath, bool prepareWarehouse = true)
    {
        _databasePath = databasePath;
        if (prepareWarehouse)
        {
            DatabaseInitializer.Initialize(databasePath);
            var warehouses = new WarehouseRepository(databasePath);
            if (warehouses.GetAll().Count == 0)
                warehouses.Create(new CreateWarehouseRequest { Name = "Almacén de pruebas", Rows = 12, Columns = 12 });
        }
    }

    public new HttpClient CreateClient()
    {
        var client = CreateAnonymousClient();
        SignInAsync(client, "tests@switchyard.local", "Tests.Password-2026!").GetAwaiter().GetResult();
        return client;
    }

    public HttpClient CreateAnonymousClient() => base.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public static async Task SignInAsync(HttpClient client, string email, string password)
    {
        await RefreshCsrfAsync(client);
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        await RefreshCsrfAsync(client);
    }

    public static async Task RefreshCsrfAsync(HttpClient client)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Database:Path", _databasePath);
        builder.UseSetting("Demo:Enabled", "false");
        builder.UseSetting("LocalRobots:AutoStart", "false");
        builder.UseSetting("Bootstrap:AdminEmail", "tests@switchyard.local");
        builder.UseSetting("Bootstrap:AdminPassword", "Tests.Password-2026!");
    }
}
