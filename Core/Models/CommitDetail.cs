namespace Grafx.Core.Models;

public sealed record CommitDetail(
    string Sha,
    string Message,
    string Author,
    string Email,
    DateTimeOffset AuthorDate,
    DateTimeOffset CommitterDate,
    IReadOnlyList<string> ParentShas,
    IReadOnlyList<FileDiff> ChangedFiles
);
