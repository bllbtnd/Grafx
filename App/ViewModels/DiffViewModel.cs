using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Grafx.Core.Models;

namespace Grafx.App.ViewModels;

public partial class DiffViewModel : ObservableObject
{
    [ObservableProperty] private FileDiff? _selectedFile;
    [ObservableProperty] private string _diffMode = "Commit";

    public ObservableCollection<FileDiff> Files { get; } = [];

    public void Load(IReadOnlyList<FileDiff> files)
    {
        Files.Clear();
        foreach (var f in files)
            Files.Add(f);

        SelectedFile = files.Count > 0 ? files[0] : null;
    }

    public void SelectFile(FileDiff file)
    {
        SelectedFile = file;
    }

    public IReadOnlyList<DiffLine> GetFlatLines()
    {
        if (SelectedFile is null) return [];
        var lines = new List<DiffLine>();
        foreach (var hunk in SelectedFile.Hunks)
        {
            lines.Add(new DiffLine(DiffLineType.Header, hunk.Header, null, null));
            lines.AddRange(hunk.Lines);
        }
        return lines;
    }
}
