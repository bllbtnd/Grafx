namespace Grafx.Core.Models;

public enum FileChangeKind { Added, Modified, Deleted, Renamed, Untracked, Conflicted }

public sealed record WorkingFileStatus(
    string Path,
    string? OldPath,
    FileChangeKind StagedStatus,
    FileChangeKind? UnstagedStatus,
    bool HasStagedChanges,
    bool HasUnstagedChanges,
    bool IsConflicted
);
