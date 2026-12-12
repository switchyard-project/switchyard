using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public sealed class TransportTasksController : ControllerBase
{
    private readonly WarehouseRepository _warehouses;
    private readonly TransportTaskRepository _tasks;
    private readonly RobotRepository _robots;
    private readonly EventRepository _events;

    public TransportTasksController(TransportTaskRepository tasks, RobotRepository robots, WarehouseRepository warehouses, EventRepository events)
    {
        _tasks = tasks;
        _events = events;
        _robots = robots;
        _warehouses = warehouses;
    }

    [HttpPost]
    [ProducesResponseType<TransportTaskResponse>(201), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<TransportTaskResponse> Create(CreateTaskOrderRequest request)
    {
        var warehouse = _warehouses.GetById(request.WarehouseId);
        if (warehouse is null) return NotFound();

        if (!HasValidRoute(request, warehouse))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Indica las dos celdas de la ruta dentro del almacén.");
        }

        var task = _tasks.Create(request, request.ManualRobotId);
        return task is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: request.ManualRobotId is null
                ? "El almacén ha cambiado o alguna celda de la tarea queda fuera del plano o sobre una estantería."
                : "No se creó la tarea. Revisa las celdas y elige un robot manual libre de este almacén.")
            : CreatedAtAction(nameof(GetById), new { id = task.Id }, task);
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<TransportTaskResponse> Update(long id, CreateTransportTaskRequest request)
    {
        var warehouse = _warehouses.GetById(request.WarehouseId);
        if (warehouse is null || _tasks.GetById(id) is null) return NotFound();
        if (!HasValidRoute(request, warehouse))
            return Problem(statusCode: 400, title: "Indica las dos celdas dentro del almacén.");
        var task = _tasks.Update(id, request);
        return task is null ? Problem(statusCode: 409,
            title: "Solo se pueden editar tareas pendientes, en su almacén y sin cubrir estanterías.") : Ok(task);
    }

    [HttpDelete("{id:long}")]
    [ProducesResponseType(204), ProducesResponseType(409)]
    public IActionResult Delete(long id) => _tasks.Delete(id) ? NoContent() : Problem(statusCode: 409,
        title: "La tarea no existe o ya ha sido asignada. Actualiza la lista.");

    [HttpGet("{id:long}")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(404)]
    public ActionResult<TransportTaskResponse> GetById(long id)
    {
        var task = _tasks.GetById(id);
        return task is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado la tarea.")
            : Ok(task);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TransportTaskResponse>>(200), ProducesResponseType(404)]
    public ActionResult<IReadOnlyList<TransportTaskResponse>> GetAll(long warehouseId = 1)
    {
        if (_warehouses.GetById(warehouseId) is null) return NotFound();
        return Ok(_tasks.GetAll(warehouseId));
    }

    [HttpGet("/api/robots/{robotId}/tasks/assigned")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(204), ProducesResponseType(404)]
    public ActionResult<TransportTaskResponse> GetAssignedTask(string robotId)
    {
        if (_robots.GetById(robotId) is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado el robot.");
        }

        if (User.HasClaim("robot_id", robotId)) _events.Touch(robotId);
        var task = _tasks.GetAssignedTask(robotId);
        return task is null ? NoContent() : Ok(task);
    }

    [HttpPost("/api/robots/{robotId}/tasks/claim")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(204), ProducesResponseType(404)]
    public ActionResult<TransportTaskResponse> Claim(string robotId)
    {
        if (_robots.GetById(robotId) is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado el robot.");
        }

        var isRobot = User.HasClaim("robot_id", robotId);
        if (isRobot) _events.Touch(robotId);
        var task = _tasks.Claim(robotId, useShortestPath: isRobot);
        return task is null ? NoContent() : Ok(task);
    }

    [HttpPut("{id:long}/assignment")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<TransportTaskResponse> Assign(long id, AssignTransportTaskRequest request)
    {
        if (_tasks.GetById(id) is null || _robots.GetById(request.RobotId) is null)
            return Problem(statusCode: 404, title: "No se ha encontrado la tarea o el robot.");

        var task = _tasks.Assign(id, request.RobotId);
        return task is not null ? Ok(task) : Problem(statusCode: 409,
            title: "No se puede asignar la tarea.",
            detail: "Deben pertenecer al mismo almacén, la tarea debe estar pendiente y el robot libre. Una asignación idéntica se puede repetir mientras siga activa.");
    }

    [HttpPut("/api/robots/{robotId}/tasks/{id:long}/completion")]
    [ProducesResponseType<TransportTaskResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<TransportTaskResponse> Complete(string robotId, long id)
    {
        var task = _tasks.Complete(id, robotId);
        if (task is not null)
        {
            return Ok(task);
        }

        if (_tasks.GetById(id) is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado la tarea.");
        }

        return Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "La tarea requiere su robot asignado y, si tiene ruta, haber llegado al destino.");
    }

    private static bool HasValidRoute(CreateTransportTaskRequest request, WarehouseResponse warehouse)
    {
        if (request.PickupCell is null && request.DestinationCell is null) return true;
        if (request.PickupCell is null || request.DestinationCell is null) return false;

        return IsInside(request.PickupCell, warehouse) && IsInside(request.DestinationCell, warehouse);
    }

    private static bool IsInside(RobotPosition cell, WarehouseResponse warehouse) =>
        cell.Row >= 1 && cell.Row <= warehouse.Rows && cell.Column >= 1 && cell.Column <= warehouse.Columns;
}
