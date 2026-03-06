using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grafx.Core.Models;

namespace Grafx.App.ViewModels;

public partial class ConflictViewModel : ObservableObject
{
    [ObservableProperty] private ConflictFile? _selectedFile;
    [ObservableProperty] private ConflictChunk? _selectedChunk;
    [ObservableProperty] private string _resultContent = "";
    [ObservableProperty] private int _resolvedCount;
    [ObservableProperty] private int _totalCount;

    public ObservableCollection<ConflictFile> Files { get; } = [];
    public ObservableCollection<string> ResultLines { get; } = [];

    private readonly Dictionary<string, string> _resolvedContents = [];

    public void Load(IReadOnlyList<ConflictFile> conflicts)
    {
        Files.Clear();
        _resolvedContents.Clear();
        ResolvedCount = 0;
        TotalCount = conflicts.Count;

        foreach (var f in conflicts)
            Files.Add(f);

        SelectedFile = conflicts.Count > 0 ? conflicts[0] : null;
    }

    public void SelectFile(ConflictFile file)
    {
        SelectedFile = file;
        BuildResultPreview(file);
    }

    public void SelectChunk(ConflictChunk chunk)
    {
        SelectedChunk = chunk;
    }

    [RelayCommand]
    private void AcceptOurs(ConflictChunk chunk)
    {
        if (SelectedFile is null) return;
        ApplyChunk(chunk, true);
    }

    [RelayCommand]
    private void AcceptTheirs(ConflictChunk chunk)
    {
        if (SelectedFile is null) return;
        ApplyChunk(chunk, false);
    }

    private void ApplyChunk(ConflictChunk chunk, bool useOurs)
    {
        if (SelectedFile is null) return;

        var lines = useOurs ? chunk.OursLines : chunk.TheirsLines;
        var key = $"{SelectedFile.Path}:{chunk.Index}";
        _resolvedContents[key] = string.Join("\n", lines);

        ResultContent = BuildResultText();
    }

    private string BuildResultText()
    {
        if (SelectedFile is null) return "";
        var parts = new List<string>();
        foreach (var chunk in SelectedFile.Chunks)
        {
            var key = $"{SelectedFile.Path}:{chunk.Index}";
            if (_resolvedContents.TryGetValue(key, out var resolved))
                parts.Add(resolved);
            else
                parts.Add($"<<<<<<< CONFLICT {chunk.Index} >>>>>>>");
        }
        return string.Join("\n", parts);
    }

    private void BuildResultPreview(ConflictFile file)
    {
        ResultLines.Clear();
        foreach (var chunk in file.Chunks)
        {
            var key = $"{file.Path}:{chunk.Index}";
            if (_resolvedContents.TryGetValue(key, out var resolved))
            {
                foreach (var line in resolved.Split('\n'))
                    ResultLines.Add(line);
            }
            else
            {
                ResultLines.Add($"<<<< CONFLICT {chunk.Index} >>>>");
            }
        }
    }

    public string GetCurrentResolution()
    {
        return ResultContent;
    }

    [RelayCommand]
    private void MarkResolved()
    {
        if (SelectedFile is null) return;
        ResolvedCount++;
    }
}
