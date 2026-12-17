// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The header's cells, built from the shown columns: a sort button with its caption and direction glyph for a
///     sortable column, a plain caption for one that does not sort, and the check-all box (or nothing) for the check
///     column. The column geometry and resize handles are <see cref="ItemTableColumns{TRow}" />'s.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     BMT's Details header (BMT AssetBrowserTab.xaml:231-320; AssetGalleryTable.cs UpdateIndicators): the chevron glyph
///     shows on the sorted column only, up for ascending and down for descending, and each sort button states its sort
///     to assistive technology. A number, size or duration caption sits at its column's right edge, over its cells.
///     Use on the UI thread.
/// </remarks>
internal sealed class ItemTableHeader<TRow> where TRow : class
{
    private const string AscendingGlyph = "\uE70E";
    private const string DescendingGlyph = "\uE70D";
    private const double SortGlyphAllowance = 18;
    private const double GapGlyphWidth = 10;

    private readonly List<FrameworkElement> _cells = [];
    private readonly ItemTableCheckCells<TRow> _checks;
    private readonly LocalizationController _localization;
    private readonly Action<string> _sort;
    private readonly Dictionary<string, (Button Button, FontIcon Glyph, string CaptionKey, bool InGap)> _sortable =
        new(StringComparer.Ordinal);
    private readonly ItemTableStyles _styles;

    /// <summary>Creates the header strip with no cells.</summary>
    /// <param name="styles">The table's look.</param>
    /// <param name="localization">The window's localization; captions are catalog keys.</param>
    /// <param name="checks">The check cells, which supply the check-all box.</param>
    /// <param name="sort">Applies a header activation to the column with this identity.</param>
    /// <param name="prefix">The table's automation identity.</param>
    internal ItemTableHeader(ItemTableStyles styles, LocalizationController localization,
        ItemTableCheckCells<TRow> checks, Action<string> sort, string prefix)
    {
        _styles = styles;
        _localization = localization;
        _checks = checks;
        _sort = sort;
        Prefix = prefix;
        Strip = new Grid { Style = styles.HeaderGrid };
        AutomationProperties.SetAutomationId(Strip, prefix + ".Header");
    }

    /// <summary>The room after a right-aligned column.</summary>
    /// <param name="beforeText">Whether a left-aligned column follows, which needs more.</param>
    internal static Thickness NumberMargin(bool beforeText) => new(0, 0, beforeText ? 20 : 10, 0);

    /// <summary>The header strip; the gallery shows it above the rows in List mode.</summary>
    internal Grid Strip { get; }

    /// <summary>The table's automation identity.</summary>
    internal string Prefix { get; }

    /// <summary>Replaces the cells with one per shown column; the sort glyphs wait for <see cref="ShowSort" />.</summary>
    /// <param name="shown">The shown columns in display order.</param>
    internal void Build(IReadOnlyList<TableColumn<TRow>> shown)
    {
        Clear();
        for (var index = 0; index < shown.Count; index++)
        {
            var column = shown[index];
            FrameworkElement? cell;
            if (column.Kind == TableColumnKind.Check)
            {
                cell = _checks.CreateHeaderCell();
            }
            else if (column.CanSort)
            {
                cell = SortButton(column);
            }
            else
            {
                cell = Caption(column);
            }

            if (cell is null)
            {
                continue;
            }

            if (column.IsRightAligned)
            {
                cell.Margin = index < shown.Count - 1 ? NumberMargin(!shown[index + 1].IsRightAligned) : default;
            }
            Grid.SetColumn(cell, index);
            Strip.Children.Add(cell);
            _cells.Add(cell);
        }
    }

    /// <summary>Shows the direction glyph on the sorted column only and states every button's sort.</summary>
    /// <param name="sort">The sort in effect.</param>
    internal void ShowSort(TableSort sort)
    {
        foreach (var (id, (button, glyph, captionKey, _)) in _sortable)
        {
            var active = StringComparer.Ordinal.Equals(sort.ColumnId, id);
            glyph.Glyph = sort.Ascending ? AscendingGlyph : DescendingGlyph;
            glyph.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            if (active)
            {
                _localization.Bind(button, AutomationProperties.HelpTextProperty,
                    sort.Ascending ? "Table.SortedAscending" : "Table.SortedDescending");
            }
            else
            {
                _localization.Bind(button, AutomationProperties.HelpTextProperty, "Table.SortBy",
                    new ResourceArgument(captionKey));
            }
        }
    }

    /// <summary>The header cell's desired width in one column, with room for a hidden sort glyph.</summary>
    /// <param name="index">The column.</param>
    /// <returns>The width in DIPs, with the cell's margin; 0 for an empty header cell.</returns>
    internal double MeasureCell(int index)
    {
        var width = 0d;
        foreach (var cell in _cells)
        {
            if (Grid.GetColumn(cell) != index)
            {
                continue;
            }

            cell.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var cellWidth = cell.DesiredSize.Width;
            if (cell is Button { Tag: string id } && _sortable.TryGetValue(id, out var entry) &&
                !entry.InGap && entry.Glyph.Visibility != Visibility.Visible)
            {
                cellWidth += SortGlyphAllowance;
            }

            width = Math.Max(width, cellWidth);
        }

        return width;
    }

    /// <summary>Removes every cell and its handlers; the strip itself stays with the gallery.</summary>
    internal void Clear()
    {
        foreach (var (button, _, _, _) in _sortable.Values)
        {
            button.Click -= SortButton_Click;
        }

        _sortable.Clear();
        _checks.ReleaseHeaderCell();
        foreach (var cell in _cells)
        {
            Strip.Children.Remove(cell);
        }

        _cells.Clear();
    }

    /// <summary>A sortable column's button: its caption and the hidden direction glyph, BMT's header look.</summary>
    /// <param name="column">A sortable column.</param>
    private Button SortButton(TableColumn<TRow> column)
    {
        var alignment = column.IsRightAligned ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var caption = new TextBlock { Style = _styles.Caption };
        _localization.Bind(caption, TextBlock.TextProperty, column.CaptionKey);
        var glyph = new FontIcon { Style = _styles.SortGlyph, Glyph = AscendingGlyph };
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        content.Children.Add(caption);
        if (column.IsRightAligned)
        {
            // Numbers leave a gap before their column: the glyph stands there, so it neither widens the column nor moves the caption.
            glyph.Width = GapGlyphWidth;
            glyph.Margin = new Thickness(-GapGlyphWidth - content.Spacing, 0, 0, 0);
            content.Children.Insert(0, glyph);
        }
        else
        {
            content.Children.Add(glyph);
        }

        var button = new Button
        {
            Style = _styles.SortButton,
            Content = content,
            Tag = column.Id,
            HorizontalAlignment = alignment,
            HorizontalContentAlignment = alignment
        };
        AutomationProperties.SetAutomationId(button, $"{Prefix}.Sort.{column.Id}");
        _localization.Bind(button, AutomationProperties.NameProperty, column.CaptionKey);
        _localization.Bind(button, ToolTipService.ToolTipProperty, "Table.SortBy", new ResourceArgument(column.CaptionKey));
        button.Click += SortButton_Click;
        _sortable[column.Id] = (button, glyph, column.CaptionKey, column.IsRightAligned);
        return button;
    }

    /// <summary>The caption of a column that does not sort, a level-3 heading as BMT's plain headers are.</summary>
    /// <param name="column">A column that does not sort.</param>
    private TextBlock Caption(TableColumn<TRow> column)
    {
        var caption = new TextBlock { Style = _styles.PlainCaption };
        if (column.IsRightAligned)
        {
            caption.TextAlignment = TextAlignment.Right;
        }

        AutomationProperties.SetHeadingLevel(caption, AutomationHeadingLevel.Level3);
        AutomationProperties.SetAutomationId(caption, $"{Prefix}.Caption.{column.Id}");
        _localization.Bind(caption, TextBlock.TextProperty, column.CaptionKey);
        return caption;
    }

    /// <summary>Sorts by the activated column: the sorted column reverses, another one starts ascending.</summary>
    /// <param name="sender">The sort button.</param>
    /// <param name="args">Unused.</param>
    private void SortButton_Click(object sender, RoutedEventArgs args)
    {
        if (sender is Button { Tag: string id } && _sortable.ContainsKey(id))
        {
            _sort(id);
        }
    }
}
