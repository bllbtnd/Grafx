using Grafx.Core.Models;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;

namespace Grafx.Core.Git;

public sealed class RepositoryService : IDisposable
{
    private Repository? _repo;

    public string? RepositoryPath { get; private set; }

    public Result Open(string path)
    {
        try
        {
            var discovered = Repository.Discover(path);
            if (discovered is null)
                return Result.Fail("Not a git repository.");

            _repo?.Dispose();
            _repo = new Repository(discovered);
            RepositoryPath = path;
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Repository? Raw => _repo;

    public Result<string> GetRepositoryName()
    {
        if (_repo is null) return Result<string>.Fail("No repository open.");
        var name = Path.GetFileName(_repo.Info.WorkingDirectory.TrimEnd(Path.DirectorySeparatorChar));
        return Result<string>.Ok(name ?? "repository");
    }

    public Result<IReadOnlyList<BranchInfo>> GetBranches()
    {
        if (_repo is null) return Result<IReadOnlyList<BranchInfo>>.Fail("No repository open.");
        try
        {
            var headSha = _repo.Head.Tip?.Sha ?? "";
            var branches = _repo.Branches.Select(b =>
            {
                var ahead = 0;
                var behind = 0;
                if (!b.IsRemote && b.TrackingDetails?.AheadBy is not null)
                {
                    ahead = b.TrackingDetails.AheadBy ?? 0;
                    behind = b.TrackingDetails.BehindBy ?? 0;
                }
                return new BranchInfo(
                    b.FriendlyName,
                    b.IsRemote ? null : b.TrackedBranch?.FriendlyName,
                    b.IsRemote,
                    b.IsCurrentRepositoryHead,
                    b.Tip?.Sha ?? "",
                    ahead,
                    behind
                );
            }).ToList();

            return Result<IReadOnlyList<BranchInfo>>.Ok(branches);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<BranchInfo>>.Fail(ex.Message);
        }
    }

    public Result<IReadOnlyList<StashInfo>> GetStashes()
    {
        if (_repo is null) return Result<IReadOnlyList<StashInfo>>.Fail("No repository open.");
        try
        {
            var stashes = _repo.Stashes.Select((s, i) => new StashInfo(
                i,
                s.Message,
                s.WorkTree.Sha,
                s.WorkTree.Author.When
            )).ToList();
            return Result<IReadOnlyList<StashInfo>>.Ok(stashes);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<StashInfo>>.Fail(ex.Message);
        }
    }

    public Result CheckoutBranch(string branchName)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var branch = _repo.Branches[branchName];
            if (branch is null) return Result.Fail($"Branch '{branchName}' not found.");
            Commands.Checkout(_repo, branch);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result CreateBranch(string branchName, string? startPoint = null)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            Commit? tip = startPoint is not null
                ? (Commit?)_repo.Lookup<Commit>(startPoint)
                : _repo.Head.Tip;

            if (tip is null) return Result.Fail("Start point not found.");
            _repo.CreateBranch(branchName, tip);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result DeleteBranch(string branchName, bool force = false)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var branch = _repo.Branches[branchName];
            if (branch is null) return Result.Fail($"Branch '{branchName}' not found.");
            _repo.Branches.Remove(branch);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result RenameBranch(string oldName, string newName)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var branch = _repo.Branches[oldName];
            if (branch is null) return Result.Fail($"Branch '{oldName}' not found.");
            _repo.Branches.Rename(branch, newName);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result<MergeResult> MergeBranch(string branchName, string authorName, string authorEmail)
    {
        if (_repo is null) return Result<MergeResult>.Fail("No repository open.");
        try
        {
            var branch = _repo.Branches[branchName];
            if (branch is null) return Result<MergeResult>.Fail($"Branch '{branchName}' not found.");
            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            var result = _repo.Merge(branch, sig);
            return Result<MergeResult>.Ok(result);
        }
        catch (Exception ex)
        {
            return Result<MergeResult>.Fail(ex.Message);
        }
    }

    public Result StashSave(string message, string authorName, string authorEmail)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            _repo.Stashes.Add(sig, message);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result StashPop(int index = 0)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            _repo.Stashes.Pop(index, new StashApplyOptions());
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result<IReadOnlyList<WorkingFileStatus>> GetWorkingStatus()
    {
        if (_repo is null) return Result<IReadOnlyList<WorkingFileStatus>>.Fail("No repository open.");
        try
        {
            var status = _repo.RetrieveStatus(new StatusOptions());
            var files = new List<WorkingFileStatus>();

            foreach (var entry in status)
            {
                var staged = MapStaged(entry.State);
                var unstaged = MapUnstaged(entry.State);
                var isConflicted = (entry.State & FileStatus.Conflicted) != 0;

                if (staged is null && unstaged is null && !isConflicted) continue;

                files.Add(new WorkingFileStatus(
                    entry.FilePath,
                    entry.HeadToIndexRenameDetails?.OldFilePath,
                    staged ?? FileChangeKind.Modified,
                    unstaged,
                    staged is not null,
                    unstaged is not null,
                    isConflicted
                ));
            }

            return Result<IReadOnlyList<WorkingFileStatus>>.Ok(files);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<WorkingFileStatus>>.Fail(ex.Message);
        }
    }

    private static FileChangeKind? MapStaged(FileStatus state)
    {
        if ((state & FileStatus.NewInIndex) != 0) return FileChangeKind.Added;
        if ((state & FileStatus.ModifiedInIndex) != 0) return FileChangeKind.Modified;
        if ((state & FileStatus.DeletedFromIndex) != 0) return FileChangeKind.Deleted;
        if ((state & FileStatus.RenamedInIndex) != 0) return FileChangeKind.Renamed;
        return null;
    }

    private static FileChangeKind? MapUnstaged(FileStatus state)
    {
        if ((state & FileStatus.NewInWorkdir) != 0) return FileChangeKind.Untracked;
        if ((state & FileStatus.ModifiedInWorkdir) != 0) return FileChangeKind.Modified;
        if ((state & FileStatus.DeletedFromWorkdir) != 0) return FileChangeKind.Deleted;
        if ((state & FileStatus.RenamedInWorkdir) != 0) return FileChangeKind.Renamed;
        return null;
    }

    public Result Stage(string path)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            Commands.Stage(_repo, path);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result Unstage(string path)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            Commands.Unstage(_repo, path);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result<Commit> Commit(string message, string authorName, string authorEmail)
    {
        if (_repo is null) return Result<Commit>.Fail("No repository open.");
        try
        {
            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            var commit = _repo.Commit(message, sig, sig);
            return Result<Commit>.Ok(commit);
        }
        catch (Exception ex)
        {
            return Result<Commit>.Fail(ex.Message);
        }
    }

    public Result Push(string remoteName, string branchName, CredentialsHandler credentials)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var remote = _repo.Network.Remotes[remoteName];
            if (remote is null) return Result.Fail($"Remote '{remoteName}' not found.");

            var options = new PushOptions { CredentialsProvider = credentials };
            _repo.Network.Push(remote, $"refs/heads/{branchName}", options);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result Pull(string remoteName, string authorName, string authorEmail, CredentialsHandler credentials)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            var options = new PullOptions
            {
                FetchOptions = new FetchOptions { CredentialsProvider = credentials },
                MergeOptions = new MergeOptions { FastForwardStrategy = FastForwardStrategy.FastForwardOnly }
            };
            Commands.Pull(_repo, sig, options);
            return Result.Ok();
        }
        catch (NonFastForwardException)
        {
            var sig = new Signature(authorName, authorEmail, DateTimeOffset.Now);
            var options = new PullOptions
            {
                FetchOptions = new FetchOptions { CredentialsProvider = credentials },
                MergeOptions = new MergeOptions { FastForwardStrategy = FastForwardStrategy.NoFastForward }
            };
            try
            {
                Commands.Pull(_repo, sig, options);
                return Result.Ok();
            }
            catch (Exception ex2)
            {
                return Result.Fail(ex2.Message);
            }
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result<CommitDetail> GetCommitDetail(string sha)
    {
        if (_repo is null) return Result<CommitDetail>.Fail("No repository open.");
        try
        {
            var commit = _repo.Lookup<LibGit2Sharp.Commit>(sha);
            if (commit is null) return Result<CommitDetail>.Fail("Commit not found.");

            var diffResult = Diff.DiffService.GetCommitDiff(_repo, sha);
            var files = diffResult.IsSuccess ? diffResult.Value! : Array.Empty<Models.FileDiff>();

            return Result<CommitDetail>.Ok(new CommitDetail(
                commit.Sha,
                commit.Message,
                commit.Author.Name,
                commit.Author.Email,
                commit.Author.When,
                commit.Committer.When,
                commit.Parents.Select(p => p.Sha).ToArray(),
                files
            ));
        }
        catch (Exception ex)
        {
            return Result<CommitDetail>.Fail(ex.Message);
        }
    }

    public Result<IReadOnlyList<RemoteInfo>> GetRemotes()
    {
        if (_repo is null) return Result<IReadOnlyList<RemoteInfo>>.Fail("No repository open.");
        try
        {
            var remotes = _repo.Network.Remotes
                .Select(r => new RemoteInfo(r.Name, r.Url))
                .ToList();
            return Result<IReadOnlyList<RemoteInfo>>.Ok(remotes);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<RemoteInfo>>.Fail(ex.Message);
        }
    }

    public Result Fetch(string remoteName, CredentialsHandler credentials)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var remote = _repo.Network.Remotes[remoteName];
            if (remote is null) return Result.Fail($"Remote '{remoteName}' not found.");
            var options = new FetchOptions { CredentialsProvider = credentials };
            var refSpecs = remote.FetchRefSpecs.Select(r => r.Specification);
            Commands.Fetch(_repo, remote.Name, refSpecs, options, null);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public Result<IReadOnlyList<ConflictFile>> GetConflicts()
    {
        if (_repo is null) return Result<IReadOnlyList<ConflictFile>>.Fail("No repository open.");
        try
        {
            var conflicts = new List<ConflictFile>();
            foreach (var conflict in _repo.Index.Conflicts)
            {
                var path = conflict.Ours?.Path ?? conflict.Theirs?.Path ?? "";
                var fullPath = Path.Combine(_repo.Info.WorkingDirectory, path);
                if (!File.Exists(fullPath))
                {
                    conflicts.Add(new ConflictFile(path, [], false));
                    continue;
                }

                var content = File.ReadAllText(fullPath);
                var chunks = ParseConflictChunks(content);
                conflicts.Add(new ConflictFile(path, chunks, false));
            }
            return Result<IReadOnlyList<ConflictFile>>.Ok(conflicts);
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<ConflictFile>>.Fail(ex.Message);
        }
    }

    private static IReadOnlyList<ConflictChunk> ParseConflictChunks(string content)
    {
        var chunks = new List<ConflictChunk>();
        var lines = content.Split('\n');
        var oursLines = new List<string>();
        var theirsLines = new List<string>();
        var inConflict = false;
        var inOurs = false;
        var chunkIndex = 0;

        foreach (var line in lines)
        {
            if (line.StartsWith("<<<<<<<"))
            {
                inConflict = true;
                inOurs = true;
                oursLines.Clear();
                theirsLines.Clear();
            }
            else if (line.StartsWith("=======") && inConflict)
            {
                inOurs = false;
            }
            else if (line.StartsWith(">>>>>>>") && inConflict)
            {
                chunks.Add(new ConflictChunk(chunkIndex++, oursLines.ToList(), theirsLines.ToList()));
                inConflict = false;
            }
            else if (inConflict)
            {
                if (inOurs) oursLines.Add(line);
                else theirsLines.Add(line);
            }
        }

        return chunks;
    }

    public Result ResolveConflict(string path, string resolvedContent)
    {
        if (_repo is null) return Result.Fail("No repository open.");
        try
        {
            var fullPath = Path.Combine(_repo.Info.WorkingDirectory, path);
            File.WriteAllText(fullPath, resolvedContent);
            Commands.Stage(_repo, path);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    public void Dispose()
    {
        _repo?.Dispose();
    }
}
