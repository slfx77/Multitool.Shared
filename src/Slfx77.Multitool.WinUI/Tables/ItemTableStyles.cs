// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The table's look, read once from the resources of <c>ItemTable.xaml</c>: the header strip, sort buttons, captions,
///     sort glyph, cells, check box, monospace face, tree chevron and indent, section header, status colours, icon cell,
///     row template and tile template. Every header and row element takes its look from here, so the owner's mock-ups
///     change one XAML file.
/// </summary>
internal sealed class ItemTableStyles
{
    /// <summary>Reads every resource the table uses.</summary>
    /// <param name="table">The table, whose theme decides the status colors.</param>
    /// <exception cref="InvalidOperationException">A resource is missing or of the wrong type.</exception>
    internal ItemTableStyles(ItemTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var resources = table.Resources;
        HeaderGrid = Read<Style>(resources, "ItemTableHeaderGridStyle");
        SortButton = Read<Style>(resources, "ItemTableSortButtonStyle");
        Caption = Read<Style>(resources, "ItemTableCaptionTextStyle");
        PlainCaption = Read<Style>(resources, "ItemTablePlainCaptionTextStyle");
        SortGlyph = Read<Style>(resources, "ItemTableSortGlyphStyle");
        NameCell = Read<Style>(resources, "ItemTableNameCellTextStyle");
        Cell = Read<Style>(resources, "ItemTableCellTextStyle");
        MinorCell = Read<Style>(resources, "ItemTableMinorCellTextStyle");
        CustomCell = Read<Style>(resources, "ItemTableCustomCellStyle");
        CheckBox = Read<Style>(resources, "ItemTableCheckBoxStyle");
        Monospace = Read<FontFamily>(resources, "ItemTableMonospaceFontFamily");
        ExpanderButton = Read<Style>(resources, "ItemTableExpanderButtonStyle");
        ChevronGlyph = Read<Style>(resources, "ItemTableChevronGlyphStyle");
        IndentWidth = resources.TryGetValue("ItemTableIndentWidth", out var indent) && indent is double step
            ? step
            : throw new InvalidOperationException("ItemTable.xaml has no Double named ItemTableIndentWidth.");
        GroupHeaderButton = Read<Style>(resources, "ItemTableGroupHeaderButtonStyle");
        GroupTitle = Read<Style>(resources, "ItemTableGroupTitleTextStyle");
        StatusWorking = ThemeBrush.Create(table, "ExploreAccentBrush");
        StatusSuccess = ThemeBrush.Create(table, "SystemFillColorSuccessBrush");
        GroupBackground = ThemeBrush.Create(table, "ExploreSelectionBrush");
        StatusWarning = ThemeBrush.Create(table, "ExploreMarkBrush");
        StatusError = ThemeBrush.Create(table, "SystemFillColorCriticalBrush");
        IconCell = Read<Style>(resources, "ItemTableIconCellStyle");
        IconGlyph = Read<Style>(resources, "ItemTableIconGlyphStyle");
        IconImage = Read<Style>(resources, "ItemTableIconImageStyle");
        RowTemplate = Read<DataTemplate>(resources, "ItemTableRowTemplate");
        RowContainer = Read<Style>(resources, "ItemTableRowContainerStyle");
        TileTemplate = Read<DataTemplate>(resources, "ItemTableTileTemplate");
    }

    /// <summary>A working status's caption colour.</summary>
    internal Brush StatusWorking { get; }

    /// <summary>A successful status's caption colour.</summary>
    internal Brush StatusSuccess { get; }

    /// <summary>A skipped or warning status's caption colour.</summary>
    internal Brush StatusWarning { get; }

    /// <summary>A failed status's caption colour.</summary>
    internal Brush StatusError { get; }

    /// <summary>An icon cell: the 20-DIP holder of its glyph and picture.</summary>
    internal Style IconCell { get; }

    /// <summary>An icon cell's glyph, also the placeholder behind a picture that has not arrived.</summary>
    internal Style IconGlyph { get; }

    /// <summary>An icon cell's picture.</summary>
    internal Style IconImage { get; }

    /// <summary>The template of one row in Thumbnail mode, which shows the row's tile.</summary>
    internal DataTemplate TileTemplate { get; }

    /// <summary>The header strip.</summary>
    internal Style HeaderGrid { get; }

    /// <summary>A sortable column's header button.</summary>
    internal Style SortButton { get; }

    /// <summary>The caption inside a sort button.</summary>
    internal Style Caption { get; }

    /// <summary>The caption of a column that does not sort.</summary>
    internal Style PlainCaption { get; }

    /// <summary>The sort direction glyph beside a caption.</summary>
    internal Style SortGlyph { get; }

    /// <summary>The text cell of the column that names the row.</summary>
    internal Style NameCell { get; }

    /// <summary>Every other text cell.</summary>
    internal Style Cell { get; }

    /// <summary>A text cell of a secondary column, and the detail beside a section's title.</summary>
    internal Style MinorCell { get; }

    /// <summary>The presenter of an application-drawn cell.</summary>
    internal Style CustomCell { get; }

    /// <summary>A row's check box and the header's check-all box.</summary>
    internal Style CheckBox { get; }

    /// <summary>The face of a monospace column.</summary>
    internal FontFamily Monospace { get; }

    /// <summary>A tree row's chevron button.</summary>
    internal Style ExpanderButton { get; }

    /// <summary>The chevron glyph of a tree row and a section header.</summary>
    internal Style ChevronGlyph { get; }

    /// <summary>How far each tree level indents, in DIPs.</summary>
    internal double IndentWidth { get; }

    /// <summary>A section header row's button.</summary>
    internal Style GroupHeaderButton { get; }

    /// <summary>The light veil behind a section header row.</summary>
    internal Brush GroupBackground { get; }

    /// <summary>A section header row's title.</summary>
    internal Style GroupTitle { get; }

    /// <summary>The row template the gallery shows in List mode.</summary>
    internal DataTemplate RowTemplate { get; }

    /// <summary>The flush, square item container List mode uses around a row.</summary>
    internal Style RowContainer { get; }

    /// <summary>Reads one resource.</summary>
    /// <typeparam name="T">The resource's type.</typeparam>
    /// <param name="resources">The control's resources.</param>
    /// <param name="key">The resource key.</param>
    /// <returns>The resource.</returns>
    /// <exception cref="InvalidOperationException">The resource is missing or of the wrong type.</exception>
    private static T Read<T>(ResourceDictionary resources, string key) where T : class
    {
        return resources.TryGetValue(key, out var value) && value is T typed
            ? typed
            : throw new InvalidOperationException($"ItemTable.xaml has no {typeof(T).Name} named {key}.");
    }
}
