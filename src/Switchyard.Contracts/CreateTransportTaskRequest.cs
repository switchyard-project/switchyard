using System.ComponentModel.DataAnnotations;

namespace Switchyard.Contracts;

public class CreateTransportTaskRequest
{
    [Required]
    [StringLength(60)]
    public string Pickup { get; init; } = string.Empty;

    [Required]
    [StringLength(60)]
    public string Destination { get; init; } = string.Empty;
    public RobotPosition? PickupCell { get; init; }
    public RobotPosition? DestinationCell { get; init; }

    [Range(1, long.MaxValue)]
    public long WarehouseId { get; init; } = 1;
}

public sealed class CreateTaskOrderRequest : CreateTransportTaskRequest
{
    [MinLength(1), RegularExpression("^[A-Z0-9][A-Z0-9_-]{0,31}$")]
    public string? ManualRobotId { get; init; }
}
