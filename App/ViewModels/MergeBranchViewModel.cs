using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Git;
using LibGit2Sharp;

namespace Grafx.App.ViewModels;

public partial class MergeBranchViewModel : ObservableObject
{
    private readonly RepositoryService _repo;

    [ObservableProperty] private string _sourceBranch = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private bool _hasConflicts;

    public event Func<Task>? MergeCompleted;

    public MergeBranchViewModel(RepositoryService repo)
    {
        _repo = repo;
    }

    public void Show(string branch)
    {
        SourceBranch = branch;
        StatusMessage = "";
        HasConflicts = false;
        IsVisible = true;
    }

    [RelayCommand]
    private async Task MergeAsync()
    {
        if (_repo.Raw is null) return;

        var result = await Task.Run(() =>
            _repo.MergeBranch(SourceBranch, "Botond Balla", "ballabotond@ballabotond.com"));

        if (!result.IsSuccess)
        {
            StatusMessage = result.Error ?? "Merge failed.";
            return;
        }

        switch (result.Value!.Status)
        {
            case MergeStatus.Conflicts:
                HasConflicts = true;
                StatusMessage = "Conflicts detected. Resolve them before committing.";
                if (MergeCompleted is not null) await MergeCompleted.Invoke();
                IsVisible = false;
                break;
            case MergeStatus.UpToDate:
                StatusMessage = "Already up to date.";
                IsVisible = false;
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
