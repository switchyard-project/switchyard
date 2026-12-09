using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Switchyard.Api.Security;

namespace Switchyard.Api.Controllers;

[ApiController, Route("api/auth")]
public sealed class AuthController(AccountRepository accounts, IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous, HttpGet("csrf")]
    public ActionResult<TokenResponse> Csrf() => Ok(new TokenResponse(antiforgery.GetAndStoreTokens(HttpContext).RequestToken));

    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("login")]
    [ProducesResponseType<UserView>(200), ProducesResponseType(400), ProducesResponseType(401), ProducesResponseType(429)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = accounts.Verify(request.Email, request.Password);
        if (user is null) return Problem(statusCode: 401, title: "Correo o contraseña incorrectos.");
        await HttpContext.SignInAsync("Cookies", UserIdentity.Create(user));
        return Ok(accounts.View(user));
    }

    [HttpGet("me")]
    public ActionResult<UserView> Me() => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        && accounts.Get(id) is { } user ? Ok(accounts.View(user)) : Unauthorized();

    [HttpPost("logout")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Logout()
    {
        if (long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) accounts.RevokeSessions(id);
        await HttpContext.SignOutAsync("Cookies");
        return NoContent();
    }
}
