using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api.Controllers;

[ApiController]
[Route("api/robots")]
public sealed class RobotsController : ControllerBase
{
    private readonly WarehouseRepository _warehouses;
    private readonly RobotRepository _robots;
    private readonly TaskMovementRepository _movement;

    public RobotsController(RobotRepository robots, WarehouseRepository warehouses, TaskMovementRepository movement)
    {
        _robots = robots;
        _warehouses = warehouses;
        _movement = movement;
    }

    [HttpPost]
    [ProducesResponseType<RobotResponse>(201), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<RobotResponse> Register(RegisterRobotRequest request, [FromServices] LocalRobotFleet fleet)
    {
        if (_warehouses.GetById(request.WarehouseId) is null) return NotFound();
        var id = request.Name is null ? request.Id : Guid.NewGuid().ToString("N").ToUpperInvariant();
        var robot = new RobotResponse(id, DateTimeOffset.UtcNow, request.WarehouseId, Name: request.Name?.Trim() ?? id);
        if (!_robots.TryAdd(robot))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "El identificador ya se ha utilizado o el almacén ha dejado de existir.",
                detail: "Actualiza el almacén antes de repetir el registro.");
        }

        return CreatedAtAction(nameof(GetById), new { id = robot.Id }, fleet.Describe(robot));
    }

    [HttpPut("{id}")]
    [ProducesResponseType(204), ProducesResponseType(400), ProducesResponseType(403), ProducesResponseType(404)]
    public IActionResult Rename(string id, RenameRobotRequest request) =>
        _robots.Rename(id, request.Name) ? NoContent() : NotFound();

    [HttpDelete("{id}")]
    [ProducesResponseType(204), ProducesResponseType(403), ProducesResponseType(409)]
    public IActionResult Delete(string id, [FromServices] LocalRobotFleet fleet) =>
        fleet.DeleteRobot(id) is { } error ? Problem(statusCode: 409, title: error) : NoContent();

    [HttpPut("{id}/control-mode")]
    [ProducesResponseType<RobotResponse>(200), ProducesResponseType(404)]
    public ActionResult<RobotResponse> SetControlMode(string id, SetRobotControlModeRequest request, [FromServices] LocalRobotFleet fleet)
    {
        if (!_robots.SetControlMode(id, request.ControlMode)) return NotFound();
        return GetById(id, fleet);
    }

    [HttpPost("{id}/connection")]
    [ProducesResponseType<MessageResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult Connect(string id, [FromServices] LocalRobotFleet fleet)
    {
        if (_robots.GetById(id) is null) return NotFound();
        var error = fleet.StartRobot(id);
        return error is null ? Ok(new MessageResponse("Cliente iniciado. Esperando comunicación del robot."))
            : Problem(statusCode: 409, title: error);
    }

    [HttpDelete("{id}/connection")]
    [ProducesResponseType<MessageResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult Disconnect(string id, [FromServices] LocalRobotFleet fleet)
    {
        if (_robots.GetById(id) is not { } robot) return NotFound();
        var error = fleet.StopRobot(id);
        return error is null ? Ok(new MessageResponse(robot.ClientKind == "local"
            ? "Cliente local detenido. La tarea y la posición se conservan."
            : "Acceso del cliente externo revocado. Su proceso se gestiona en el otro equipo."))
            : Problem(statusCode: 409, title: error);
    }

    [HttpPost("{id}/restart")]
    [ProducesResponseType<MessageResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult Restart(string id, [FromServices] LocalRobotFleet fleet)
    {
        if (_robots.GetById(id) is null) return NotFound();
        var error = fleet.RestartRobot(id);
        return error is null ? Ok(new MessageResponse("Cliente reiniciado. Esperando comunicación; su tarea se conserva."))
            : Problem(statusCode: 409, title: error);
    }

    [HttpDelete("{id}/credential")]
    [ProducesResponseType<MessageResponse>(200), ProducesResponseType(403), ProducesResponseType(409)]
    public IActionResult RevokeCredential(string id, [FromServices] LocalRobotFleet fleet) =>
        fleet.RevokeExternalCredential(id) is { } error ? Problem(statusCode: 409, title: error)
            : Ok(new MessageResponse("Credencial revocada. El cliente externo ha perdido el acceso."));

    [HttpPost("{id}/credential")]
    [ProducesResponseType<TokenResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult CreateCredential(string id, [FromServices] LocalRobotFleet fleet)
    {
        if (_robots.GetById(id) is null) return NotFound();
        var (token, error) = fleet.CreateExternalCredential(id);
        return error is null ? Ok(new TokenResponse(token)) : Problem(statusCode: 409, title: error);
    }

    [HttpGet("{id}")]
    [ProducesResponseType<RobotResponse>(200), ProducesResponseType(404)]
    public ActionResult<RobotResponse> GetById(string id, [FromServices] LocalRobotFleet fleet)
    {
        var robot = _robots.GetById(id);
        if (robot is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "No se ha encontrado el robot.");
        }

        return Ok(fleet.Describe(robot));
    }

    [HttpPut("{id}/position")]
    [ProducesResponseType<RobotPosition>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<RobotPosition> SetPosition(string id, RobotPosition position, [FromServices] LocalRobotFleet fleet)
    {
        var robot = _robots.GetById(id);
        if (robot is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No se ha encontrado el robot.");
        }

        var warehouse = _warehouses.GetById(robot.WarehouseId);
        if (warehouse is null)
        {
            return NotFound();
        }

        if (position.Row < 1 || position.Row > warehouse.Rows
            || position.Column < 1 || position.Column > warehouse.Columns)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "La posición debe quedar dentro del almacén.");
        }

        return fleet.TryPlaceRobot(id, position)
            ? Ok(position)
            : Problem(statusCode: StatusCodes.Status409Conflict, title: "La celda está ocupada o el robot está conectado. Solo se recolocan robots desconectados.");
    }

    [HttpPut("{id}/charging-step")]
    [ProducesResponseType<RobotPosition>(200), ProducesResponseType(204), ProducesResponseType(404)]
    public ActionResult<RobotPosition> MoveTowardsCharging(string id, RobotPosition expectedPosition)
    {
        if (_robots.GetById(id) is null) return NotFound();
        if (expectedPosition.Row < 1 || expectedPosition.Column < 1) return BadRequest();

        var next = _movement.AdvanceTowardsCharging(id, expectedPosition);
        return next is null ? NoContent() : Ok(next);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RobotResponse>>(200), ProducesResponseType(404)]
    public ActionResult<IReadOnlyList<RobotResponse>> GetAll([FromServices] LocalRobotFleet fleet, long warehouseId = 1)
    {
        if (_warehouses.GetById(warehouseId) is null) return NotFound();
        return Ok(_robots.GetAll(warehouseId).Select(fleet.Describe).ToList());
    }
}
