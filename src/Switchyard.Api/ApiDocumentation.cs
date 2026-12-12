using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Switchyard.Api.Security;

namespace Switchyard.Api;

internal static class ApiDocumentation
{
    public static void AddApiDocumentation(this IServiceCollection services) => services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Switchyard API",
            Version = "v1",
            Description = "Abre una operación y pulsa **Try it out**. Para usar tu cuenta, ejecuta POST /api/auth/login " +
                "o inicia sesión en el panel del mismo servidor. El navegador envía la cookie y prepara el token " +
                "antifalsificación de cada escritura. Para probar un robot, introduce su credencial en **Authorize → Robot**."
        });
        options.AddSecurityDefinition("Session", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = "switchyard.session",
            Description = "Cookie HttpOnly que el navegador recibe al iniciar sesión y envía automáticamente."
        });
        options.AddSecurityDefinition("Robot", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            Description = "Credencial del propio robot. Introduce solo el token."
        });
        options.OperationFilter<OperationAccess>();
    });

    public static void UseApiDocumentation(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.DocumentTitle = "Switchyard API · Swagger";
            options.SwaggerEndpoint("v1/swagger.json", "Switchyard API v1");
            options.UseRequestInterceptor("""
                function (request) {
                    const url = new URL(request.url, location.href);
                    if (url.origin !== location.origin || !url.pathname.startsWith("/api/") ||
                        ["GET", "HEAD"].includes(request.method.toUpperCase()) || request.headers.Authorization)
                        return request;
                    return fetch("/api/auth/csrf", { cache: "no-store" }).then(async response => {
                        if (!response.ok) throw new Error("No se pudo obtener el token antifalsificación.");
                        request.headers["X-CSRF-TOKEN"] = (await response.json()).token;
                        return request;
                    });
                }
                """);
        });
    }

    private sealed class OperationAccess : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var action = (ControllerActionDescriptor)context.ApiDescription.ActionDescriptor;
            if (!HttpMethods.IsGet(context.ApiDescription.HttpMethod!))
            {
                operation.Description = "Las peticiones con sesión humana, incluido el login, necesitan la cabecera " +
                    "`X-CSRF-TOKEN` con el token de GET /api/auth/csrf. Swagger UI lo obtiene al ejecutar la operación.";
                operation.Responses!.TryAdd("400", new OpenApiResponse { Description = "Entrada o token antifalsificación inválidos." });
            }
            if (action.ControllerName == "TransportTasks" && action.ActionName == "Create")
                operation.Description += " Omite manualRobotId o envía null para crear una tarea pendiente. " +
                    "Un administrador o gestor autorizado puede indicar el ID de un robot manual libre del almacén. " +
                    "La tarea y la asignación se confirman juntas. Un conflicto devuelve 409 y descarta el alta.";
            if (action.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

            operation.Security = [new() { [new("Session", context.Document)] = [] }];
            if (AccessFilter.AllowsRobot(action.ControllerName, action.ActionName))
                operation.Security.Add(new() { [new("Robot", context.Document)] = [] });
            operation.Responses!.TryAdd("401", new OpenApiResponse { Description = "Se necesita una identidad válida." });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Sin permiso sobre esta operación o recurso." });
        }
    }
}
