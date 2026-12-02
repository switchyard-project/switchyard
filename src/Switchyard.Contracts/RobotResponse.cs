namespace Switchyard.Contracts;

public sealed record RobotResponse(
    string Id, DateTimeOffset RegisteredAt, long WarehouseId = 1, RobotPosition? Position = null, string? Name = null,
    string ControlMode = RobotControlMode.Automatic, bool IsConnected = false);
