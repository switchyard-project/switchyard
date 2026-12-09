using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Switchyard.Api.Security;

namespace Switchyard.Api.Controllers;

[ApiController, Route("api/users")]
public sealed class UsersController(AccountRepository accounts) : ControllerBase
{
    [HttpGet] public ActionResult<IReadOnlyList<UserView>> List() => Ok(accounts.List());

    [HttpPost, ProducesResponseType<UserView>(200), ProducesResponseType(409)]
    public IActionResult Create(SaveUserRequest request) => Save(null, request);

    [HttpPut("{id:long}"), ProducesResponseType<UserView>(200), ProducesResponseType(409)]
    public IActionResult Update(long id, SaveUserRequest request) => Save(id, request);

    private IActionResult Save(long? id, SaveUserRequest request)
    {
        if (id?.ToString() == User.FindFirstValue(ClaimTypes.NameIdentifier) && (request.Role != "admin" || !request.Active))
            return Problem(statusCode: 409, title: "No puedes retirar tu propio acceso de administrador.");
        var savedId = accounts.Save(id, request);
        return savedId is long value && accounts.Get(value) is { } user ? Ok(accounts.View(user))
            : Problem(statusCode: 409, title: "Revisa el correo, los almacenes y la contraseña inicial (mínimo 12 caracteres).");
    }
}
