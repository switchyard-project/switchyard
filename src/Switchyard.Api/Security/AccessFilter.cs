using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api.Security;

// Resource checks run after model binding, so a client cannot bypass them by changing a URL or body.
public sealed class AccessFilter(AccountRepository accounts, RobotRepository robots, TransportTaskRepository tasks)
    : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) { await next(); return; }
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true) { context.Result = new UnauthorizedResult(); return; }
        var controller = context.RouteData.Values["controller"]?.ToString();
        var action = context.RouteData.Values["action"]?.ToString();
        var machineId = user.FindFirstValue("robot_id");
        if (machineId is not null)
        {
            context.ActionArguments.TryGetValue("robotId", out var robotArgument);
            context.ActionArguments.TryGetValue("id", out var idArgument);
            var routeRobot = robotArgument as string ?? (controller == "Robots" ? idArgument as string : null);
            var allowed = AllowsRobot(controller, action);
            context.ActionArguments.TryGetValue("taskId", out var taskArgument);
            var requestedTask = taskArgument as long? ?? (controller == "TransportTasks" ? idArgument as long? : null);
            if (requestedTask is long taskId && tasks.GetById(taskId)?.RobotId != machineId) allowed = false;
            if (!allowed || routeRobot != machineId) { context.Result = new ForbidResult(); return; }
            await next(); return;
        }
        if (user.IsInRole("admin")) { await next(); return; }
        if (controller == "Auth") { await next(); return; }
        if (context.ActionArguments.Values.OfType<CreateTaskOrderRequest>().Any(task => task.ManualRobotId is not null)
            && !user.IsInRole("manager"))
        { context.Result = new ForbidResult(); return; }
        if (controller == "Users" || (controller == "Warehouses" && action is "Create" or "Update" or "Delete"))
        { context.Result = new ForbidResult(); return; }
        if (!long.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        { context.Result = new ForbidResult(); return; }
        var authorized = accounts.Warehouses(userId);
        if (controller == "Warehouses" && action == "GetAll")
        {
            var executed = await next();
            if (executed.Result is OkObjectResult { Value: IReadOnlyList<WarehouseResponse> warehouses } result)
                result.Value = warehouses.Where(warehouse => authorized.Contains(warehouse.Id)).ToList();
            return;
        }
        var ids = new List<long>();
        foreach (var argument in context.ActionArguments)
        {
            if (argument.Value is CreateTransportTaskRequest task) ids.Add(task.WarehouseId);
            if (argument.Value is RegisterRobotRequest robot) ids.Add(robot.WarehouseId);
            if (argument.Key == "warehouseId" && argument.Value is long warehouseId) ids.Add(warehouseId);
            if (argument.Key == "id" && controller is "Warehouses" or "Events" && argument.Value is long id) ids.Add(id);
            if (argument.Key is "id" or "taskId" && controller is "TransportTasks" or "TaskMovement" && argument.Value is long taskId)
                ids.Add(tasks.GetById(taskId)?.WarehouseId ?? -1);
            if ((argument.Key == "robotId" || argument.Key == "id" && controller == "Robots") && argument.Value is string robotId)
                ids.Add(robots.GetById(robotId)?.WarehouseId ?? -1);
            if (argument.Value is AssignTransportTaskRequest assignment) ids.Add(robots.GetById(assignment.RobotId)?.WarehouseId ?? -1);
        }
        var read = HttpMethods.IsGet(context.HttpContext.Request.Method);
        var canWrite = user.IsInRole("manager") || user.IsInRole("employee") && controller == "TransportTasks" && action == "Create";
        if (ids.Count == 0 || ids.Any(id => !authorized.Contains(id)) || !read && !canWrite)
        { context.Result = new ForbidResult(); return; }
        await next();
    }

    internal static bool AllowsRobot(string? controller, string? action) => controller switch
    {
        "Robots" => action is "GetById" or "MoveTowardsCharging",
        "TransportTasks" => action is "GetAssignedTask" or "Claim" or "Complete",
        "TaskMovement" => action == "Advance",
        _ => false
    };
}
