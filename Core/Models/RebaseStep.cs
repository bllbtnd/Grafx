namespace Grafx.Core.Models;

public enum RebaseAction { Pick, Squash, Fixup, Drop }

public sealed record RebaseStep(
    int Index,
    string Sha,
    string ShortSha,
    string Message,
    RebaseAction Action
);
