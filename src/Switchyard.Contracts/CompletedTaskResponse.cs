namespace Switchyard.Contracts;

public sealed record CompletedTaskResponse(long Id, string Status, string RobotId, string RobotName,
    string Pickup, string Destination, RobotPosition? PickupCell, RobotPosition? DestinationCell, string? CompletedAt);
