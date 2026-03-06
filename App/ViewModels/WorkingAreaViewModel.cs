using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Diff;
using Grafx.Core.Git;
using Grafx.Core.Models;

namespace Grafx.App.ViewModels;

public partial class WorkingAreaViewModel : ObservableObject
{
    private readonly RepositoryService _repo;

    public event Func<Task>? StatusChanged;

    [ObservableProperty] private string _commitMessage = "";
    [ObservableProperty] private WorkingFileStatus? _selectedStagedFile;
    [ObservableProperty] private WorkingFileStatus? _selectedUnstagedFile;
    [ObservableProperty] private IReadOnlyList<FileDiff> _stagedDiff = [];
    [ObservableProperty] private IReadOnlyList<FileDiff> _unstagedDiff = [];

    public ObservableCollection<WorkingFileStatus> StagedFiles { get; } = [];
    public ObservableCollection<WorkingFileStatus> UnstagedFiles { get; } = [];

    public WorkingAreaViewModel(RepositoryService repo)
    {
        _repo = repo;
    }

    public async Task RefreshAsync()
    {
        if (_repo.Raw is null) return;

        var result = await Task.Run(() => _repo.GetWorkingStatus());
        if (!result.IsSuccess) return;

        StagedFiles.Clear();
        UnstagedFiles.Clear();

        foreach (var f in result.Value!)
        {
            if (f.HasStagedChanges) StagedFiles.Add(f);
            if (f.HasUnstagedChanges || f.UnstagedStatus == FileChangeKind.Untracked)
                UnstagedFiles.Add(f);
        }

        if (_repo.Raw is not null)
        {
            var sd = DiffService.GetStagedDiff(_repo.Raw);
            if (sd.IsSuccess) StagedDiff = sd.Value!;

            var ud = DiffService.GetUnstagedDiff(_repo.Raw);
            if (ud.IsSuccess) UnstagedDiff = ud.Value!;
        }
    }

    [RelayCommand]
    private async Task StageFile(WorkingFileStatus file)
    {
        var result = await Task.Run(() => _repo.Stage(file.Path));
        if (result.IsSuccess) await TriggerRefresh();
    }

    [RelayCommand]
    private async Task UnstageFile(WorkingFileStatus file)
    {
        var result = await Task.Run(() => _repo.Unstage(file.Path));
        if (result.IsSuccess) await TriggerRefresh();
    }

    [RelayCommand]
    private async Task CommitAsync()
    {
        if (string.IsNullOrWhiteSpace(CommitMessage)) return;
        var result = await Task.Run(() => _repo.Commit(CommitMessage, "Botond Balla", "ballabotond@ballabotond.com"));
        if (result.IsSuccess)
        {
            CommitMessage = "";
            await TriggerRefresh();
        }
    }

    private async Task TriggerRefresh()
    {
        await RefreshAsync();
        if (StatusChanged is not null)
            await StatusChanged.Invoke();
    }
}
