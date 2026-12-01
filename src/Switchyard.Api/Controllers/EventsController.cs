using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Data;

namespace Switchyard.Api.Controllers;

[ApiController, Route("api/warehouses/{id:long}/events")]
public sealed class EventsController(EventRepository events) : ControllerBase
{
    [HttpGet]
    public IActionResult Get(long id, long after = 0) => after < 0 ? BadRequest() : Ok(events.Get(id, after));
}
