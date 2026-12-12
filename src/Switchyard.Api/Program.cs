using Switchyard.Api;
using Switchyard.Api.Data;
using Switchyard.Api.Demo;
using Switchyard.Api.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddAccessControl();
builder.Services.AddControllers(options => options.Filters.AddService<AccessFilter>());
if (builder.Environment.IsDevelopment()) builder.Services.AddApiDocumentation();
builder.Services.AddSingleton(services => new AccountRepository(GetDatabasePath(services)));
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(services => new EventRepository(GetDatabasePath(services)));
builder.Services.AddHostedService<RobotMonitor>();
builder.Services.AddSingleton<LocalRobotFleet>();
builder.Services.AddHostedService(services => services.GetRequiredService<LocalRobotFleet>());
builder.Services.AddSingleton(services => new RobotRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new TransportTaskRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new TaskMovementRepository(GetDatabasePath(services)));

builder.Services.AddSingleton(services => new WarehouseRepository(GetDatabasePath(services)));
builder.Services.AddSingleton(services => new WarehouseActivityRepository(GetDatabasePath(services)));

var app = builder.Build();

DatabaseInitializer.Initialize(GetDatabasePath(app.Services));
var accounts = app.Services.GetRequiredService<AccountRepository>();
BootstrapAdministrator(accounts, app.Configuration);
DemoInitializer.Initialize(GetDatabasePath(app.Services), app.Environment, app.Configuration, accounts);
app.UseExceptionHandler();
app.UseTransportSecurity();
if (app.Environment.IsDevelopment()) app.UseApiDocumentation();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAccessControl();
app.MapControllers();
app.Run();

static void BootstrapAdministrator(AccountRepository accounts, IConfiguration configuration)
{
    var email = configuration["Bootstrap:AdminEmail"];
    var password = configuration["Bootstrap:AdminPassword"];
    if (accounts.List().Count != 0 || email is null && password is null) return;
    var administrator = new SaveUserRequest { Email = email ?? "", Password = password, Name = "Administrador", Role = "admin" };
    var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
    if (password is null || !System.ComponentModel.DataAnnotations.Validator.TryValidateObject(administrator,
        new System.ComponentModel.DataAnnotations.ValidationContext(administrator), errors, validateAllProperties: true))
        throw new InvalidOperationException("Revisa Bootstrap:AdminEmail y Bootstrap:AdminPassword: correo válido y contraseña de 12 a 128 caracteres.");
    if (accounts.Save(null, administrator) is null)
        throw new InvalidOperationException("No se pudo crear el administrador inicial. Revisa la configuración Bootstrap.");
}

static string GetDatabasePath(IServiceProvider services)
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var environment = services.GetRequiredService<IHostEnvironment>();
    var configuredPath = configuration["Database:Path"] ?? "data/switchyard.db";
    return Path.GetFullPath(configuredPath, environment.ContentRootPath);
}

// Permite arrancar esta misma aplicación desde las pruebas de integración.
public partial class Program;
