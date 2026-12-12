using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api.Controllers;

[ApiController]
[Route("api/warehouses")]
public sealed class WarehousesController(WarehouseRepository warehouses, WarehouseActivityRepository activity) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<WarehouseResponse>> GetAll() => Ok(warehouses.GetAll());

    [HttpGet("{id:long}")]
    [ProducesResponseType<WarehouseResponse>(200), ProducesResponseType(404)]
    public ActionResult<WarehouseResponse> GetById(long id) =>
        warehouses.GetById(id) is { } warehouse ? Ok(warehouse) : NotFound();

    [HttpGet("{id:long}/activity")]
    [ProducesResponseType<WarehouseActivityResponse>(200), ProducesResponseType(404)]
    public ActionResult<WarehouseActivityResponse> GetActivity(long id, bool parallel = true) =>
        activity.Get(id, parallel) is { } snapshot ? Ok(snapshot) : NotFound();

    [HttpPost("{id:long}/connections")]
    [ProducesResponseType<MessageResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult ConnectRobots(long id, [FromServices] LocalRobotFleet fleet)
    {
        if (warehouses.GetById(id) is null) return NotFound();
        var errors = fleet.StartWarehouse(id);
        return errors.Count == 0 ? Ok(new MessageResponse("Conexiones solicitadas. Consulta el estado de cada robot."))
            : Problem(statusCode: 409, title: $"Algunos robots no se pudieron conectar. {string.Join(" ", errors)}");
    }

    [HttpPost]
    [ProducesResponseType<WarehouseResponse>(201), ProducesResponseType(409)]
    public ActionResult<WarehouseResponse> Create(CreateWarehouseRequest request)
    {
        var warehouse = warehouses.Create(request);
        return warehouse is null
            ? Problem(statusCode: 409, title: "Ya existe un almacén con ese nombre.")
            : CreatedAtAction(nameof(GetById), new { id = warehouse.Id }, warehouse);
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType(204), ProducesResponseType(400), ProducesResponseType(403), ProducesResponseType(409)]
    public IActionResult Update(long id, CreateWarehouseRequest request) =>
        warehouses.Update(id, request) is { } error ? Problem(statusCode: 409, title: error) : NoContent();

    [HttpDelete("{id:long}")]
    [ProducesResponseType(204), ProducesResponseType(403), ProducesResponseType(409)]
    public IActionResult Delete(long id) =>
        warehouses.Delete(id) is { } error ? Problem(statusCode: 409, title: error) : NoContent();

    [HttpGet("{id:long}/history")]
    [ProducesResponseType<IReadOnlyList<CompletedTaskResponse>>(200), ProducesResponseType(403), ProducesResponseType(404)]
    public ActionResult<IReadOnlyList<CompletedTaskResponse>> GetHistory(long id, [FromServices] TransportTaskRepository tasks) =>
        warehouses.GetById(id) is null ? NotFound() : Ok(tasks.GetHistory(id));

    [HttpGet("{id:long}/zones")]
    [ProducesResponseType<IReadOnlyList<ZoneResponse>>(200), ProducesResponseType(404)]
    public ActionResult<IReadOnlyList<ZoneResponse>> GetZones(long id) =>
        warehouses.GetById(id) is null ? NotFound() : Ok(warehouses.GetZones(id));

    [HttpPost("{id:long}/zones")]
    [ProducesResponseType<ZoneResponse>(201), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<ZoneResponse> CreateZone(long id, CreateZoneRequest request)
    {
        var warehouse = warehouses.GetById(id);
        if (warehouse is null) return NotFound();
        if (request.StartRow + request.Rows - 1 > warehouse.Rows
            || request.StartColumn + request.Columns - 1 > warehouse.Columns)
            return Problem(statusCode: 400, title: "La zona debe quedar dentro del almacén.");

        var zone = warehouses.CreateZone(id, request);
        return zone is null
            ? Problem(statusCode: 409, title: "El nombre ya existe, la zona se solapa con otra o la estantería cubriría un robot o una celda de una tarea activa.")
            : CreatedAtAction(nameof(GetZones), new { id }, zone);
    }
    [HttpPut("{id:long}/zones/{zoneId:long}")]
    [ProducesResponseType<ZoneResponse>(200), ProducesResponseType(409)]
    public ActionResult<ZoneResponse> UpdateZone(long id, long zoneId, CreateZoneRequest request)
    {
        var zone = warehouses.UpdateZone(id, zoneId, request);
        return zone is null ? Problem(statusCode: 409,
            title: "Revisa límites, nombre, solapamientos, robots y tareas activas.") : Ok(zone);
    }

    [HttpDelete("{id:long}/zones/{zoneId:long}")]
    [ProducesResponseType(204), ProducesResponseType(409)]
    public IActionResult DeleteZone(long id, long zoneId) => warehouses.DeleteZone(id, zoneId)
        ? NoContent() : Problem(statusCode: 409, title: "La zona no existe o tiene puntos de tareas pendientes.");

}
