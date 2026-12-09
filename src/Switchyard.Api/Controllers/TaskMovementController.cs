using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Data;
using Switchyard.Contracts;

namespace Switchyard.Api.Controllers;

[ApiController]
[Route("api/robots/{robotId}/tasks/{taskId:long}/steps")]
public sealed class TaskMovementController(TaskMovementRepository movement, EventRepository events) : ControllerBase
{
    [HttpPut("{step:long}")]
    [ProducesResponseType<RobotStepResponse>(200), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<RobotStepResponse> Advance(string robotId, long taskId, long step)
    {
        if (step <= 0) return BadRequest();

        var result = movement.Advance(robotId, taskId, step);
        if (result is null) return NotFound();
        if (result.Status == RobotStepResponse.OutOfOrder)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Consulta el último paso antes de avanzar.");

        if (User.HasClaim("robot_id", robotId)) events.Signal(robotId, result.Status is RobotStepResponse.Blocked or RobotStepResponse.Unplaced ? result.Status : "online", taskId);
        return Ok(result);
    }
}
