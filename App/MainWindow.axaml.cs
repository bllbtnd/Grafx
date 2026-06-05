using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Grafx.App.ViewModels;
using Grafx.Core.Models;

namespace Grafx.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private async void OnOpenRepoClick(object? sender, RoutedEventArgs e)
    {
        var options = new FolderPickerOpenOptions { Title = "Select repository folder", AllowMultiple = false };
        var folders = await StorageProvider.OpenFolderPickerAsync(options);
        if (folders.Count == 0) return;

        if (DataContext is MainWindowViewModel vm)
            await vm.OpenRepositoryAsync(folders[0]);
    }

    private void OnBranchTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: BranchInfo branch } && DataContext is MainWindowViewModel vm)
            vm.CheckoutBranchCommand.Execute(branch.Name);
    }
}
