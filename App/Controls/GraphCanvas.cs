using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Grafx.App.ViewModels;
using Grafx.Core.Models;

namespace Grafx.App.Controls;

public class GraphCanvas : Control
{
    private GraphViewModel? _vm;
    private double _viewportTop;
    private double _viewportHeight;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _vm = DataContext as GraphViewModel;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_vm is null) return;

        var pos = e.GetPosition(this);
        var row = (int)(pos.Y / GraphViewModel.RowHeight);
        var rowClamped = Math.Max(0, Math.Min(row, _vm.TotalCommits - 1));
        var commit = _vm.GetVisibleCommits(rowClamped, rowClamped).FirstOrDefault();
        if (commit is not null)
        {
            _vm.SelectCommit(commit);
            InvalidateVisual();
        }
    }

    public void UpdateViewport(double top, double height)
    {
        _viewportTop = top;
        _viewportHeight = height;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (_vm is null || _vm.VisibleCommits is null) return;

        var bounds = Bounds;
        context.FillRectangle(new SolidColorBrush(Color.Parse("#12121C")), new Rect(bounds.Size));

        var (start, end) = _vm.GetVisibleRows(_viewportTop, _viewportHeight > 0 ? _viewportHeight : bounds.Height);

        DrawEdges(context, start, end);
        DrawCommits(context, start, end);
    }

    private void DrawEdges(DrawingContext context, int start, int end)
    {
        if (_vm is null) return;

        foreach (var edge in _vm.GetVisibleEdges(start, end))
        {
            var color = Color.Parse(_vm.GetLaneColor(edge.ColorIndex));
            var pen = new Pen(new SolidColorBrush(color) { Opacity = 0.8 }, 1.5);

            var fromX = GetLaneX(edge.FromLane);
            var fromY = GetRowY(edge.FromRow);
            var toX = GetLaneX(edge.ToLane);
            var toY = GetRowY(edge.ToRow);

            if (edge.FromLane == edge.ToLane)
            {
                context.DrawLine(pen, new Point(fromX, fromY), new Point(toX, toY));
            }
            else
            {
                var elbowY = fromY + GraphViewModel.RowHeight;
                var fig = new PathFigure { StartPoint = new Point(fromX, fromY), IsClosed = false };

                if (toY <= elbowY)
                {
                    fig.Segments!.Add(new BezierSegment
                    {
                        Point1 = new Point(fromX, fromY + GraphViewModel.RowHeight * 0.5),
                        Point2 = new Point(toX, toY - GraphViewModel.RowHeight * 0.5),
                        Point3 = new Point(toX, toY)
                    });
                }
                else
                {
                    fig.Segments!.Add(new BezierSegment
                    {
                        Point1 = new Point(fromX, fromY + GraphViewModel.RowHeight * 0.4),
                        Point2 = new Point(toX, elbowY - GraphViewModel.RowHeight * 0.4),
                        Point3 = new Point(toX, elbowY)
                    });
                    fig.Segments.Add(new LineSegment { Point = new Point(toX, toY) });
                }

                var geo = new PathGeometry { Figures = new PathFigures { fig } };
                context.DrawGeometry(null, pen, geo);
            }
        }
    }

    private void DrawCommits(DrawingContext context, int start, int end)
    {
        if (_vm is null) return;

        foreach (var commit in _vm.GetVisibleCommits(start, end))
        {
            var x = GetLaneX(commit.Lane);
            var y = GetRowY(commit.Row);
            var color = Color.Parse(_vm.GetLaneColor(commit.Lane));

            var isSelected = _vm.SelectedCommit?.Sha == commit.Sha;
            var r = GraphViewModel.NodeRadius;

            var brush = new SolidColorBrush(color);
            var pen = new Pen(new SolidColorBrush(Colors.White) { Opacity = 0.6 }, 1);

            if (isSelected)
            {
                context.DrawEllipse(new SolidColorBrush(Colors.White), new Pen(brush, 2),
                    new Point(x, y), r + 2, r + 2);
            }

            context.DrawEllipse(brush, pen, new Point(x, y), r, r);

            if (commit.IsHead)
            {
                context.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.Gold), 1.5),
                    new Point(x, y), r + 3, r + 3);
            }

            var textX = GetTextStartX();
            var maxWidth = Math.Max(10, Bounds.Width - textX - 8);

            DrawBranchTags(context, commit, textX, y, ref maxWidth);
            DrawCommitText(context, commit, textX, y, isSelected);
        }
    }

    private void DrawBranchTags(DrawingContext context, CommitNode commit, double x, double y, ref double maxWidth)
    {
        var offsetX = x;
        foreach (var name in commit.BranchNames.Take(3))
        {
            var ft = new FormattedText(name,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                10,
                Brushes.White);

            var tagW = ft.Width + 8;
            var tagRect = new Rect(offsetX, y - 8, tagW, 16);
            context.FillRectangle(new SolidColorBrush(Color.Parse("#4A9EF5")) { Opacity = 0.7 }, tagRect, 3);
            context.DrawText(ft, new Point(offsetX + 4, y - 7));
            offsetX += tagW + 4;
        }

        foreach (var name in commit.TagNames.Take(2))
        {
            var ft = new FormattedText(name,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                10,
                Brushes.White);

            var tagW = ft.Width + 8;
            var tagRect = new Rect(offsetX, y - 8, tagW, 16);
            context.FillRectangle(new SolidColorBrush(Color.Parse("#7ED321")) { Opacity = 0.7 }, tagRect, 3);
            context.DrawText(ft, new Point(offsetX + 4, y - 7));
            offsetX += tagW + 4;
        }

        maxWidth -= (offsetX - x);
        x = offsetX;
    }

    private void DrawCommitText(DrawingContext context, CommitNode commit, double x, double y, bool isSelected)
    {
        var tagOffset = (commit.BranchNames.Length + commit.TagNames.Length) > 0
            ? (commit.BranchNames.Take(3).Sum(n => n.Length * 7.2 + 12) +
               commit.TagNames.Take(2).Sum(n => n.Length * 7.2 + 12))
            : 0;
        var textX = x + tagOffset;

        var shaFt = new FormattedText(commit.ShortSha,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Courier New"),
            10,
            new SolidColorBrush(Color.Parse("#606080")));

        var timeFt = new FormattedText(commit.AuthorDate.ToString("MMM dd"),
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            10,
            new SolidColorBrush(Color.Parse("#505060")));

        var shaX = Bounds.Width - shaFt.Width - 8;
        var timeX = shaX - timeFt.Width - 10;
        var rightEdge = timeX - 8;

        var maxW = Math.Max(10, rightEdge - textX);
        IBrush foreground = isSelected ? Brushes.White : new SolidColorBrush(Color.Parse("#D0D0E0"));

        var ft = new FormattedText(commit.Message,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            12,
            foreground)
        {
            MaxTextWidth = maxW,
            MaxLineCount = 1
        };
        context.DrawText(ft, new Point(textX, y - 7));

        context.DrawText(shaFt, new Point(shaX, y - 6));
        context.DrawText(timeFt, new Point(timeX, y - 6));
    }

    private double GetLaneX(int lane) =>
        GraphViewModel.LaneWidth * lane + GraphViewModel.LaneWidth / 2;

    private double GetRowY(int row) =>
        row * GraphViewModel.RowHeight + GraphViewModel.RowHeight / 2;

    private double GetTextStartX() =>
        (_vm?.LaneCount ?? 1) * GraphViewModel.LaneWidth + 8;
}
