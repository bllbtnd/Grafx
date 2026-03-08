using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Grafx.App.Controls;
using Grafx.App.ViewModels;

namespace Grafx.App.Views;

public partial class GraphView : UserControl
{
    public GraphView()
    {
        InitializeComponent();
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is ScrollViewer sv && this.FindControl<GraphCanvas>("Canvas") is { } canvas)
        {
            canvas.UpdateViewport(sv.Offset.Y, sv.Viewport.Height);
        }
    }
}
