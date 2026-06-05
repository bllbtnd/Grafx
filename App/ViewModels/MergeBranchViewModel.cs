using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Git;
using LibGit2Sharp;

namespace Grafx.App.ViewModels;

public partial class MergeBranchViewModel : ObservableObject
{
    private readonly RepositoryService _repo;

    [ObservableProperty] private string? _selectedBranch;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isVisible;

    public ObservableCollection<string> AvailableBranches { get; } = [];

    public event Func<Task>? MergeCompleted;

    public MergeBranchViewModel(RepositoryService repo)
    {
        _repo = repo;
    }

    public void Show(IEnumerable<string> branches)
    {
        AvailableBranches.Clear();
        foreach (var b in branches)
            AvailableBranches.Add(b);

        SelectedBranch = AvailableBranches.FirstOrDefault();
        StatusMessage = "";
        IsVisible = true;
    }

    [RelayCommand]
    private async Task MergeAsync()
    {
        if (_repo.Raw is null || SelectedBranch is null) return;

        var result = await Task.Run(() =>
            _repo.MergeBranch(SelectedBranch, "Botond Balla", "ballabotond@ballabotond.com"));

        if (!result.IsSuccess)
        {
            StatusMessage = result.Error ?? "Merge failed.";
            return;
        }

        switch (result.Value!.Status)
        {
            case MergeStatus.Conflicts:
                StatusMessage = "Conflicts detected. Resolve them before committing.";
                if (MergeCompleted is not null) await MergeCompleted.Invoke();
                IsVisible = false;
                break;
            case MergeStatus.UpToDate:
                StatusMessage = "Already up to date.";
                break;
            case MergeStatus.FastForward:
            case MergeStatus.NonFastForward:
                StatusMessage = "Merge complete.";
                if (MergeCompleted is not null) await MergeCompleted.Invoke();
                IsVisible = false;
                break;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        IsVisible = false;
    }
}
