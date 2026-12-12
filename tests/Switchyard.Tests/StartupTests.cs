using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using Switchyard.Api.Data;
using Switchyard.Api.Demo;
using Switchyard.Api.Security;
using Switchyard.Contracts;

namespace Switchyard.Tests;

public sealed class StartupTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "switchyard-startup", Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(_directory, "test.db");

    [Fact]
    public async Task SwaggerListsEveryControllerOperationAndItsAuthenticationOptions()
    {
        using var factory = new TestApiFactory(DatabasePath);
        using var client = factory.CreateAnonymousClient();
        var document = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var paths = document.GetProperty("paths");
        var explorer = factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>();
        foreach (var api in explorer.ApiDescriptionGroups.Items.SelectMany(group => group.Items))
            Assert.True(paths.GetProperty("/" + api.RelativePath).TryGetProperty(api.HttpMethod!.ToLowerInvariant(), out _));

        var create = paths.GetProperty("/api/warehouses").GetProperty("post");
        Assert.True(create.GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(create.GetProperty("security")[0].TryGetProperty("Session", out _));
        Assert.False(paths.GetProperty("/api/auth/login").GetProperty("post").TryGetProperty("security", out _));
        var lookup = paths.GetProperty("/api/robots/{id}").GetProperty("get");
        Assert.Contains(lookup.GetProperty("security").EnumerateArray(), scheme => scheme.TryGetProperty("Robot", out _));
    }

    [Fact]
    public async Task ProductionDoesNotServeSwaggerOrItsDocument()
    {
        using var original = new TestApiFactory(DatabasePath);
        using var factory = original.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        foreach (var route in new[] { "/swagger/index.html", "/swagger/v1/swagger.json" })
        {
            using var response = await client.GetAsync(route);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    [Fact]
    public async Task OrdinaryStartupCreatesOnlyTheConfiguredAdministratorAndAllowsCreatingAnOwnWarehouse()
    {
        using (var factory = new TestApiFactory(DatabasePath, prepareWarehouse: false))
        using (var client = factory.CreateClient())
        {
            Assert.Empty((await client.GetFromJsonAsync<WarehouseResponse[]>("/api/warehouses"))!);
            var users = await client.GetFromJsonAsync<UserView[]>("/api/users");
            Assert.Equal("tests@switchyard.local", Assert.Single(users!).Email);
            Assert.Empty(Tables("demo_%"));
            using var response = await client.PostAsJsonAsync("/api/warehouses", new { name = "Empresa", rows = 8, columns = 8 });
            response.EnsureSuccessStatusCode();
        }
        using var restarted = new TestApiFactory(DatabasePath, prepareWarehouse: false);
        using var afterRestart = restarted.CreateClient();
        Assert.Equal("Empresa", Assert.Single((await afterRestart.GetFromJsonAsync<WarehouseResponse[]>("/api/warehouses"))!).Name);
        Assert.Single((await afterRestart.GetFromJsonAsync<UserView[]>("/api/users"))!);
    }

    [Theory]
    [InlineData("not-an-email", "Valid.Password-2026!")]
    [InlineData("initial@example.test", "short")]
    public void InvalidBootstrapConfigurationFailsBeforeCreatingAnUnusableAccount(string email, string password)
    {
        using var original = new TestApiFactory(DatabasePath, prepareWarehouse: false);
        using var factory = original.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Bootstrap:AdminEmail", email);
            builder.UseSetting("Bootstrap:AdminPassword", password);
        });
        var error = Assert.Throws<InvalidOperationException>(() => factory.StartServer());
        Assert.Contains("Bootstrap", error.Message);
        Assert.Empty(new AccountRepository(DatabasePath).List());
    }

    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public void SampleDataRequiresExplicitOptInAndDevelopment(string environment, bool enabled)
    {
        DatabaseInitializer.Initialize(DatabasePath);
        Seed(environment, enabled);
        Assert.Empty(new WarehouseRepository(DatabasePath).GetAll());
        Assert.Empty(new AccountRepository(DatabasePath).List());
        Assert.Empty(Tables("demo_%"));
    }

    [Fact]
    public void SampleDataPreservesOwnWarehouseAndEditsAcrossRestarts()
    {
        DatabaseInitializer.Initialize(DatabasePath);
        var warehouses = new WarehouseRepository(DatabasePath);
        var own = warehouses.Create(new CreateWarehouseRequest { Name = "Empresa", Rows = 8, Columns = 8 })!;
        warehouses.CreateZone(own.Id, new CreateZoneRequest { Name = "Zona propia", Kind = "dock", StartRow = 1, StartColumn = 1, Rows = 1, Columns = 1 });
        Seed();
        var demo = Assert.Single(warehouses.GetAll(), warehouse => warehouse.Id != own.Id);
        var robots = new RobotRepository(DatabasePath);
        var originalRobots = robots.GetAll(demo.Id);
        Assert.Equal(3, originalRobots.Count);
        Assert.Equal(7, warehouses.GetZones(demo.Id).Count);
        robots.SetControlMode(originalRobots[0].Id, "manual");
        robots.TrySetPosition(originalRobots[0].Id, new RobotPosition(2, 1));
        var accounts = new AccountRepository(DatabasePath);
        var manager = Assert.Single(accounts.List(), user => user.Role == "manager");
        accounts.Save(manager.Id, new SaveUserRequest
        {
            Email = manager.Email,
            Name = "Gestor editado",
            Role = "manager",
            Password = "Changed.Password-2026!",
            WarehouseIds = [own.Id]
        });
        DatabaseInitializer.Initialize(DatabasePath);
        Seed();
        Assert.Single(warehouses.GetZones(own.Id));
        Assert.Equal(2, warehouses.GetAll().Count);
        Assert.Equal(originalRobots.Select(robot => robot.Id), robots.GetAll(demo.Id).Select(robot => robot.Id));
        Assert.Equal("manual", robots.GetById(originalRobots[0].Id)!.ControlMode);
        Assert.Equal(new RobotPosition(2, 1), robots.GetById(originalRobots[0].Id)!.Position);
        Assert.Equal(3, accounts.List().Count);
        Assert.NotNull(accounts.Verify(manager.Email, "Changed.Password-2026!"));
        Assert.Equal([own.Id], accounts.Warehouses(manager.Id));
        Assert.Empty(Tables("demo_robots"));
    }

    [Fact]
    public void ExistingDemoMarkerIsReusedWithoutReadingOrChangingTheOldFleetRegistry()
    {
        DatabaseInitializer.Initialize(DatabasePath);
        Seed();
        var warehouses = new WarehouseRepository(DatabasePath);
        var original = Assert.Single(warehouses.GetAll());
        var robots = new RobotRepository(DatabasePath).GetAll(original.Id);
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE demo_robots(robot_id TEXT PRIMARY KEY REFERENCES robots(id)); INSERT INTO demo_robots SELECT id FROM robots;";
            command.ExecuteNonQuery();
        }
        DatabaseInitializer.Initialize(DatabasePath);
        Seed();
        Assert.Equal(original, Assert.Single(warehouses.GetAll()));
        Assert.Equal(robots, new RobotRepository(DatabasePath).GetAll(original.Id));
    }

    [Fact]
    public void LegacyRecordsGetAFallbackWarehouseWithoutSampleData()
    {
        Directory.CreateDirectory(_directory);
        using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE robots(id TEXT PRIMARY KEY NOT NULL, registered_at TEXT NOT NULL);
                INSERT INTO robots VALUES('OLD', '2026-11-27T12:00:00+00:00');
                """;
            command.ExecuteNonQuery();
        }
        DatabaseInitializer.Initialize(DatabasePath);
        DatabaseInitializer.Initialize(DatabasePath);
        Assert.Equal("Almacén inicial", Assert.Single(new WarehouseRepository(DatabasePath).GetAll()).Name);
        var migrated = new RobotRepository(DatabasePath).GetById("OLD")!;
        Assert.Equal(1, migrated.WarehouseId);
        Assert.Equal("external", migrated.ClientKind);
        Assert.True(migrated.ConnectionEnabled);
        Assert.Empty(new AccountRepository(DatabasePath).List());
        Assert.Empty(Tables("demo_%"));
    }

    private void Seed(string environment = "Development", bool enabled = true)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Demo:Enabled"] = enabled.ToString() }).Build();
        DemoInitializer.Initialize(DatabasePath, new HostingEnvironment { EnvironmentName = environment }, configuration, new AccountRepository(DatabasePath));
    }

    private IReadOnlyList<string> Tables(string pattern)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE $pattern;";
        command.Parameters.AddWithValue("$pattern", pattern);
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read()) names.Add(reader.GetString(0));
        return names;
    }

    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }
}
