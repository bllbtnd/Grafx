namespace Grafx.Core.Models;

public sealed record ConflictChunk(
    int Index,
    IReadOnlyList<string> OursLines,
    IReadOnlyList<string> TheirsLines
);

public sealed record ConflictFile(
    string Path,
    IReadOnlyList<ConflictChunk> Chunks,
    bool IsResolved
);
