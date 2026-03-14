using System.Text.RegularExpressions;

namespace Grafx.Core.Diff;

public enum TokenType { Default, Keyword, String, Comment, Number, Operator, Type }

public record SyntaxToken(int Start, int Length, TokenType Type);

public static class SyntaxHighlighter
{
    private static readonly string[] CSharpKeywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch",
        "char", "checked", "class", "const", "continue", "decimal", "default",
        "delegate", "do", "double", "else", "enum", "event", "explicit",
        "extern", "false", "finally", "fixed", "float", "for", "foreach",
        "goto", "if", "implicit", "in", "int", "interface", "internal", "is",
        "lock", "long", "namespace", "new", "null", "object", "operator", "out",
        "override", "params", "private", "protected", "public", "readonly",
        "record", "ref", "return", "sbyte", "sealed", "short", "sizeof",
        "stackalloc", "static", "string", "struct", "switch", "this", "throw",
        "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe",
        "ushort", "using", "var", "virtual", "void", "volatile", "while",
        "async", "await", "when", "yield", "init", "required", "file", "with"
    ];

    private static readonly string[] JavaScriptKeywords =
    [
        "break", "case", "catch", "class", "const", "continue", "debugger",
        "default", "delete", "do", "else", "export", "extends", "false",
        "finally", "for", "function", "if", "import", "in", "instanceof",
        "let", "new", "null", "of", "return", "super", "switch", "this",
        "throw", "true", "try", "typeof", "undefined", "var", "void",
        "while", "with", "yield", "async", "await", "from", "as", "type",
        "interface", "enum", "implements", "abstract", "readonly"
    ];

    private static readonly HashSet<string> CSharpKeywordSet = new(CSharpKeywords);
    private static readonly HashSet<string> JsKeywordSet = new(JavaScriptKeywords);

    public static IReadOnlyList<SyntaxToken> Highlight(string line, string fileExtension)
    {
        return fileExtension.ToLowerInvariant() switch
        {
            ".cs" => HighlightCStyle(line, CSharpKeywordSet),
            ".js" or ".ts" or ".jsx" or ".tsx" => HighlightCStyle(line, JsKeywordSet),
            ".java" or ".kt" => HighlightCStyle(line, CSharpKeywordSet),
            ".py" => HighlightPython(line),
            ".json" => HighlightJson(line),
            _ => []
        };
    }

    private static IReadOnlyList<SyntaxToken> HighlightCStyle(string line, HashSet<string> keywords)
    {
        var tokens = new List<SyntaxToken>();
        var i = 0;
        while (i < line.Length)
        {
            if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/')
            {
                tokens.Add(new SyntaxToken(i, line.Length - i, TokenType.Comment));
                break;
            }
            if (line[i] == '"' || line[i] == '\'')
            {
                var q = line[i];
                var start = i++;
                while (i < line.Length && (line[i] != q || (i > 0 && line[i - 1] == '\\')))
                    i++;
                if (i < line.Length) i++;
                tokens.Add(new SyntaxToken(start, i - start, TokenType.String));
                continue;
            }
            if (char.IsLetter(line[i]) || line[i] == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;
                var word = line.Substring(start, i - start);
                if (keywords.Contains(word))
                    tokens.Add(new SyntaxToken(start, i - start, TokenType.Keyword));
                else if (word.Length > 0 && char.IsUpper(word[0]))
                    tokens.Add(new SyntaxToken(start, i - start, TokenType.Type));
                continue;
            }
            if (char.IsDigit(line[i]))
            {
                var start = i;
                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.' || line[i] == 'x' || line[i] == 'f'))
                    i++;
                tokens.Add(new SyntaxToken(start, i - start, TokenType.Number));
                continue;
            }
            i++;
        }
        return tokens;
    }

    private static IReadOnlyList<SyntaxToken> HighlightPython(string line)
    {
        var pyKeywords = new HashSet<string>
        {
            "and", "as", "assert", "async", "await", "break", "class", "continue",
            "def", "del", "elif", "else", "except", "False", "finally", "for",
            "from", "global", "if", "import", "in", "is", "lambda", "None",
            "nonlocal", "not", "or", "pass", "raise", "return", "True", "try",
            "while", "with", "yield"
        };
        return HighlightCStyle(line.Replace('#', '/').Replace('#', '/'), pyKeywords);
    }

    private static IReadOnlyList<SyntaxToken> HighlightJson(string line)
    {
        var tokens = new List<SyntaxToken>();
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '"')
            {
                var start = i++;
                while (i < line.Length && line[i] != '"')
                    i++;
                if (i < line.Length) i++;
                tokens.Add(new SyntaxToken(start, i - start, TokenType.String));
                continue;
            }
            if (char.IsDigit(line[i]) || (line[i] == '-' && i + 1 < line.Length && char.IsDigit(line[i + 1])))
            {
                var start = i;
                if (line[i] == '-') i++;
                while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.' || line[i] == 'e' || line[i] == 'E'))
                    i++;
                tokens.Add(new SyntaxToken(start, i - start, TokenType.Number));
                continue;
            }
            if (i + 4 <= line.Length && (line.Substring(i, 4) == "true" || line.Substring(i, 5 <= line.Length - i ? 5 : 0) == "false" || line.Substring(i, 4) == "null"))
            {
                var end = i;
                while (end < line.Length && char.IsLetter(line[end])) end++;
                tokens.Add(new SyntaxToken(i, end - i, TokenType.Keyword));
                i = end;
                continue;
            }
            i++;
        }
        return tokens;
    }
}
