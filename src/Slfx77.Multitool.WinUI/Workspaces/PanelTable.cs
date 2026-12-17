// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A column of a <see cref="PanelTable" />.</summary>
/// <param name="Name">The localized heading.</param>
/// <param name="Width">Its width, or NaN for the width the other columns leave.</param>
/// <param name="AlignsRight">Whether its values are numbers, which end at the column's right edge.</param>
public sealed record PanelTableColumn(string Name, double Width = double.NaN, bool AlignsRight = false)
{
    /// <summary>Whether its values are codes, such as hashes, which stand in letters of equal width.</summary>
    public bool Monospace { get; init; }
}

/// <summary>A short table in a side panel, such as a model's parts. A long or sortable list belongs in an item table instead.</summary>
public sealed partial class PanelTable : UserControl
{
    private const double RowHeight = 33;
    private readonly IReadOnlyList<PanelTableColumn> _columns;
    private readonly StackPanel _rows = new();

    /// <summary>Creates an empty table.</summary>
    /// <param name="columns">The columns from the left.</param>
    public PanelTable(params PanelTableColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentOutOfRangeException.ThrowIfZero(columns.Length);
        _columns = [.. columns];
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new StackPanel { Children = { Row([.. columns.Select(column => column.Name)], heading: true), _rows } };
    }

    /// <summary>Replaces the rows.</summary>
    /// <param name="rows">Each row's texts in column order. A second line in a text stands below it, muted.</param>
    public void Show(IEnumerable<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows.Children.Clear();
        foreach (var row in rows)
        {
            _rows.Children.Add(Row(row, heading: false));
        }
    }

    private Border Row(IReadOnlyList<string> texts, bool heading)
    {
        var line = new Grid { MinHeight = RowHeight - 1 };
        for (int i = 0; i < _columns.Count; i++)
        {
            var column = _columns[i];
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = double.IsNaN(column.Width) ? new GridLength(1, GridUnitType.Star) : new GridLength(column.Width) });
            if (i >= texts.Count)
            {
                continue;
            }
            string[] lines = texts[i].Split('\n', 2);
            var text = Text(lines[0], heading, muted: heading);
            if (column.Monospace && !heading)
            {
                text.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas");
            }
            FrameworkElement cell = text;
            if (lines.Length > 1)
            {
                cell = new StackPanel { Padding = new Thickness(0, 6, 0, 6), Children = { cell, Text(lines[1], heading: true, muted: true) } };
            }
            cell.HorizontalAlignment = column.AlignsRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            cell.VerticalAlignment = VerticalAlignment.Center;
            // A number before a text needs more room than one before another number.
            if (i < _columns.Count - 1)
            {
                cell.Margin = new Thickness(0, 0, column.AlignsRight && !_columns[i + 1].AlignsRight ? 20 : WorkspaceMetrics.Gap, 0);
            }
            Grid.SetColumn(cell, i);
            line.Children.Add(cell);
        }
        var row = new Border { Child = line, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        if (!heading)
        {
            AutomationProperties.SetName(row, string.Join(", ", texts.Select(text => text.ReplaceLineEndings(", "))));
        }
        return row;
    }

    private static TextBlock Text(string text, bool heading, bool muted)
    {
        var block = new TextBlock
        {
            Text = text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Style = (Style)Application.Current.Resources[muted ? "ExploreMetadataStyle" : "BodyTextBlockStyle"]
        };
        (block.TextWrapping, block.FontSize) = (TextWrapping.NoWrap, heading ? 12 : 13);
        block.IsTextTrimmedChanged += static (sender, _) => ToolTipService.SetToolTip(sender, sender.IsTextTrimmed ? sender.Text : null);
        return block;
    }
}
