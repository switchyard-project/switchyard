namespace Switchyard.Contracts;

public sealed record RobotRouteResponse(string RobotId, IReadOnlyList<RobotPosition> Cells);

public sealed record WarehouseActivityResponse(
    IReadOnlyList<ZoneResponse> Zones,
    IReadOnlyList<RobotResponse> Robots,
    IReadOnlyList<TransportTaskResponse> Tasks,
    IReadOnlyList<RobotRouteResponse> Routes,
    bool Parallel,
    double CalculationMilliseconds,
    WarehouseResponse Warehouse);
