namespace Grafx.Core.Models;

public sealed record BranchInfo(
    string Name,
    string? RemoteName,
    bool IsRemote,
    bool IsHead,
    string TipSha,
    int AheadBy,
    int BehindBy
);

public sealed record StashInfo(
    int Index,
    string Message,
    string Sha,
    DateTimeOffset CreatedAt
);
