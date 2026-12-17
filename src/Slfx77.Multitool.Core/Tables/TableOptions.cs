// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Settings;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     How one table's rows behave: checks and check-all, expansion, selection, the views and pages it shows them in,
///     the sort it starts with, the order of tied rows and where its view is kept. Every table variant in use is this one
///     table with different options.
/// </summary>
public sealed class TableOptions
{
    private readonly TableCheckAll _checkAll;
    private readonly TableCheckMode _checks;
    private readonly TableSort _defaultSort = TableSort.None;
    private readonly TableExpansion _expansion;
    private readonly int _pageSize;
    private readonly TableSelection _selection;
    private readonly string? _settingsKey;
    private readonly string? _tieBreakColumnId;
    private readonly TableViews _views;

    /// <summary>Whether rows carry check boxes, and whether a parent's check covers its children. Default: none.</summary>
    public TableCheckMode Checks
    {
        get => _checks;
        init => _checks = Defined(value);
    }

    /// <summary>
    ///     Where the shown rows can be checked or cleared in one step. Default: nowhere. A header box needs
    ///     <see cref="Checks" /> and a check column, and a tree (<see cref="TableExpansion.Rows" />) has none, because its
    ///     check boxes sit in the rows' naming cells as in BMT's and OTV's trees; the table that draws it rejects the
    ///     options otherwise.
    /// </summary>
    public TableCheckAll CheckAll
    {
        get => _checkAll;
        init => _checkAll = Defined(value);
    }

    /// <summary>Whether rows below the roots are shown. Default: a flat list.</summary>
    public TableExpansion Expansion
    {
        get => _expansion;
        init => _expansion = Defined(value);
    }

    /// <summary>Whether a row can be selected. Default: one row at a time.</summary>
    public TableSelection Selection
    {
        get => _selection;
        init => _selection = Defined(value);
    }

    /// <summary>
    ///     Whether the rows can also be shown as thumbnail tiles, in the same sort, filter, selection and checks, as BMT's
    ///     Assets gallery shows them. Default: a list only. A gallery of tiles is flat, so the table that draws it refuses
    ///     thumbnails with <see cref="Expansion" />, and it needs each row's tile from the application.
    /// </summary>
    public TableViews Views
    {
        get => _views;
        init => _views = Defined(value);
    }

    /// <summary>
    ///     Whether columns sized to their contents share the width the table has left, each in proportion to its contents,
    ///     as a comparison of records does. Default: one column takes all of it. A column the user sized keeps its width.
    ///     Without a star column, columns with a width of their own share too and that width is their least.
    /// </summary>
    public bool SharesWidth { get; init; }

    /// <summary>
    ///     How many rows a page shows, with Previous and Next commands under the rows, as NMT's hash candidates show ten
    ///     at a time; 0, the default, shows every row. A new search or new rows start again at the first page. The table
    ///     that draws pages refuses them with <see cref="Expansion" />, thumbnails or a <see cref="Selection" /> other
    ///     than none, as NMT's paged candidates select nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The size is negative.</exception>
    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A page size is 0 (every row) or more.");
    }

    /// <summary>
    ///     The sort the table starts with, such as the name ascending, or <see cref="TableSort.None" /> for the source
    ///     order. A sort the user chose and the table keeps under <see cref="SettingsKey" /> replaces it; a column the
    ///     table does not show keeps the source order until it is shown. Default: none.
    /// </summary>
    /// <exception cref="ArgumentException">The sort names a blank column.</exception>
    public TableSort DefaultSort
    {
        get => _defaultSort;
        init => _defaultSort = value.ColumnId is { } id && string.IsNullOrWhiteSpace(id)
            ? throw new ArgumentException("A sorted column has an identity.", nameof(value))
            : value;
    }

    /// <summary>
    ///     The column, compared ascending, that orders rows the sorted column leaves tied, such as the name, or null to
    ///     keep tied rows in source order. A column the table does not have is ignored.
    /// </summary>
    /// <exception cref="ArgumentException">The identity is empty or white space.</exception>
    public string? TieBreakColumnId
    {
        get => _tieBreakColumnId;
        init => _tieBreakColumnId = value is null || !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("A tie-break column is null or has an identity.", nameof(value));
    }

    /// <summary>
    ///     The invariant name the table's view is kept under across sessions, or null to keep nothing: the sort, the
    ///     column widths the user chose and the columns the user hid, each one workflow setting named
    ///     <c>Browser.&lt;key&gt;.&lt;name&gt;</c> (<see cref="TableViewSettings" />), beside the view mode that Shared's
    ///     <see cref="BrowserViewSettings" /> keeps under the same key. BMT's Details key <c>Assets.Images</c> reads the
    ///     sort BMT already stores. With a key, every column identity is a setting name
    ///     (<see cref="TableViewSettings.IsValidColumnId" />).
    /// </summary>
    /// <exception cref="ArgumentException">The key is not 1 to 128 ASCII letters, digits, dots, hyphens or underscores.</exception>
    public string? SettingsKey
    {
        get => _settingsKey;
        init => _settingsKey = value is null || TableViewSettings.IsValidKey(value)
            ? value
            : throw new ArgumentException(
                "A table settings key is 1 to 128 ASCII letters, digits, dots, hyphens or underscores.", nameof(value));
    }

    /// <summary>Rejects a value outside an option's enumeration.</summary>
    /// <typeparam name="TEnum">The option's enumeration.</typeparam>
    /// <param name="value">The value being set.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    private static TEnum Defined<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a defined table option.");
    }
}
