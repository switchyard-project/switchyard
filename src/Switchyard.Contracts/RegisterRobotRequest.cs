using System.ComponentModel.DataAnnotations;

namespace Switchyard.Contracts;

public sealed class RegisterRobotRequest : IValidatableObject
{
    [RegularExpression(@"\A[A-Z0-9][A-Z0-9_-]{0,31}\z",
        ErrorMessage = "Usa entre 1 y 32 caracteres: mayúsculas, números, guiones o guiones bajos. Empieza por una letra o un número.")]
    public string Id { get; init; } = string.Empty;
    [StringLength(60, MinimumLength = 1)]
    public string? Name { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Id) && string.IsNullOrWhiteSpace(Name))
            yield return new ValidationResult("Indica un nombre para el robot.", [nameof(Name)]);
        if (Name is not null && string.IsNullOrWhiteSpace(Name))
            yield return new ValidationResult("El nombre no puede estar vacío.", [nameof(Name)]);
    }

    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; } = 1;
}
