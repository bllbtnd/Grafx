namespace Grafx.Core.Diff;

public static class WordDiff
{
    public static IReadOnlyList<(string Text, bool IsChanged)> Compute(string oldLine, string newLine)
    {
        var oldWords = Tokenize(oldLine);
        var newWords = Tokenize(newLine);

        var lcs = ComputeLcs(oldWords, newWords);
        var result = new List<(string, bool)>();

        var ni = 0;
        foreach (var common in lcs)
        {
            while (ni < newWords.Count && newWords[ni] != common)
            {
                result.Add((newWords[ni], true));
                ni++;
            }
            if (ni < newWords.Count)
            {
                result.Add((common, false));
                ni++;
            }
        }
        while (ni < newWords.Count)
        {
            result.Add((newWords[ni], true));
            ni++;
        }

        return result;
    }

    private static List<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var c in line)
        {
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                tokens.Add(c.ToString());
            }
            else
            {
                current.Append(c);
            }
        }
        if (current.Length > 0)
            tokens.Add(current.ToString());
        return tokens;
    }

    private static List<string> ComputeLcs(List<string> a, List<string> b)
    {
        var m = a.Count;
        var n = b.Count;
        if (m == 0 || n == 0) return [];
        if (m > 50 || n > 50) return [];

        var dp = new int[m + 1, n + 1];
        for (var i = 1; i <= m; i++)
            for (var j = 1; j <= n; j++)
                dp[i, j] = a[i - 1] == b[j - 1] ? dp[i - 1, j - 1] + 1 : Math.Max(dp[i - 1, j], dp[i, j - 1]);

        var lcs = new List<string>();
        var ii = m;
        var jj = n;
        while (ii > 0 && jj > 0)
        {
            if (a[ii - 1] == b[jj - 1])
            {
                lcs.Insert(0, a[ii - 1]);
                ii--;
                jj--;
            }
            else if (dp[ii - 1, jj] > dp[ii, jj - 1])
            {
                ii--;
            }
            else
            {
                jj--;
            }
        }
        return lcs;
    }
}
