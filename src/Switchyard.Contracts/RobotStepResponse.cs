namespace Switchyard.Contracts;

public sealed record RobotStepResponse(string Status, RobotPosition? Position, bool PickedUp)
{
    public const string Moving = "moving";
    public const string Blocked = "blocked";
    public const string Unplaced = "unplaced";
    public const string Completed = "completed";
    public const string OutOfOrder = "out-of-order";
}
