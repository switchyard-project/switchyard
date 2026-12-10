using System.ComponentModel.DataAnnotations;

namespace Switchyard.Contracts;

public sealed record RenameRobotRequest([Required, StringLength(60)] string Name);
