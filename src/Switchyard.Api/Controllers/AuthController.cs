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
    public IActionResult Csrf() => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous, EnableRateLimiting("login"), HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = accounts.Verify(request.Email, request.Password);
        if (user is null) return Problem(statusCode: 401, title: "Correo o contraseña incorrectos.");
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role), new Claim("version", user.Version.ToString())
        ], "Cookies");
        await HttpContext.SignInAsync("Cookies", new ClaimsPrincipal(identity));
        return Ok(accounts.View(user));
    }

    [HttpGet("me")]
    public IActionResult Me() => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
        && accounts.Get(id) is { } user ? Ok(accounts.View(user)) : Unauthorized();

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        if (long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) accounts.RevokeSessions(id);
        await HttpContext.SignOutAsync("Cookies");
        return NoContent();
    }
}
