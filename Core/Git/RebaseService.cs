using Grafx.Core.Models;
using LibGit2Sharp;

namespace Grafx.Core.Git;

public static class RebaseService
{
    public static Result<IReadOnlyList<RebaseStep>> GetRebaseSteps(Repository repo, string baseBranch)
    {
        try
        {
            var baseTip = repo.Branches[baseBranch]?.Tip;
            if (baseTip is null) return Result<IReadOnlyList<RebaseStep>>.Fail($"Branch '{baseBranch}' not found.");

            var headTip = repo.Head.Tip;
            if (headTip is null) return Result<IReadOnlyList<RebaseStep>>.Fail("HEAD has no commits.");

            var mergeBase = repo.ObjectDatabase.FindMergeBase(baseTip, headTip);
            if (mergeBase is null) return Result<IReadOnlyList<RebaseStep>>.Fail("No common ancestor found.");

            var commits = new List<Commit>();
            var current = headTip;
            while (current != null && current.Sha != mergeBase.Sha)
            {
                commits.Add(current);
                current = current.Parents.FirstOrDefault();
            }

            commits.Reverse();

            var steps = commits.Select((c, i) => new RebaseStep(
                i,
                c.Sha,
                c.Sha[..7],
                c.MessageShort,
                RebaseAction.Pick
            )).ToList();

            return Result<IReadOnlyList<RebaseStep>>.Ok(steps);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<RebaseStep>>.Fail(ex.Message);
        }
    }

    public static Result SquashCommits(Repository repo, int count, string message, string authorName, string authorEmail)
    {
        try
        {
            if (count < 2) return Result.Fail("Need at least 2 commits to squash.");
            var tip = repo.Head.Tip;
            if (tip is null) return Result.Fail("No commits on HEAD.");

            Commit? target = tip;
            for (var i = 0; i < count; i++)
            {
                target = target?.Parents.FirstOrDefault();
            }

            if (target is null) return Result.Fail("Not enough commits.");

            repo.Reset(ResetMode.Soft, target);

            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            repo.Commit(message, sig, sig);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }
}
