namespace Grafx.Core.Models;

public sealed record GraphEdge(
    int FromRow,
    int FromLane,
    int ToRow,
    int ToLane,
    int ColorIndex
);
