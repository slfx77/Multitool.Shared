// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The cells that show a table's shape. In a tree (<see cref="TableExpansion.Rows" />) the cell of the column that
///     names the row takes the row's indent, a chevron that expands or collapses it and, in a table with a check column,
///     the row's check box, in that order, as BMT's and OTV's trees draw a row; a row that cannot expand keeps the
///     chevron's room, so names line up as in a TreeView. In a list in sections (<see cref="TableExpansion.Groups" />)
///     a section header row is one cell across the row: its check box, then a button holding the section's title and,
///     at the right end, the chevron, that expands or collapses the section.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     The chevron glyphs are the Shared rows' (<c>ThumbnailGroup.ExpansionGlyph</c>): pointing right while collapsed
///     and down while expanded. A click hands the row the cell shows to the expansion, which checks that it is still
///     shown. Use on the UI thread.
/// </remarks>
internal sealed class ItemTableTreeCells<TRow> where TRow : class
{
    private const string CollapsedGlyph = "";
    private const double CheckGap = 8;
    private const string ExpandedGlyph = "";

    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly TableExpansion _expansion;
    private readonly bool _hasChecks;
    private readonly LocalizationController _localization;
    private readonly string _prefix;
    private readonly ITableRows<TRow> _rows;
    private readonly ItemTableStyles _styles;
    private readonly Action<TableRow<TRow>> _toggle;
    private double? _checkWidth;
    private double? _expanderWidth;

    /// <summary>Creates the shape cells of one binding.</summary>
    /// <param name="rows">The source of section details.</param>
    /// <param name="options">The table's options: its expansion and whether it has checks.</param>
    /// <param name="styles">The table's look.</param>
    /// <param name="checks">The check cells, which supply a section header's check box.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The table's automation identity.</param>
    /// <param name="toggle">Expands a collapsed row or collapses an expanded one.</param>
    internal ItemTableTreeCells(ITableRows<TRow> rows, TableOptions options, ItemTableStyles styles,
        ItemTableCheckCells<TRow> checks, LocalizationController localization, string prefix, Action<TableRow<TRow>> toggle)
    {
        _rows = rows;
        _expansion = options.Expansion;
        _hasChecks = options.Checks != TableCheckMode.None;
        _styles = styles;
        _checks = checks;
        _localization = localization;
        _prefix = prefix;
        _toggle = toggle;
    }

    /// <summary>Whether the naming cell of every row carries an indent and a chevron: in a tree.</summary>
    internal bool WrapsNameCell => _expansion == TableExpansion.Rows;

    /// <summary>Whether rows tell assistive technology their level: in a tree and in a list in sections.</summary>
    internal bool ShowsLevels => _expansion != TableExpansion.None;

    /// <summary>Whether a shown row is a section header, drawn as one cell across the row.</summary>
    /// <param name="row">The shown row, or null.</param>
    internal bool IsHeader(TableRow<TRow>? row) => IsSectionHeader(_expansion, row);

    /// <summary>
    ///     Whether a shown row is a section header: a root of a list in sections. It is not an item, as the gallery's
    ///     group header is not: the user never selects or activates it, and it has no row menu.
    /// </summary>
    /// <param name="expansion">The table's expansion.</param>
    /// <param name="row">The shown row, or null.</param>
    internal static bool IsSectionHeader(TableExpansion expansion, TableRow<TRow>? row) =>
        expansion == TableExpansion.Groups && row is { Depth: 0 };

    /// <summary>
    ///     The room a tree row's indent, chevron and check box take before its name, for fitting the naming column.
    /// </summary>
    /// <param name="row">A shown row.</param>
    /// <param name="withCheck">Whether the naming cell carries the row's check box.</param>
    /// <returns>The width in DIPs; 0 outside a tree.</returns>
    internal double LeadingWidth(TableRow<TRow> row, bool withCheck)
    {
        if (!WrapsNameCell)
        {
            return 0;
        }

        // The styles fix the button's and the check box's widths and margins, so they are read without a layout.
        var leading = row.Depth * _styles.IndentWidth +
                      (_expanderWidth ??= FixedWidth(new Button { Style = _styles.ExpanderButton }));
        if (withCheck && ItemTableCheckCells<TRow>.ShowsBox(row))
        {
            leading += CheckGap + (_checkWidth ??= FixedWidth(new CheckBox { Style = _styles.CheckBox }));
        }

        return leading;
    }

    /// <summary>
    ///     Wraps the naming cell of a tree row with the chevron before it, and the row's check box between the two when
    ///     the table has a check column.
    /// </summary>
    /// <param name="inner">The naming column's own cell.</param>
    /// <param name="check">The row's check cell, or null.</param>
    /// <returns>The tree cell.</returns>
    internal FrameworkElement Wrap(FrameworkElement inner, Border? check)
    {
        var glyph = new FontIcon { Style = _styles.ChevronGlyph, Glyph = CollapsedGlyph };
        var button = new Button { Style = _styles.ExpanderButton, Content = glyph };
        AutomationProperties.SetAutomationId(button, _prefix + ".Expander");
        button.Click += Toggle_Click;
        var cell = new Grid { Tag = new TreeCell(button, glyph, check, inner) };
        cell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        cell.Children.Add(button);
        if (check is not null)
        {
            check.Margin = new Thickness(0, 0, CheckGap, 0);
            Grid.SetColumn(check, 1);
            cell.Children.Add(check);
        }

        Grid.SetColumn(inner, 2);
        cell.Children.Add(inner);
        return cell;
    }

    /// <summary>The column's own cell inside a tree cell, or the cell itself.</summary>
    /// <param name="cell">A row cell.</param>
    internal static FrameworkElement Inner(FrameworkElement cell) =>
        cell is Grid { Tag: TreeCell parts } ? parts.Inner : cell;

    /// <summary>Shows a tree row's indent, chevron and check box in its wrapped naming cell.</summary>
    /// <param name="cell">A cell from <see cref="Wrap" />; any other cell is left alone.</param>
    /// <param name="row">The shown row.</param>
    /// <param name="name">The row's name, for the chevron's and the check box's accessible names.</param>
    internal void ShowTreeCell(FrameworkElement cell, TableRow<TRow> row, string name)
    {
        if (cell is not Grid { Tag: TreeCell parts } grid)
        {
            return;
        }

        if (parts.Check is { } check)
        {
            ItemTableCheckCells<TRow>.ShowRowCell(check, row, name);
        }

        grid.Padding = new Thickness(row.Depth * _styles.IndentWidth, 0, 0, 0);
        var expandable = row.CanExpand;
        parts.Glyph.Glyph = row.IsExpanded ? ExpandedGlyph : CollapsedGlyph;
        parts.Button.Opacity = expandable ? 1 : 0;
        parts.Button.IsHitTestVisible = expandable;
        AutomationProperties.SetAccessibilityView(parts.Button,
            expandable ? AccessibilityView.Content : AccessibilityView.Raw);
        _localization.Bind(parts.Button, AutomationProperties.NameProperty,
            row.IsExpanded ? "Table.Collapse" : "Table.Expand", name);
    }

    /// <summary>A section header row's one cell: its check box when the table has checks, then its button.</summary>
    /// <returns>The cell; the row factory spans it across every column.</returns>
    internal Grid CreateHeader()
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var check = _hasChecks ? _checks.CreateRowCell() : null;
        if (check is not null)
        {
            check.Margin = new Thickness(0, 0, CheckGap, 0);
            header.Children.Add(check);
        }

        var glyph = new FontIcon { Style = _styles.ChevronGlyph, Glyph = CollapsedGlyph };
        var title = new TextBlock { Style = _styles.GroupTitle, Foreground = _styles.StatusWorking };
        var detail = new TextBlock { Style = _styles.MinorCell, MaxLines = 1, Visibility = Visibility.Collapsed };
        var labels = new Grid { ColumnSpacing = 12, VerticalAlignment = VerticalAlignment.Center };
        labels.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        labels.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(detail, 1);
        labels.Children.Add(title);
        labels.Children.Add(detail);
        // A long title ends in an ellipsis inside the row instead of running past its edge.
        labels.SizeChanged += (_, args) => title.MaxWidth = args.NewSize.Width;
        // The arrow stands at the right end, as in a panel's section heading, so the title starts on the columns' line.
        var content = new Grid { ColumnSpacing = 8 };
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(glyph, 1);
        content.Children.Add(labels);
        content.Children.Add(glyph);
        var button = new Button { Style = _styles.GroupHeaderButton, Content = content };
        AutomationProperties.SetAutomationId(button, _prefix + ".GroupHeader");
        button.Click += Toggle_Click;
        Grid.SetColumn(button, 1);
        header.Children.Add(button);
        header.Tag = new GroupHeader(check, button, glyph, title, detail);
        return header;
    }

    /// <summary>Shows a section header row: its check, title, detail, chevron and tooltip.</summary>
    /// <param name="cell">A cell from <see cref="CreateHeader" />; any other cell is left alone.</param>
    /// <param name="row">The shown header row.</param>
    /// <param name="name">The section's title: the naming column's text for the row.</param>
    /// <param name="tip">The naming column's tooltip for the row, or null.</param>
    internal void ShowHeader(FrameworkElement cell, TableRow<TRow> row, string name, string? tip)
    {
        if (cell is not Grid { Tag: GroupHeader parts })
        {
            return;
        }

        if (parts.Check is { } check)
        {
            ItemTableCheckCells<TRow>.ShowRowCell(check, row, name);
        }

        parts.Title.Text = name;
        var detail = _rows.GroupDetail(row.Item);
        var hasDetail = !string.IsNullOrWhiteSpace(detail);
        parts.Detail.Text = detail ?? string.Empty;
        parts.Detail.Visibility = hasDetail ? Visibility.Visible : Visibility.Collapsed;
        parts.Glyph.Glyph = row.IsExpanded ? ExpandedGlyph : CollapsedGlyph;
        parts.Glyph.Visibility = row.CanExpand ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(parts.Button, hasDetail ? $"{name}, {detail}" : name);
        _localization.Bind(parts.Button, AutomationProperties.HelpTextProperty,
            row.IsExpanded ? "Table.Collapse" : "Table.Expand", name);
        if (tip is { Length: > 0 })
        {
            ToolTipService.SetToolTip(parts.Button, tip);
        }
        else
        {
            parts.Button.ClearValue(ToolTipService.ToolTipProperty);
        }
    }

    /// <summary>The width and side margins a style fixes on an element that is not laid out.</summary>
    /// <param name="probe">An element whose style sets its width.</param>
    private static double FixedWidth(FrameworkElement probe) => probe.Width + probe.Margin.Left + probe.Margin.Right;

    /// <summary>Expands or collapses the row whose chevron or section header was clicked.</summary>
    /// <param name="sender">The chevron or header button, whose data is the shown row.</param>
    /// <param name="args">Unused.</param>
    private void Toggle_Click(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement { DataContext: TableRow<TRow> row })
        {
            _toggle(row);
        }
    }

    /// <summary>The parts of a tree row's naming cell.</summary>
    /// <param name="Button">The chevron button.</param>
    /// <param name="Glyph">The chevron glyph.</param>
    /// <param name="Check">The row's check cell, or null in a table without a check column.</param>
    /// <param name="Inner">The naming column's own cell.</param>
    private sealed record TreeCell(Button Button, FontIcon Glyph, Border? Check, FrameworkElement Inner);

    /// <summary>The parts of a section header row.</summary>
    /// <param name="Check">The check cell, or null in a table without checks.</param>
    /// <param name="Button">The button across the row.</param>
    /// <param name="Glyph">The chevron glyph.</param>
    /// <param name="Title">The section's title.</param>
    /// <param name="Detail">The optional second line below the title.</param>
    private sealed record GroupHeader(Border? Check, Button Button, FontIcon Glyph, TextBlock Title, TextBlock Detail);
}
