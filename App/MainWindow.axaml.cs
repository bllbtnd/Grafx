using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Grafx.App.ViewModels;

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
}
