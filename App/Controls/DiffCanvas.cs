using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Grafx.App.ViewModels;
using Grafx.Core.Diff;
using Grafx.Core.Models;

namespace Grafx.App.Controls;

public class DiffCanvas : Control
{
    private DiffViewModel? _vm;
    private IReadOnlyList<DiffLine>? _lines;
    private string _fileExtension = "";

    private const double LineHeight = 18;
    private const double LineNumWidth = 48;
    private const double FontSize = 12;

    private static readonly IBrush KeywordBrush = new SolidColorBrush(Color.Parse("#C792EA"));
    private static readonly IBrush StringBrush = new SolidColorBrush(Color.Parse("#C3E88D"));
    private static readonly IBrush CommentBrush = new SolidColorBrush(Color.Parse("#546E7A"));
    private static readonly IBrush NumberBrush = new SolidColorBrush(Color.Parse("#F78C6C"));
    private static readonly IBrush OperatorBrush = new SolidColorBrush(Color.Parse("#89DDFF"));
    private static readonly IBrush TypeBrush = new SolidColorBrush(Color.Parse("#FFCB6B"));

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _vm = DataContext as DiffViewModel;
        if (_vm is not null)
        {
            _vm.PropertyChanged += (s, args) =>
            {
                if (args.PropertyName == nameof(DiffViewModel.SelectedFile))
                    Rebuild();
            };
        }
        Rebuild();
    }

    private void Rebuild()
    {
        _lines = _vm?.GetFlatLines();
        var ext = _vm?.SelectedFile?.NewPath ?? _vm?.SelectedFile?.OldPath ?? "";
        _fileExtension = Path.GetExtension(ext);
        var h = (_lines?.Count ?? 0) * LineHeight + 8;
        Height = Math.Max(h, 100);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(new SolidColorBrush(Color.Parse("#14142A")), new Rect(Bounds.Size));

        if (_lines is null) return;

        var monoTypeface = new Typeface("Courier New, Courier, monospace");

        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i];
            var y = i * LineHeight + 2;
            var rect = new Rect(0, y, Bounds.Width, LineHeight);

            var bgColor = line.Type switch
            {
                DiffLineType.Addition => Color.Parse("#1A3D2B"),
                DiffLineType.Deletion => Color.Parse("#3D1A1A"),
                DiffLineType.Header => Color.Parse("#1A2A3D"),
                _ => Color.Parse("#14142A")
            };

            context.FillRectangle(new SolidColorBrush(bgColor), rect);

            var prefix = line.Type switch
            {
                DiffLineType.Addition => "+",
                DiffLineType.Deletion => "-",
                _ => " "
            };

            IBrush defaultFg = line.Type switch
            {
                DiffLineType.Addition => new SolidColorBrush(Color.Parse("#7EC99E")),
                DiffLineType.Deletion => new SolidColorBrush(Color.Parse("#E07070")),
                DiffLineType.Header => new SolidColorBrush(Color.Parse("#79B8FF")),
                _ => new SolidColorBrush(Color.Parse("#A0A0A0"))
            };

            if (line.OldLineNumber.HasValue || line.NewLineNumber.HasValue)
            {
                var lineNumText = $"{line.OldLineNumber?.ToString() ?? " ",4} {line.NewLineNumber?.ToString() ?? " ",4}";
                var numFt = new FormattedText(lineNumText, CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight, monoTypeface, 10,
                    new SolidColorBrush(Color.Parse("#404050")));
                context.DrawText(numFt, new Point(2, y + 2));
            }

            var contentX = line.Type == DiffLineType.Header ? 4 : LineNumWidth;

            context.DrawText(new FormattedText(prefix, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, monoTypeface, FontSize, defaultFg),
                new Point(contentX, y + 2));

            var textX = contentX + 10;
            DrawContent(context, line, textX, y, defaultFg, monoTypeface);
        }
    }

    private void DrawContent(DrawingContext context, DiffLine line, double textX, double y,
        IBrush defaultFg, Typeface typeface)
    {
        if (line.Type == DiffLineType.Header || string.IsNullOrEmpty(_fileExtension))
        {
            DrawPlain(context, line.Content, textX, y, defaultFg, typeface);
            return;
        }

        var tokens = SyntaxHighlighter.Highlight(line.Content, _fileExtension);
        if (tokens.Count == 0)
        {
            DrawPlain(context, line.Content, textX, y, defaultFg, typeface);
            return;
        }

        var x = textX;
        var pos = 0;
        foreach (var token in tokens)
        {
            if (token.Start > pos)
                x += DrawSegment(context, line.Content.Substring(pos, token.Start - pos), x, y, defaultFg, typeface);

            var tokenBrush = GetTokenBrush(token.Type, defaultFg);
            x += DrawSegment(context, line.Content.Substring(token.Start, token.Length), x, y, tokenBrush, typeface);
            pos = token.Start + token.Length;
        }

        if (pos < line.Content.Length)
            DrawSegment(context, line.Content.Substring(pos), x, y, defaultFg, typeface);
    }

    private void DrawPlain(DrawingContext context, string text, double x, double y, IBrush fg, Typeface typeface)
    {
        context.DrawText(new FormattedText(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, FontSize, fg)
        {
            MaxTextWidth = Math.Max(10, Bounds.Width - x - 4),
            MaxLineCount = 1
        }, new Point(x, y + 2));
    }

    private static double DrawSegment(DrawingContext ctx, string text, double x, double y, IBrush brush, Typeface typeface)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var ft = new FormattedText(text, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, typeface, FontSize, brush);
        ctx.DrawText(ft, new Point(x, y + 2));
        return ft.Width;
    }

    private static IBrush GetTokenBrush(TokenType type, IBrush defaultFg) => type switch
    {
        TokenType.Keyword => KeywordBrush,
        TokenType.String => StringBrush,
        TokenType.Comment => CommentBrush,
        TokenType.Number => NumberBrush,
        TokenType.Operator => OperatorBrush,
        TokenType.Type => TypeBrush,
        _ => defaultFg
    };
}
