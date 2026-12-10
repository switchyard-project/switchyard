namespace Switchyard.Contracts;

public sealed record RobotResponse(
    string Id, DateTimeOffset RegisteredAt, long WarehouseId = 1, RobotPosition? Position = null, string? Name = null,
    string ControlMode = RobotControlMode.Automatic, bool IsConnected = false,
    string ClientKind = "external", bool ConnectionEnabled = true,
    string? ConnectionState = null, bool LocalProcessRunning = false, bool LocalControlAvailable = false,
    bool HasCredential = false, long? AssignedTaskId = null);
