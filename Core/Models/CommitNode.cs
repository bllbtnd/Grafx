namespace Grafx.Core.Models;

public sealed record CommitNode(
    string Sha,
    string ShortSha,
    string Message,
    string Author,
    string Email,
    DateTimeOffset AuthorDate,
    string[] ParentShas,
    string[] BranchNames,
    string[] TagNames,
    bool IsHead,
    int Lane,
    int Row
);
