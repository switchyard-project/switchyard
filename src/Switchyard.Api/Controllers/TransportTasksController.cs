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

    public TransportTasksController(TransportTaskRepository tasks, RobotRepository robots, WarehouseRepository warehouses)
    {
        _tasks = tasks;
        _robots = robots;
        _warehouses = warehouses;
    }

    [HttpPost]
    public ActionResult<TransportTaskResponse> Create(CreateTransportTaskRequest request)
    {
        var warehouse = _warehouses.GetById(request.WarehouseId);
        if (warehouse is null) return NotFound();

        var pickup = request.PickupCell;
        var destination = request.DestinationCell;
        if ((pickup is null) != (destination is null)
            || (pickup is not null && !IsInside(pickup, warehouse))
            || (destination is not null && !IsInside(destination, warehouse)))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest,
                title: "Indica las dos celdas de la ruta dentro del almacén.");
        }

        var task = _tasks.Create(request);
        return task is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "La recogida o la entrega está sobre una estantería.")
            : CreatedAtAction(nameof(GetById), new { id = task.Id }, task);
    }

    [HttpGet("{id:long}")]
    public ActionResult<TransportTaskResponse> GetById(long id)
    {
        var task = _tasks.GetById(id);
        return task is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado la tarea.")
            : Ok(task);
    }

    [HttpGet]
    public ActionResult<IReadOnlyList<TransportTaskResponse>> GetAll(long warehouseId = 1)
    {
        if (_warehouses.GetById(warehouseId) is null) return NotFound();
        return Ok(_tasks.GetAll(warehouseId));
    }

    [HttpGet("/api/robots/{robotId}/tasks/assigned")]
    public ActionResult<TransportTaskResponse> GetAssignedTask(string robotId)
    {
        if (_robots.GetById(robotId) is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado el robot.");
        }

        var task = _tasks.GetAssignedTask(robotId);
        return task is null ? NoContent() : Ok(task);
    }

    [HttpPost("/api/robots/{robotId}/tasks/claim")]
    public ActionResult<TransportTaskResponse> Claim(string robotId)
    {
        if (_robots.GetById(robotId) is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado el robot.");
        }

        var task = _tasks.Claim(robotId);
        return task is null ? NoContent() : Ok(task);
    }

    [HttpPut("{id:long}/assignment")]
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

    private static bool IsInside(RobotPosition cell, WarehouseResponse warehouse) =>
        cell.Row >= 1 && cell.Row <= warehouse.Rows && cell.Column >= 1 && cell.Column <= warehouse.Columns;
}
