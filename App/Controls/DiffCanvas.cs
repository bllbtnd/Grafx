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

    private const double LineHeight = 18;
    private const double LineNumWidth = 48;
    private const double FontSize = 12;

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
                DiffLineType.Header => " ",
                _ => " "
            };

            var fgColor = line.Type switch
            {
                DiffLineType.Addition => Color.Parse("#7EC99E"),
                DiffLineType.Deletion => Color.Parse("#E07070"),
                DiffLineType.Header => Color.Parse("#79B8FF"),
                _ => Color.Parse("#A0A0A0")
            };

            if (line.OldLineNumber.HasValue || line.NewLineNumber.HasValue)
            {
                var lineNumText = $"{line.OldLineNumber?.ToString() ?? " ",4} {line.NewLineNumber?.ToString() ?? " ",4}";
                var numFt = new FormattedText(lineNumText,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    monoTypeface,
                    10,
                    new SolidColorBrush(Color.Parse("#404050")));
                context.DrawText(numFt, new Point(2, y + 2));
            }

            var contentX = line.Type == DiffLineType.Header ? 4 : LineNumWidth;

            context.DrawText(new FormattedText(prefix,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                monoTypeface, FontSize,
                new SolidColorBrush(fgColor)), new Point(contentX, y + 2));

            var textOffsetX = contentX + 10;
            context.DrawText(new FormattedText(line.Content,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                monoTypeface, FontSize,
                new SolidColorBrush(fgColor))
            {
                MaxTextWidth = Math.Max(10, Bounds.Width - textOffsetX - 4),
                MaxLineCount = 1
            }, new Point(textOffsetX, y + 2));
        }
    }
}
