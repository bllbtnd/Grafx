using Grafx.Core.Models;
using LibGit2Sharp;

namespace Grafx.Core.Graph;

public static class GraphBuilder
{
    private static readonly string[] LaneColors =
    [
        "#4A9EF5", "#F5A623", "#7ED321", "#D0021B", "#9B59B6",
        "#1ABC9C", "#E67E22", "#3498DB", "#E91E63", "#00BCD4",
        "#FF5722", "#8BC34A", "#9C27B0", "#FFC107", "#607D8B"
    ];

    public static GraphLayout Build(Repository repo, int skip = 0, int take = int.MaxValue)
    {
        var allCommits = new List<LibGit2Sharp.Commit>();
        var seen = new HashSet<string>();

        // Use local branches + HEAD as tips. Remote-tracking refs would each claim a
        // lane slot even when they're just a few commits behind their local counterpart,
        // pushing unrelated branches to unnecessarily wide lanes. Commits reachable only
        // via remote branches are discovered naturally through parent traversal.
        var tips = new List<LibGit2Sharp.Commit>();
        if (repo.Head.Tip is not null)
            tips.Add(repo.Head.Tip);
        foreach (var b in repo.Branches.Where(b => !b.IsRemote && b.Tip is not null))
            tips.Add(b.Tip!);

        var queue = new PriorityQueue<LibGit2Sharp.Commit, long>();
        foreach (var tip in tips)
        {
            if (seen.Add(tip.Sha))
                queue.Enqueue(tip, -tip.Author.When.ToUnixTimeSeconds());
        }

        while (queue.Count > 0)
        {
            var commit = queue.Dequeue();
            allCommits.Add(commit);
            foreach (var parent in commit.Parents)
            {
                if (seen.Add(parent.Sha))
                    queue.Enqueue(parent, -parent.Author.When.ToUnixTimeSeconds());
            }
        }

        var shaToRow = new Dictionary<string, int>();
        for (var i = 0; i < allCommits.Count; i++)
            shaToRow[allCommits[i].Sha] = i;

        var headSha = repo.Head.Tip?.Sha ?? "";

        var branchNames = new Dictionary<string, List<string>>();
        foreach (var b in repo.Branches)
        {
            if (b.Tip is null) continue;
            if (!branchNames.TryGetValue(b.Tip.Sha, out var list))
                branchNames[b.Tip.Sha] = list = [];
            list.Add(b.FriendlyName);
        }

        var tagNames = new Dictionary<string, List<string>>();
        foreach (var t in repo.Tags)
        {
            var sha = (t.Target as LibGit2Sharp.Commit)?.Sha ?? "";
            if (string.IsNullOrEmpty(sha)) continue;
            if (!tagNames.TryGetValue(sha, out var list))
                tagNames[sha] = list = [];
            list.Add(t.FriendlyName);
        }

        var lanes = AssignLanes(allCommits, shaToRow);

        var pageCommits = allCommits.Skip(skip).Take(take).ToList();
        var edges = BuildEdges(allCommits, shaToRow, lanes);

        var nodes = new List<CommitNode>();
        for (var i = 0; i < pageCommits.Count; i++)
        {
            var c = pageCommits[i];
            var globalRow = i + skip;
            branchNames.TryGetValue(c.Sha, out var bnames);
            tagNames.TryGetValue(c.Sha, out var tnames);
            nodes.Add(new CommitNode(
                c.Sha,
                c.Sha[..7],
                c.MessageShort,
                c.Author.Name,
                c.Author.Email,
                c.Author.When,
                c.Parents.Select(p => p.Sha).ToArray(),
                (bnames ?? []).ToArray(),
                (tnames ?? []).ToArray(),
                c.Sha == headSha,
                lanes.TryGetValue(c.Sha, out var lane) ? lane : 0,
                globalRow
            ));
        }

        var maxLane = lanes.Count > 0 ? lanes.Values.Max() + 1 : 1;
        return new GraphLayout(nodes, edges, maxLane);
    }

    private static Dictionary<string, int> AssignLanes(
        IReadOnlyList<LibGit2Sharp.Commit> commits,
        Dictionary<string, int> shaToRow)
    {
        var lanes = new Dictionary<string, int>();
        var activeLanes = new List<string?>();
        var childCount = new Dictionary<string, int>();

        foreach (var commit in commits)
        {
            foreach (var parent in commit.Parents)
            {
                childCount.TryGetValue(parent.Sha, out var cnt);
                childCount[parent.Sha] = cnt + 1;
            }
        }

        foreach (var commit in commits)
        {
            int laneIndex;

            var existingLane = activeLanes.IndexOf(commit.Sha);
            if (existingLane >= 0)
            {
                laneIndex = existingLane;
            }
            else
            {
                laneIndex = FindFreeLane(activeLanes);
                EnsureCapacity(activeLanes, laneIndex);
                activeLanes[laneIndex] = commit.Sha;
            }

            lanes[commit.Sha] = laneIndex;

            var parents = commit.Parents.ToList();

            if (parents.Count == 0)
            {
                activeLanes[laneIndex] = null;
                continue;
            }

            var firstParent = parents[0];
            var firstParentRow = shaToRow.TryGetValue(firstParent.Sha, out var r) ? r : int.MaxValue;

            activeLanes[laneIndex] = firstParent.Sha;

            for (var i = 1; i < parents.Count; i++)
            {
                var parent = parents[i];
                if (activeLanes.Contains(parent.Sha)) continue;
                var newLane = FindFreeLane(activeLanes);
                EnsureCapacity(activeLanes, newLane);
                activeLanes[newLane] = parent.Sha;
            }
        }

        return lanes;
    }

    private static int FindFreeLane(List<string?> activeLanes)
    {
        for (var i = 0; i < activeLanes.Count; i++)
        {
            if (activeLanes[i] is null) return i;
        }
        return activeLanes.Count;
    }

    private static void EnsureCapacity(List<string?> activeLanes, int index)
    {
        while (activeLanes.Count <= index)
            activeLanes.Add(null);
    }

    private static IReadOnlyList<GraphEdge> BuildEdges(
        IReadOnlyList<LibGit2Sharp.Commit> commits,
        Dictionary<string, int> shaToRow,
        Dictionary<string, int> lanes)
    {
        var edges = new List<GraphEdge>();
        for (var i = 0; i < commits.Count; i++)
        {
            var commit = commits[i];
            if (!lanes.TryGetValue(commit.Sha, out var fromLane)) continue;

            var parents = commit.Parents.ToList();
            for (var pi = 0; pi < parents.Count; pi++)
            {
                var parent = parents[pi];
                if (!shaToRow.TryGetValue(parent.Sha, out var parentRow)) continue;
                if (!lanes.TryGetValue(parent.Sha, out var toLane)) continue;

                var colorIndex = pi == 0
                    ? fromLane % LaneColors.Length
                    : toLane % LaneColors.Length;

                edges.Add(new GraphEdge(i, fromLane, parentRow, toLane, colorIndex));
            }
        }
        return edges;
    }

    public static string GetLaneColor(int colorIndex)
    {
        return LaneColors[colorIndex % LaneColors.Length];
    }
}
