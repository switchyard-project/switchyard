using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Demo;

namespace Switchyard.Api.Controllers;

[ApiController, Route("api/warehouses/{id:long}/demo")]
public sealed class DemoController(DemoFleet fleet) : ControllerBase
{
    [HttpGet]
    public IActionResult Status(long id) => Ok(new
    {
        enabled = fleet.Warehouse?.Id == id,
        running = fleet.Warehouse?.Id == id ? fleet.RunningCount : 0,
        error = fleet.Warehouse?.Id == id ? fleet.Error : null
    });

    [HttpPost]
    public IActionResult Start(long id)
    {
        if (fleet.Warehouse?.Id != id) return NotFound();
        return fleet.Start() ? Status(id) : Problem(statusCode: 409, title: fleet.Error);
    }
}
