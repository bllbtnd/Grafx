using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Grafx.Core.Graph;
using Grafx.Core.Models;
using LibGit2Sharp;

namespace Grafx.App.ViewModels;

public partial class GraphViewModel : ObservableObject
{
    private GraphLayout? _layout;
    private int _viewportStartRow;
    private int _viewportEndRow;

    public event Action<CommitNode>? CommitSelected;

    [ObservableProperty] private double _scrollOffset;
    [ObservableProperty] private double _totalHeight;
    [ObservableProperty] private int _totalCommits;
    [ObservableProperty] private CommitNode? _selectedCommit;

    public const double RowHeight = 28;
    public const double LaneWidth = 18;
    public const double NodeRadius = 5;

    public IReadOnlyList<CommitNode>? VisibleCommits => _layout?.Commits;
    public IReadOnlyList<GraphEdge>? Edges => _layout?.Edges;
    public int LaneCount => _layout?.LaneCount ?? 1;

    public async Task LoadAsync(Repository repo)
    {
        var layout = await Task.Run(() => GraphBuilder.Build(repo));
        _layout = layout;
        TotalCommits = layout.Commits.Count;
        TotalHeight = layout.Commits.Count * RowHeight;
        OnPropertyChanged(nameof(VisibleCommits));
        OnPropertyChanged(nameof(Edges));
        OnPropertyChanged(nameof(LaneCount));
    }

    public void SelectCommit(CommitNode commit)
    {
        SelectedCommit = commit;
        CommitSelected?.Invoke(commit);
    }

    public string GetLaneColor(int laneIndex) =>
        GraphBuilder.GetLaneColor(laneIndex);

    public (int start, int end) GetVisibleRows(double viewportTop, double viewportHeight)
    {
        var start = Math.Max(0, (int)(viewportTop / RowHeight) - 2);
        var end = Math.Min(TotalCommits - 1, (int)((viewportTop + viewportHeight) / RowHeight) + 2);
        return (start, end);
    }

    public IEnumerable<CommitNode> GetVisibleCommits(int start, int end)
    {
        if (_layout is null) yield break;
        for (var i = start; i <= end && i < _layout.Commits.Count; i++)
            yield return _layout.Commits[i];
    }

    public IEnumerable<GraphEdge> GetVisibleEdges(int start, int end)
    {
        if (_layout is null) yield break;
        foreach (var edge in _layout.Edges)
        {
            if ((edge.FromRow >= start && edge.FromRow <= end) ||
                (edge.ToRow >= start && edge.ToRow <= end))
                yield return edge;
        }
    }
}
