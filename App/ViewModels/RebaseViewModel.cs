using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Git;
using Grafx.Core.Models;

namespace Grafx.App.ViewModels;

public partial class RebaseViewModel : ObservableObject
{
    private readonly RepositoryService _repo;

    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private string _baseBranch = "";
    [ObservableProperty] private string _statusMessage = "";

    public ObservableCollection<RebaseStepViewModel> Steps { get; } = [];

    public event Func<Task>? RebaseCompleted;

    public RebaseViewModel(RepositoryService repo)
    {
        _repo = repo;
    }

    public void Load(string baseBranch)
    {
        BaseBranch = baseBranch;
        StatusMessage = "";
        IsVisible = true;

        var result = RebaseService.GetRebaseSteps(_repo.Raw!, baseBranch);
        if (!result.IsSuccess)
        {
            StatusMessage = result.Error ?? "Failed to load rebase steps.";
            return;
        }

        Steps.Clear();
        foreach (var step in result.Value!)
            Steps.Add(new RebaseStepViewModel(step));
    }

    [RelayCommand]
    private async Task ApplySquash()
    {
        if (_repo.Raw is null) return;

        var toPick = Steps.Where(s => s.Action == RebaseAction.Pick).ToList();
        var toSquash = Steps.Where(s => s.Action == RebaseAction.Squash || s.Action == RebaseAction.Fixup).ToList();

        if (toSquash.Count == 0)
        {
            StatusMessage = "Nothing to squash.";
            return;
        }

        var totalCount = toPick.Count + toSquash.Count;
        var message = toPick.LastOrDefault()?.Message ?? "squash commit";
        var result = await Task.Run(() => RebaseService.SquashCommits(
            _repo.Raw!, totalCount, message, "Botond Balla", "ballabotond@ballabotond.com"));

        StatusMessage = result.IsSuccess ? "Squash applied." : result.Error ?? "Squash failed.";
        if (result.IsSuccess)
        {
            IsVisible = false;
            if (RebaseCompleted is not null)
                await RebaseCompleted.Invoke();
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        IsVisible = false;
    }
}

public partial class RebaseStepViewModel : ObservableObject
{
    private readonly RebaseStep _step;

    [ObservableProperty] private RebaseAction _action;

    public string Sha => _step.ShortSha;
    public string Message => _step.Message;
    public int Index => _step.Index;

    public RebaseStepViewModel(RebaseStep step)
    {
        _step = step;
        _action = step.Action;
    }
}
