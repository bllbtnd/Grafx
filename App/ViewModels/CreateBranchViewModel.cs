using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Git;

namespace Grafx.App.ViewModels;

public partial class CreateBranchViewModel : ObservableObject
{
    private readonly RepositoryService _repo;

    [ObservableProperty] private string _branchName = "";
    [ObservableProperty] private string _startPoint = "";
    [ObservableProperty] private bool _checkoutAfterCreate = true;
    [ObservableProperty] private string _errorMessage = "";
    [ObservableProperty] private bool _isVisible;

    public event Action? Created;
    public event Action? Cancelled;

    public CreateBranchViewModel(RepositoryService repo)
    {
        _repo = repo;
    }

    public void Show(string? fromSha = null)
    {
        BranchName = "";
        StartPoint = fromSha ?? "";
        ErrorMessage = "";
        IsVisible = true;
    }

    [RelayCommand]
    private void Create()
    {
        if (string.IsNullOrWhiteSpace(BranchName))
        {
            ErrorMessage = "Branch name cannot be empty.";
            return;
        }

        var result = _repo.CreateBranch(BranchName, string.IsNullOrEmpty(StartPoint) ? null : StartPoint);
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error ?? "Failed to create branch.";
            return;
        }

        if (CheckoutAfterCreate)
        {
            var checkoutResult = _repo.CheckoutBranch(BranchName);
            if (!checkoutResult.IsSuccess)
            {
                ErrorMessage = checkoutResult.Error ?? "Branch created but checkout failed.";
                return;
            }
        }

        IsVisible = false;
        Created?.Invoke();
    }

    [RelayCommand]
    private void Cancel()
    {
        IsVisible = false;
        Cancelled?.Invoke();
    }
}
