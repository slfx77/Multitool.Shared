// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     One column of a table: its identity, caption, value, text and layout. The same definition gives the header cell,
///     every row's cell, the sort, the default search text and the cell Copy, so a table never repeats its column list.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     <see cref="Value" /> is what the column sorts by and copies. Null means the value is unknown; an unknown value
///     sorts after every known value in both directions. <see cref="Width" /> is in DIPs: NaN sizes the column to its
///     contents, and with <see cref="Star" /> set it is the column's share of the remaining width.
/// </remarks>
public sealed record TableColumn<TRow> where TRow : class
{
    private readonly double _minWidth = 44;
    private readonly double _width = double.NaN;

    /// <summary>Defines a column with the default layout: sized to its contents, at least 44 DIPs, sortable and shown.</summary>
    /// <param name="id">The invariant identity; settings, the sort and cell templates name the column by it.</param>
    /// <param name="captionKey">The string-catalog key of the header caption.</param>
    /// <param name="kind">What the column shows.</param>
    /// <param name="value">Reads a row's sort and Copy value; null is an unknown value.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The identity or the caption key is empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not defined.</exception>
    public TableColumn(string id, string captionKey, TableColumnKind kind, Func<TRow, object?> value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(captionKey);
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a table column kind.");
        }

        Id = id;
        CaptionKey = captionKey;
        Kind = kind;
        Value = value;
    }

    /// <summary>The invariant identity; settings, the sort and cell templates name the column by it.</summary>
    public string Id { get; }

    /// <summary>The string-catalog key of the header caption.</summary>
    public string CaptionKey { get; }

    /// <summary>What the column shows.</summary>
    public TableColumnKind Kind { get; }

    /// <summary>Reads a row's sort and Copy value; null is an unknown value, sorted last in both directions.</summary>
    public Func<TRow, object?> Value { get; }

    /// <summary>Reads a row's display text; when null the value's current-culture text is shown.</summary>
    public Func<TRow, string?>? Text { get; init; }

    /// <summary>The width in DIPs, NaN to size the column to its contents, or the star share when <see cref="Star" /> is set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The width is not NaN and not a positive finite number.</exception>
    public double Width
    {
        get => _width;
        init => _width = double.IsNaN(value) || (double.IsFinite(value) && value > 0)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A column width is NaN or positive.");
    }

    /// <summary>Whether <see cref="Width" /> is a share of the width the fixed columns leave.</summary>
    public bool Star { get; init; }

    /// <summary>The narrowest the column can be dragged, in DIPs.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The minimum is negative or not finite.</exception>
    public double MinWidth
    {
        get => _minWidth;
        init => _minWidth = double.IsFinite(value) && value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A minimum width is zero or more.");
    }

    /// <summary>Whether a header activation sorts by this column.</summary>
    public bool Sortable { get; init; } = true;

    /// <summary>Whether the column is shown.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Whether the cell text takes as many lines as it needs instead of ending in an ellipsis.</summary>
    public bool Wrap { get; init; }

    /// <summary>Whether the cell text is secondary: smaller and muted.</summary>
    public bool Minor { get; init; }

    /// <summary>Whether a number sits at the column's left edge, as a line number does.</summary>
    public bool AlignStart { get; init; }

    /// <summary>Whether the values and the caption sit at the column's right edge: numbers, sizes and durations.</summary>
    public bool IsRightAligned => !AlignStart && Kind is TableColumnKind.Number or TableColumnKind.Bytes or TableColumnKind.Duration;

    /// <summary>Whether the cell text uses the monospace font.</summary>
    public bool Monospace { get; init; }

    /// <summary>Tells whether a row's text leads to what it names, or null for a column without links. The table raises its link event for it.</summary>
    public Func<TRow, bool>? IsLink { get; init; }

    /// <summary>Reads a cell's tooltip, or null for none.</summary>
    public Func<TRow, string?>? ToolTip { get; init; }

    /// <summary>Whether the column can sort: it is sortable and is not a check or icon column.</summary>
    public bool CanSort => Sortable && Kind is not (TableColumnKind.Check or TableColumnKind.Icon);

    /// <summary>
    ///     A row's display text: <see cref="Text" />, or a status value's caption, or the value in the current culture,
    ///     or empty for an unknown value. Cell Copy copies this text.
    /// </summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>The text; never null.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public string GetText(TRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (Text is { } text)
        {
            return text(row) ?? string.Empty;
        }

        var value = Value(row);
        if (value is TableStatus status)
        {
            return status.Text;
        }

        return Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
    }
}
