using Grafx.Core.Models;
using LibGit2Sharp;

namespace Grafx.Core.Diff;

public static class DiffService
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".fs", ".vb", ".js", ".ts", ".jsx", ".tsx", ".py", ".java", ".kt",
        ".go", ".rs", ".cpp", ".c", ".h", ".hpp", ".swift", ".rb", ".php",
        ".json", ".yaml", ".yml", ".toml", ".xml", ".html", ".css", ".scss",
        ".md", ".txt", ".sh", ".bash", ".zsh", ".ps1", ".bat", ".gradle",
        ".dockerfile", ".gitignore", ".editorconfig", ".env"
    };

    public static Result<IReadOnlyList<FileDiff>> GetStagedDiff(Repository repo)
    {
        try
        {
            var diff = repo.Diff.Compare<Patch>(repo.Head.Tip?.Tree, DiffTargets.Index);
            return Result<IReadOnlyList<FileDiff>>.Ok(ParsePatch(diff));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<FileDiff>>.Fail(ex.Message);
        }
    }

    public static Result<IReadOnlyList<FileDiff>> GetUnstagedDiff(Repository repo)
    {
        try
        {
            var diff = repo.Diff.Compare<Patch>(null, DiffTargets.WorkingDirectory);
            return Result<IReadOnlyList<FileDiff>>.Ok(ParsePatch(diff));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<FileDiff>>.Fail(ex.Message);
        }
    }

    public static Result<IReadOnlyList<FileDiff>> GetCommitDiff(Repository repo, string commitSha)
    {
        try
        {
            var commit = repo.Lookup<Commit>(commitSha);
            if (commit is null) return Result<IReadOnlyList<FileDiff>>.Fail("Commit not found.");

            var parent = commit.Parents.FirstOrDefault();
            Patch diff;
            if (parent is null)
                diff = repo.Diff.Compare<Patch>(null, commit.Tree);
            else
                diff = repo.Diff.Compare<Patch>(parent.Tree, commit.Tree);

            return Result<IReadOnlyList<FileDiff>>.Ok(ParsePatch(diff));
        }
        catch (Exception ex)
        {
            return Result<IReadOnlyList<FileDiff>>.Fail(ex.Message);
        }
    }

    private static IReadOnlyList<FileDiff> ParsePatch(Patch patch)
    {
        var files = new List<FileDiff>();
        foreach (var entry in patch)
        {
            var isBinary = entry.IsBinaryComparison;
            var hunks = isBinary ? [] : ParseHunks(entry.Patch);

            files.Add(new FileDiff(
                entry.OldPath,
                entry.Path,
                isBinary,
                entry.Status == ChangeKind.Added,
                entry.Status == ChangeKind.Deleted,
                entry.Status == ChangeKind.Renamed,
                hunks
            ));
        }
        return files;
    }

    private static IReadOnlyList<DiffHunk> ParseHunks(string patchText)
    {
        var hunks = new List<DiffHunk>();
        if (string.IsNullOrEmpty(patchText)) return hunks;

        var lines = patchText.Split('\n');
        var currentHeader = "";
        var currentLines = new List<DiffLine>();
        var oldLine = 0;
        var newLine = 0;

        foreach (var rawLine in lines)
        {
            if (rawLine.StartsWith("@@"))
            {
                if (currentLines.Count > 0)
                    hunks.Add(new DiffHunk(currentHeader, currentLines.ToList()));

                currentHeader = rawLine;
                currentLines = [];
                ParseHunkHeader(rawLine, out oldLine, out newLine);
            }
            else if (rawLine.StartsWith("+") && !rawLine.StartsWith("+++"))
            {
                currentLines.Add(new DiffLine(DiffLineType.Addition, rawLine[1..], null, newLine++));
            }
            else if (rawLine.StartsWith("-") && !rawLine.StartsWith("---"))
            {
                currentLines.Add(new DiffLine(DiffLineType.Deletion, rawLine[1..], oldLine++, null));
            }
            else if (!rawLine.StartsWith("\\") && !rawLine.StartsWith("---") && !rawLine.StartsWith("+++") && !rawLine.StartsWith("diff ") && !rawLine.StartsWith("index "))
            {
                var content = rawLine.Length > 0 ? rawLine[1..] : rawLine;
                currentLines.Add(new DiffLine(DiffLineType.Context, content, oldLine++, newLine++));
            }
        }

        if (currentLines.Count > 0)
            hunks.Add(new DiffHunk(currentHeader, currentLines));

        return hunks;
    }

    private static void ParseHunkHeader(string header, out int oldLine, out int newLine)
    {
        oldLine = 1;
        newLine = 1;
        var match = System.Text.RegularExpressions.Regex.Match(header, @"@@ -(\d+).*?\+(\d+)");
        if (!match.Success) return;
        oldLine = int.Parse(match.Groups[1].Value);
        newLine = int.Parse(match.Groups[2].Value);
    }

    public static bool IsTextFile(string path)
    {
        var ext = Path.GetExtension(path);
        return TextExtensions.Contains(ext);
    }
}
