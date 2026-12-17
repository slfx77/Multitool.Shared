// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One row of a <see cref="PageTable" /> with its place among the rows.</summary>
internal sealed record PageTableRow(int Index, IReadOnlyList<string> Cells);

/// <summary>Draws the rows of a <see cref="PageTable" /> that are in view and keeps their columns as wide as the heading's.</summary>
internal sealed partial class PageTableRows(IReadOnlyList<PageTableColumn> columns, Brush linkColor, Action<int, int> open) : IElementFactory
{
    private readonly Stack<Border> _free = [];
    private readonly HashSet<Border> _live = [];
    private GridLength[] _widths = [];

    /// <summary>Fills a row, reusing one that has left the view.</summary>
    public UIElement GetElement(ElementFactoryGetArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var data = (PageTableRow)args.Data;
        var row = _free.TryPop(out var free) ? free : Create();
        var line = (Grid)row.Child;
        Lay(line, _widths);
        for (int at = 0; at < columns.Count; at++)
        {
            var cell = (TextBlock)line.Children[at];
            string text = at < data.Cells.Count ? data.Cells[at] : string.Empty;
            int column = at;
            if (columns[at].IsLink && text.Length > 0)
            {
                LinkText.Show(cell, text, linkColor, () => open(data.Index, column));
            }
            else
            {
                cell.Text = text;
            }
        }
        AutomationProperties.SetName(row, string.Join(", ", data.Cells));
        _live.Add(row);
        return row;
    }

    /// <summary>Keeps a row that has left the view.</summary>
    public void RecycleElement(ElementFactoryRecycleArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Element is not Border row || !_live.Remove(row))
        {
            return;
        }
        _free.Push(row);
    }

    /// <summary>Gives the rows new column widths.</summary>
    internal void Lay(GridLength[] widths)
    {
        _widths = widths;
        foreach (var row in _live)
        {
            Lay((Grid)row.Child, widths);
        }
    }

    internal static void Lay(Grid line, GridLength[] widths)
    {
        if (line.ColumnDefinitions.Count != widths.Length)
        {
            line.ColumnDefinitions.Clear();
            foreach (var width in widths)
            {
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            }
            return;
        }
        for (int at = 0; at < widths.Length; at++)
        {
            if (line.ColumnDefinitions[at].Width != widths[at])
            {
                line.ColumnDefinitions[at].Width = widths[at];
            }
        }
    }

    // A number before a text needs more room than one before another number.
    internal static Thickness CellMargin(IReadOnlyList<PageTableColumn> columns, int at) => new(WorkspaceMetrics.Inset, 6,
        columns[at].AlignsRight && at < columns.Count - 1 && !columns[at + 1].AlignsRight ? 20 : WorkspaceMetrics.Inset, 6);

    private Border Create()
    {
        var line = new Grid();
        for (int at = 0; at < columns.Count; at++)
        {
            var cell = new TextBlock
            {
                Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"],
                Margin = CellMargin(columns, at),
                HorizontalAlignment = columns[at].AlignsRight ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            Grid.SetColumn(cell, at);
            line.Children.Add(cell);
        }
        return new Border { Child = line, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
    }
}
