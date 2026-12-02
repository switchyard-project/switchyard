using System.ComponentModel.DataAnnotations;

namespace Switchyard.Contracts;

public sealed class SetRobotControlModeRequest
{
    [Required, RegularExpression("^(manual|automatic)$")]
    public string ControlMode { get; init; } = "";
}
