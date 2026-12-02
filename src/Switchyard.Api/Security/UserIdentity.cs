using System.Security.Claims;

namespace Switchyard.Api.Security;

internal static class UserIdentity
{
    public static ClaimsPrincipal Create(UserAccount user) => new(new ClaimsIdentity([
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Name),
        new Claim(ClaimTypes.Role, user.Role),
        new Claim("version", user.Version.ToString())
    ], "Cookies"));
}
