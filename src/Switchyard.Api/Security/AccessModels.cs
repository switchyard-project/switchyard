using System.ComponentModel.DataAnnotations;

namespace Switchyard.Api.Security;

public sealed record UserAccount(long Id, string Email, string Name, string Role, int Version, bool Active);
public sealed record UserView(long Id, string Email, string Name, string Role, bool Active, IReadOnlyList<long> WarehouseIds);
public sealed class LoginRequest
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; init; } = "";
    [Required, StringLength(128)] public string Password { get; init; } = "";
}
public sealed class SaveUserRequest
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; init; } = "";
    [Required, StringLength(60)] public string Name { get; init; } = "";
    [Required, RegularExpression("^(admin|manager|employee)$")] public string Role { get; init; } = "employee";
    [StringLength(128, MinimumLength = 12)] public string? Password { get; init; }
    public bool Active { get; init; } = true;
    public long[] WarehouseIds { get; init; } = [];
}
