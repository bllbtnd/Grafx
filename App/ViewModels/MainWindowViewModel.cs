using System.Collections.ObjectModel;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.App.Services;
using Grafx.Core.Diff;
using Grafx.Core.Git;
using Grafx.Core.Graph;
using Grafx.Core.Models;

namespace Grafx.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly RepositoryService _repo = new();
    private AppSettings _settings = SettingsService.Load();

    [ObservableProperty] private string _repositoryName = "No repository open";
    [ObservableProperty] private string _repositoryPath = "";
    [ObservableProperty] private string _currentBranch = "";
    [ObservableProperty] private string _statusMessage = "Open a repository to get started.";
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private CommitNode? _selectedCommit;
    [ObservableProperty] private GraphViewModel _graphViewModel;
    [ObservableProperty] private DiffViewModel _diffViewModel;
    [ObservableProperty] private ConflictViewModel _conflictViewModel;
    [ObservableProperty] private bool _isConflictViewVisible;
    [ObservableProperty] private bool _isDiffViewVisible;
    [ObservableProperty] private bool _isRebaseViewVisible;
    [ObservableProperty] private WorkingAreaViewModel _workingAreaViewModel;
    [ObservableProperty] private string _patInput = "";
    [ObservableProperty] private bool _isPatDialogVisible;
    [ObservableProperty] private string _remoteUsername = "";
    [ObservableProperty] private CreateBranchViewModel _createBranchViewModel;
    [ObservableProperty] private MergeBranchViewModel _mergeBranchViewModel;
    [ObservableProperty] private RebaseViewModel _rebaseViewModel;

    public ObservableCollection<BranchInfo> Branches { get; } = [];
    public ObservableCollection<StashInfo> Stashes { get; } = [];

    public MainWindowViewModel()
    {
        GraphViewModel = new GraphViewModel();
        DiffViewModel = new DiffViewModel();
        ConflictViewModel = new ConflictViewModel();
        CreateBranchViewModel = new CreateBranchViewModel(_repo);
        MergeBranchViewModel = new MergeBranchViewModel(_repo);
        RebaseViewModel = new RebaseViewModel(_repo);
        WorkingAreaViewModel = new WorkingAreaViewModel(_repo);

        GraphViewModel.CommitSelected += OnCommitSelected;
        WorkingAreaViewModel.StatusChanged += async () => await RefreshStatusAsync();
        CreateBranchViewModel.Created += async () => await RefreshAllAsync();
        MergeBranchViewModel.MergeCompleted += async () => await RefreshAllAsync();
        RebaseViewModel.RebaseCompleted += async () => await RefreshAllAsync();

        RemoteUsername = _settings.RemoteUsername ?? "";

        if (!string.IsNullOrEmpty(_settings.LastRepositoryPath))
            _ = OpenRepositoryByPathAsync(_settings.LastRepositoryPath);
    }

    public async Task OpenRepositoryAsync(IStorageFolder? folder)
    {
        if (folder is null) return;
        var path = folder.Path.LocalPath;
        await OpenRepositoryByPathAsync(path);
    }

    public async Task OpenRepositoryByPathAsync(string path)
    {
        IsLoading = true;
        StatusMessage = "Opening repository...";

        var openResult = await Task.Run(() => _repo.Open(path));
        if (!openResult.IsSuccess)
        {
            StatusMessage = openResult.Error ?? "Failed to open repository.";
            IsLoading = false;
            return;
        }

        RepositoryPath = _repo.Raw?.Info.WorkingDirectory ?? path;
        var nameResult = _repo.GetRepositoryName();
        RepositoryName = nameResult.IsSuccess ? nameResult.Value! : path;

        _settings = _settings with { LastRepositoryPath = path, RemoteUsername = RemoteUsername };
        SettingsService.Save(_settings);

        await RefreshAllAsync();
        IsLoading = false;
    }

    private async Task RefreshAllAsync()
    {
        await RefreshBranchesAsync();
        await RefreshGraphAsync();
        await RefreshStatusAsync();
        await RefreshStashesAsync();

        if (_repo.Raw is not null)
            CurrentBranch = _repo.Raw.Head.FriendlyName ?? "detached";

        var conflicts = _repo.GetConflicts();
        if (conflicts.IsSuccess && conflicts.Value!.Count > 0)
        {
            ConflictViewModel.Load(conflicts.Value);
            IsConflictViewVisible = true;
            IsDiffViewVisible = false;
            StatusMessage = $"{conflicts.Value.Count} file(s) with conflicts.";
        }
        else
        {
            IsConflictViewVisible = false;
        }
    }

    private async Task RefreshBranchesAsync()
    {
        var result = await Task.Run(() => _repo.GetBranches());
        if (!result.IsSuccess) return;

        Branches.Clear();
        foreach (var b in result.Value!)
            Branches.Add(b);
    }

    private async Task RefreshGraphAsync()
    {
        if (_repo.Raw is null) return;
        await GraphViewModel.LoadAsync(_repo.Raw);
    }

    private async Task RefreshStatusAsync()
    {
        await WorkingAreaViewModel.RefreshAsync();
    }

    private async Task RefreshStashesAsync()
    {
        var result = await Task.Run(() => _repo.GetStashes());
        if (!result.IsSuccess) return;

        Stashes.Clear();
        foreach (var s in result.Value!)
            Stashes.Add(s);
    }

    private void OnCommitSelected(CommitNode commit)
    {
        SelectedCommit = commit;
        if (_repo.Raw is null) return;

        var diffResult = DiffService.GetCommitDiff(_repo.Raw, commit.Sha);
        if (diffResult.IsSuccess)
        {
            DiffViewModel.Load(diffResult.Value!);
            IsDiffViewVisible = true;
            IsConflictViewVisible = false;
        }
    }

    [RelayCommand]
    private async Task OpenRepository()
    {
        StatusMessage = "Select a repository folder.";
    }

    [RelayCommand]
    private void ShowCreateBranch()
    {
        CreateBranchViewModel.Show(SelectedCommit?.Sha);
    }

    [RelayCommand]
    private void ShowMerge()
    {
        if (_repo.Raw is null) return;
        var current = _repo.Raw.Head.FriendlyName;
        var others = Branches
            .Where(b => !b.IsRemote && b.Name != current)
            .Select(b => b.Name);
        MergeBranchViewModel.Show(others);
    }

    [RelayCommand]
    private void ShowRebase()
    {
        if (_repo.Raw is null) return;
        var others = Branches
            .Where(b => !b.IsRemote && !b.IsHead)
            .Select(b => b.Name)
            .FirstOrDefault();
        if (others is null) { StatusMessage = "No other branch to rebase onto."; return; }
        RebaseViewModel.Load(others);
    }

    [RelayCommand]
    private async Task FetchAsync()
    {
        if (_repo.Raw is null) { StatusMessage = "No repository open."; return; }
        IsLoading = true;
        StatusMessage = "Fetching...";

        var creds = GetCredentials();
        if (creds is null) { ShowPatDialog(); IsLoading = false; return; }

        var result = await Task.Run(() => _repo.Fetch("origin", creds));
        StatusMessage = result.IsSuccess ? "Fetch complete." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
        IsLoading = false;
    }

    [RelayCommand]
    private async Task PullAsync()
    {
        if (_repo.Raw is null) { StatusMessage = "No repository open."; return; }
        IsLoading = true;
        StatusMessage = "Pulling...";

        var creds = GetCredentials();
        if (creds is null) { ShowPatDialog(); IsLoading = false; return; }

        var result = await Task.Run(() => _repo.Pull("origin", "Botond Balla", "ballabotond@ballabotond.com", creds));
        StatusMessage = result.IsSuccess ? "Pull complete." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
        IsLoading = false;
    }

    [RelayCommand]
    private async Task PushAsync()
    {
        if (_repo.Raw is null) { StatusMessage = "No repository open."; return; }
        IsLoading = true;
        StatusMessage = "Pushing...";

        var creds = GetCredentials();
        if (creds is null) { ShowPatDialog(); IsLoading = false; return; }

        var branchName = _repo.Raw.Head.FriendlyName ?? "";
        var result = await Task.Run(() => _repo.Push("origin", branchName, creds));
        StatusMessage = result.IsSuccess ? "Push complete." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
        IsLoading = false;
    }

    [RelayCommand]
    private async Task StashAsync()
    {
        if (_repo.Raw is null) { StatusMessage = "No repository open."; return; }
        var result = await Task.Run(() => _repo.StashSave("WIP", "Botond Balla", "ballabotond@ballabotond.com"));
        StatusMessage = result.IsSuccess ? "Stashed." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
    }

    [RelayCommand]
    private async Task StashPop()
    {
        if (_repo.Raw is null) { StatusMessage = "No repository open."; return; }
        var result = await Task.Run(() => _repo.StashPop());
        StatusMessage = result.IsSuccess ? "Stash popped." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
    }

    [RelayCommand]
    private async Task CheckoutBranchAsync(string branchName)
    {
        if (_repo.Raw is null) return;
        IsLoading = true;
        var result = await Task.Run(() => _repo.CheckoutBranch(branchName));
        StatusMessage = result.IsSuccess ? $"Switched to {branchName}." : result.Error!;
        if (result.IsSuccess) await RefreshAllAsync();
        IsLoading = false;
    }

    [RelayCommand]
    private async Task DeleteBranchAsync(string branchName)
    {
        if (_repo.Raw is null) return;
        var result = await Task.Run(() => _repo.DeleteBranch(branchName));
        StatusMessage = result.IsSuccess ? $"Deleted {branchName}." : result.Error!;
        if (result.IsSuccess) await RefreshBranchesAsync();
    }

    [RelayCommand]
    private void SavePat()
    {
        if (string.IsNullOrEmpty(RemoteUsername) || string.IsNullOrEmpty(PatInput)) return;
        KeychainService.SaveToken(RemoteUsername, PatInput);
        PatInput = "";
        IsPatDialogVisible = false;
        StatusMessage = "Token saved.";
    }

    [RelayCommand]
    private void CancelPat()
    {
        PatInput = "";
        IsPatDialogVisible = false;
    }

    private void ShowPatDialog()
    {
        IsPatDialogVisible = true;
        StatusMessage = "GitHub PAT required for remote operations.";
    }

    private LibGit2Sharp.Handlers.CredentialsHandler? GetCredentials()
    {
        if (_repo.Raw is null) return null;

        var remotes = _repo.Raw.Network.Remotes.ToList();
        if (remotes.Count == 0) return null;

        var remote = remotes[0];
        var uri = new Uri(remote.Url);
        var user = uri.UserInfo.Split(':')[0];
        if (string.IsNullOrEmpty(user)) user = RemoteUsername;

        var tokenResult = KeychainService.GetToken(user);
        if (!tokenResult.IsSuccess) return null;

        var token = tokenResult.Value!;
        return (url, fromUrl, types) =>
            new LibGit2Sharp.UsernamePasswordCredentials { Username = token, Password = "" };
    }
}
