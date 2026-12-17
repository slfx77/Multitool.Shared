// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A short table of figures in a side pane: a title, a heading row, and rows of one name with its numbers.</summary>
/// <remarks>It has no order or selection of its own; long or interactive data belongs in a table control.</remarks>
public sealed partial class FigureTable : UserControl
{
    private const double HeadHeight = 34;
    private const double RowHeight = 33;

    /// <summary>Composes the table.</summary>
    /// <param name="title">The localized title.</param>
    /// <param name="columns">The localized headings, the name's first.</param>
    /// <param name="rows">The cells in column order; a short row leaves the rest empty.</param>
    public FigureTable(string title, IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentOutOfRangeException.ThrowIfZero(columns.Count);
        var grid = new Grid { ColumnSpacing = 20 };
        for (int column = 0; column < columns.Count; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = column == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }
        Add(grid, columns, HeadHeight, columns, isHead: true);
        foreach (var row in rows)
        {
            Add(grid, row, RowHeight, columns, isHead: false);
        }

        var name = WorkspacePane.Title(title);
        AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level2);
        var head = new Grid { Style = (Style)Application.Current.Resources["WorkspaceBarStyle"], Children = { name } };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new StackPanel { Children = { head, grid } };
        AutomationProperties.SetName(this, title);
    }

    private static void Add(Grid grid, IReadOnlyList<string> cells, double height, IReadOnlyList<string> columns, bool isHead)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(height) });
        var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        if (isHead)
        {
            line.Paint(Border.BackgroundProperty, "ExploreBarBrush");
        }
        Grid.SetRow(line, row);
        Grid.SetColumnSpan(line, columns.Count);
        grid.Children.Add(line);
        for (int column = 0; column < columns.Count && column < cells.Count; column++)
        {
            bool first = column == 0, last = column == columns.Count - 1;
            var text = new TextBlock
            {
                Text = cells[column],
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = first ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                Margin = new Thickness(first ? WorkspaceMetrics.Inset : 0, 0, last ? WorkspaceMetrics.Inset : 0, 1),
                IsTextSelectionEnabled = !isHead
            };
            if (isHead)
            {
                text.FontWeight = FontWeights.SemiBold;
                text.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
            }
            else if (!first)
            {
                AutomationProperties.SetName(text, $"{cells[0]}, {columns[column]}: {cells[column]}");
            }
            Grid.SetRow(text, row);
            Grid.SetColumn(text, column);
            grid.Children.Add(text);
        }
    }
}
