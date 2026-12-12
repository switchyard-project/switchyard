using Switchyard.Contracts;

namespace Switchyard.Api.Data;

internal static class GridPath
{
    private static readonly (int Row, int Column)[] Directions = [(-1, 0), (0, 1), (1, 0), (0, -1)];

    public static RobotPosition? FindNext(RobotPosition start, RobotPosition target, bool[,] blocked)
    {
        if (blocked[target.Row, target.Column]) return null;
        return FindNext(start, blocked, position => position == target);
    }

    public static RobotPosition? FindNext(RobotPosition start, bool[,] blocked, Func<RobotPosition, bool> isTarget) =>
        Search(start, blocked, isTarget)?.Next;

    public static RobotPosition? FindNearest(RobotPosition start, bool[,] blocked, Func<RobotPosition, bool> isTarget) =>
        Search(start, blocked, isTarget)?.Target;

    public static IReadOnlyList<RobotPosition> FindPath(RobotPosition start, RobotPosition target, bool[,] blocked)
    {
        if (blocked[target.Row, target.Column]) return [];
        var previous = new Dictionary<RobotPosition, RobotPosition>();
        if (Search(start, blocked, position => position == target, previous) is null) return [];

        var path = new List<RobotPosition> { target };
        for (var cell = target; previous.TryGetValue(cell, out var parent); cell = parent)
        {
            path.Add(parent);
        }

        path.Reverse();
        return path;
    }

    private static (RobotPosition Target, RobotPosition Next)? Search(
        RobotPosition start, bool[,] blocked, Func<RobotPosition, bool> isTarget,
        Dictionary<RobotPosition, RobotPosition>? previous = null)
    {
        if (blocked[start.Row, start.Column]) return null;
        if (isTarget(start)) return (start, start);

        var visited = new HashSet<RobotPosition> { start };
        var queue = new Queue<(RobotPosition Cell, RobotPosition? First)>();
        queue.Enqueue((start, null));

        while (queue.TryDequeue(out var entry))
        {
            foreach (var direction in Directions)
            {
                var row = entry.Cell.Row + direction.Row;
                var column = entry.Cell.Column + direction.Column;
                if (row < 1 || row >= blocked.GetLength(0) || column < 1 || column >= blocked.GetLength(1)
                    || blocked[row, column])
                {
                    continue;
                }

                var next = new RobotPosition(row, column);
                if (!visited.Add(next)) continue;
                previous?.Add(next, entry.Cell);
                var first = entry.First ?? next;
                if (isTarget(next)) return (next, first);
                queue.Enqueue((next, first));
            }
        }

        return null;
    }
}
