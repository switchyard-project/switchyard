using Switchyard.Api.Data;
using Switchyard.Api.Demo;
using Switchyard.Api.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddAccessControl();
builder.Services.AddControllers(options => options.Filters.AddService<AccessFilter>());
builder.Services.AddSingleton(services => new AccountRepository(GetDatabasePath(services)));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(services => new EventRepository(GetDatabasePath(services)));
builder.Services.AddHostedService<RobotMonitor>();
builder.Services.AddSingleton<DemoFleet>();
builder.Services.AddHostedService(services => services.GetRequiredService<DemoFleet>());
builder.Services.AddSingleton(services => new RobotRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new TransportTaskRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new TaskMovementRepository(GetDatabasePath(services)));

builder.Services.AddSingleton(services => new WarehouseRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new WarehouseActivityRepository(GetDatabasePath(services)));

var app = builder.Build();

DatabaseInitializer.Initialize(GetDatabasePath(app.Services));
app.Services.GetRequiredService<DemoFleet>().Warehouse = DemoInitializer.Initialize(GetDatabasePath(app.Services),
    app.Environment, app.Configuration, app.Services.GetRequiredService<AccountRepository>());
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAccessControl();
app.MapControllers();
app.Run();

static string GetDatabasePath(IServiceProvider services)
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var environment = services.GetRequiredService<IHostEnvironment>();
    var configuredPath = configuration["Database:Path"] ?? "data/switchyard.db";
    return Path.GetFullPath(configuredPath, environment.ContentRootPath);
}

// Permite arrancar esta misma aplicación desde las pruebas de integración.
public partial class Program;
