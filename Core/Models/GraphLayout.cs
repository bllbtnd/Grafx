namespace Grafx.Core.Models;

public sealed record GraphLayout(
    IReadOnlyList<CommitNode> Commits,
    IReadOnlyList<GraphEdge> Edges,
    int LaneCount
);
