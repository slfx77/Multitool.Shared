// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A middle pane with the open item's name over a reader that fills the rest, such as a byte view or a text.</summary>
public sealed partial class ReaderPane : UserControl
{
    private readonly PaneHeading _heading = new();

    /// <summary>Composes the pane.</summary>
    /// <param name="reader">The reader. It scrolls by itself.</param>
    /// <param name="commands">Commands for the open item, at the end of its name's line.</param>
    public ReaderPane(UIElement reader, params UIElement[] commands)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(commands);
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
        foreach (var command in commands)
        {
            line.Children.Add(command);
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        var pane = new WorkspacePane { Header = commands.Length == 0 ? _heading : ModelStage.Head(_heading, line), Body = reader };
        pane.UseCanvas();
        Content = pane;
    }

    /// <summary>Names the open item.</summary>
    /// <param name="name">The item's name or identity.</param>
    /// <param name="caption">Where it comes from, or null.</param>
    public void ShowName(string name, string? caption = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        _heading.Show(name, caption);
        ToolTipService.SetToolTip(_heading, name.Length == 0 ? null : name);
    }
}
