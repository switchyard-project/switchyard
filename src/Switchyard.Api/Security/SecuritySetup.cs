using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Switchyard.Api.Security;

public static class SecuritySetup
{
    public static void AddAccessControl(this WebApplicationBuilder builder)
    {
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        });
        builder.Services.AddAuthentication("Switchyard")
            .AddPolicyScheme("Switchyard", null, options => options.ForwardDefaultSelector = context =>
                context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? "Robot" : "Cookies")
            .AddScheme<AuthenticationSchemeOptions, RobotAuthenticationHandler>("Robot", null)
            .AddCookie("Cookies", options =>
            {
                options.Cookie.Name = "switchyard.session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = false;
                options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
                options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
                options.Events.OnValidatePrincipal = context =>
                {
                    var accounts = context.HttpContext.RequestServices.GetRequiredService<AccountRepository>();
                    var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var user = long.TryParse(id, out var value) ? accounts.Get(value) : null;
                    if (user is not { Active: true } || user.Version.ToString() != context.Principal?.FindFirstValue("version"))
                        context.RejectPrincipal();
                    else
                        // Refresh authorization from storage without extending the original session expiry.
                        context.ReplacePrincipal(UserIdentity.Create(user));
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
                { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        builder.Services.AddScoped<AccessFilter>();
    }

    public static void UseTransportSecurity(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var remote = context.Connection.RemoteIpAddress;
            var loopbackPeer = remote is not null && IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);
            var loopbackHost = Uri.TryCreate($"http://{context.Request.Host}/", UriKind.Absolute, out var host) && host.IsLoopback;
            if (!context.Request.IsHttps && !(app.Environment.IsDevelopment() && loopbackPeer && loopbackHost))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new { title = "El acceso por red requiere HTTPS. Usa la dirección segura del servidor." });
                return;
            }
            await next();
        });
    }

    public static void UseAccessControl(this WebApplication app)
    {
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.Headers.CacheControl = "no-store";
                var write = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method);
                if (write && context.User.Identity?.AuthenticationType != "Robot")
                {
                    if (context.User.Identity?.IsAuthenticated != true && context.Request.Path != "/api/auth/login")
                    { context.Response.StatusCode = 401; return; }
                    try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
                    catch (AntiforgeryValidationException)
                    {
                        context.Response.StatusCode = 400;
                        await context.Response.WriteAsJsonAsync(new { title = "La sesión del formulario ha cambiado. Recarga la página." });
                        return;
                    }
                }
            }
            await next();
        });
    }
}
