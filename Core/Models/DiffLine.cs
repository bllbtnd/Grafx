namespace Grafx.Core.Models;

public enum DiffLineType { Context, Addition, Deletion, Header }

public sealed record DiffLine(
    DiffLineType Type,
    string Content,
    int? OldLineNumber,
    int? NewLineNumber
);

public sealed record DiffHunk(
    string Header,
    IReadOnlyList<DiffLine> Lines
);

public sealed record FileDiff(
    string OldPath,
    string NewPath,
    bool IsBinary,
    bool IsNew,
    bool IsDeleted,
    bool IsRenamed,
    IReadOnlyList<DiffHunk> Hunks
);
