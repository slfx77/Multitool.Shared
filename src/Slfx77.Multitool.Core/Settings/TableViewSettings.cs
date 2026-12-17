// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections.Immutable;
using System.Globalization;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>
///     A table's view as it is kept across sessions: the sort, the column widths the user chose and the columns the user
///     hid. Each is one workflow setting named <c>Browser.&lt;table key&gt;.&lt;name&gt;</c> (<see cref="SettingKey" />),
///     beside the view mode that <see cref="BrowserViewSettings" /> keeps under the same key. The sort is written as BMT's
///     Details sort is, <c>&lt;column&gt;:ascending</c> or <c>&lt;column&gt;:descending</c>, so the key
///     <c>Assets.Images</c> reads the sort BMT already stores under <c>Browser.Assets.Images.Sort</c>.
/// </summary>
/// <remarks>
///     <para>
///         Kept free of WinUI types so the round trip is unit-testable. Instances are immutable; each <c>With</c> method
///         returns a changed copy, or this instance when nothing changes.
///     </para>
///     <para>
///         Reading is forgiving: a missing, malformed or unknown value reads as the default, and a malformed entry of
///         the width or hidden-column list is skipped without losing the others. Column identities are the table's
///         invariant ids, limited to what a setting name may hold (<see cref="IsValidColumnId" />). Widths are written
///         in the invariant culture, in identity order, and read back clamped to <see cref="MaxColumnWidth" />.
///     </para>
/// </remarks>
public sealed class TableViewSettings
{
    /// <summary>The setting name of <see cref="Sort" />.</summary>
    public const string SortName = "Sort";

    /// <summary>The setting name of <see cref="ColumnWidths" />.</summary>
    public const string ColumnWidthsName = "ColumnWidths";

    /// <summary>The setting name of <see cref="HiddenColumns" />.</summary>
    public const string HiddenColumnsName = "HiddenColumns";

    /// <summary>The widest a column is ever restored to, in DIPs, as for the asset browser's panes.</summary>
    public const double MaxColumnWidth = AssetPaneLayout.MaxWidth;

    private const string AscendingText = "ascending";
    private const string DescendingText = "descending";
    private const char EntrySeparator = ';';

    private readonly ImmutableSortedSet<string> _hidden;
    private readonly ImmutableSortedDictionary<string, double> _widths;

    /// <summary>Holds one view.</summary>
    /// <param name="sort">The sort, or none.</param>
    /// <param name="widths">The chosen widths by column identity.</param>
    /// <param name="hidden">The hidden column identities.</param>
    private TableViewSettings(TableSort sort, ImmutableSortedDictionary<string, double> widths,
        ImmutableSortedSet<string> hidden)
    {
        Sort = sort;
        _widths = widths;
        _hidden = hidden;
    }

    /// <summary>The names of the three settings, in the order they are written.</summary>
    public static IReadOnlyList<string> Names { get; } = [SortName, ColumnWidthsName, HiddenColumnsName];

    /// <summary>The view with nothing kept: the source order, every width the table's own and no column hidden.</summary>
    public static TableViewSettings Default { get; } = new(TableSort.None,
        ImmutableSortedDictionary.Create<string, double>(StringComparer.Ordinal),
        ImmutableSortedSet.Create<string>(StringComparer.Ordinal));

    /// <summary>The sort the user chose, or none; a column the table does not show keeps the source order.</summary>
    public TableSort Sort { get; }

    /// <summary>The widths the user chose, in DIPs, by column identity; a column without one keeps its own width.</summary>
    public IReadOnlyDictionary<string, double> ColumnWidths => _widths;

    /// <summary>The identities of the columns the user hid, in ordinal order.</summary>
    public IReadOnlyCollection<string> HiddenColumns => _hidden;

    /// <summary>
    ///     Whether a table key can name settings: 1 to 128 ASCII letters, digits, dots, hyphens or underscores, the rule
    ///     <see cref="BrowserViewSettings" /> and <see cref="AssetPaneLayout" /> apply to their identifiers.
    /// </summary>
    /// <param name="key">The invariant key, such as <c>Assets.Images</c>; display labels must not be used.</param>
    /// <returns>Whether the key is accepted.</returns>
    public static bool IsValidKey(string? key) => AssetPaneLayout.IsValidLayoutId(key);

    /// <summary>Whether a column identity can be kept: the same rule as <see cref="IsValidKey" />.</summary>
    /// <param name="columnId">The column's invariant identity, such as <c>name</c>.</param>
    /// <returns>Whether the identity is accepted.</returns>
    public static bool IsValidColumnId(string? columnId) => AssetPaneLayout.IsValidLayoutId(columnId);

    /// <summary>The stored name of one table setting: <c>Browser.&lt;table key&gt;.&lt;name&gt;</c>.</summary>
    /// <param name="tableKey">The table's key (<see cref="IsValidKey" />).</param>
    /// <param name="name">One of the <c>*Name</c> constants.</param>
    /// <returns>The workflow-settings key, for example <c>Browser.Assets.Images.Sort</c>.</returns>
    /// <exception cref="ArgumentException">The key is not valid or the name is blank.</exception>
    public static string SettingKey(string tableKey, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!IsValidKey(tableKey))
        {
            throw new ArgumentException("Invalid table settings key.", nameof(tableKey));
        }

        return "Browser." + tableKey + "." + name;
    }

    /// <summary>Reads a table's view out of stored settings; anything missing or unusable reads as the default.</summary>
    /// <param name="values">The settings as stored; keys of other tables and unknown keys are ignored.</param>
    /// <param name="tableKey">The table's key (<see cref="IsValidKey" />).</param>
    /// <returns>The view.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values" /> is null.</exception>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public static TableViewSettings Parse(IReadOnlyDictionary<string, string> values, string tableKey)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new TableViewSettings(ParseSort(Read(values, tableKey, SortName)),
            ParseWidths(Read(values, tableKey, ColumnWidthsName)),
            ParseHidden(Read(values, tableKey, HiddenColumnsName)));
    }

    /// <summary>The three settings this view writes; a null value removes its setting, so a default writes nothing.</summary>
    /// <param name="tableKey">The table's key (<see cref="IsValidKey" />).</param>
    /// <returns>A new dictionary of the three keys and their values.</returns>
    /// <exception cref="ArgumentException">The key is not valid.</exception>
    public IReadOnlyDictionary<string, string?> ToSettings(string tableKey)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var name in Names)
        {
            settings.Add(SettingKey(tableKey, name), Format(name));
        }

        return settings;
    }

    /// <summary>The stored text of one setting, or null when the setting holds nothing and is removed.</summary>
    /// <param name="name">One of the <c>*Name</c> constants.</param>
    /// <returns>The text, or null.</returns>
    /// <exception cref="ArgumentException">The name is not one of this view's settings.</exception>
    public string? Format(string name)
    {
        return name switch
        {
            SortName => FormatSort(),
            ColumnWidthsName => _widths.Count == 0
                ? null
                : string.Join(EntrySeparator, _widths.Select(pair =>
                    pair.Key + "=" + pair.Value.ToString(CultureInfo.InvariantCulture))),
            HiddenColumnsName => _hidden.Count == 0 ? null : string.Join(EntrySeparator, _hidden),
            _ => throw new ArgumentException("Not a table view setting.", nameof(name))
        };
    }

    /// <summary>A copy with another sort.</summary>
    /// <param name="sort">The sort; one without a column is the source order.</param>
    /// <returns>The changed copy, or this view when the sort is the same.</returns>
    /// <exception cref="ArgumentException">The sorted column's identity cannot be kept.</exception>
    public TableViewSettings WithSort(TableSort sort)
    {
        if (sort.ColumnId is { } id && !IsValidColumnId(id))
        {
            throw new ArgumentException("A kept sort names a column by a valid identity.", nameof(sort));
        }

        var normalized = sort.ColumnId is null ? TableSort.None : sort;
        return normalized.Equals(Sort) ? this : new TableViewSettings(normalized, _widths, _hidden);
    }

    /// <summary>A copy with a column's chosen width, or without one.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="width">The width in DIPs, clamped to <see cref="MaxColumnWidth" />, or null to forget it.</param>
    /// <returns>The changed copy, or this view when nothing changes.</returns>
    /// <exception cref="ArgumentException">The identity cannot be kept.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The width is not a positive finite number.</exception>
    public TableViewSettings WithColumnWidth(string columnId, double? width)
    {
        RequireColumnId(columnId);
        if (width is not { } value)
        {
            var removed = _widths.Remove(columnId);
            return ReferenceEquals(removed, _widths) ? this : new TableViewSettings(Sort, removed, _hidden);
        }

        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A column width is positive and finite.");
        }

        var clamped = Math.Min(value, MaxColumnWidth);
        return _widths.TryGetValue(columnId, out var current) && current.Equals(clamped)
            ? this
            : new TableViewSettings(Sort, _widths.SetItem(columnId, clamped), _hidden);
    }

    /// <summary>A copy with a column hidden or shown.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="hidden">Whether the user hid it.</param>
    /// <returns>The changed copy, or this view when nothing changes.</returns>
    /// <exception cref="ArgumentException">The identity cannot be kept.</exception>
    public TableViewSettings WithColumnHidden(string columnId, bool hidden)
    {
        RequireColumnId(columnId);
        var next = hidden ? _hidden.Add(columnId) : _hidden.Remove(columnId);
        return ReferenceEquals(next, _hidden) ? this : new TableViewSettings(Sort, _widths, next);
    }

    /// <summary>Whether the user hid a column.</summary>
    /// <param name="columnId">Any identity.</param>
    /// <returns>Whether the column is hidden.</returns>
    public bool IsHidden(string columnId) => _hidden.Contains(columnId);

    /// <summary>The sort as BMT writes it, <c>&lt;column&gt;:ascending</c> or <c>&lt;column&gt;:descending</c>, or null for none.</summary>
    private string? FormatSort()
    {
        if (Sort.ColumnId is not { } id)
        {
            return null;
        }

        return id + ":" + (Sort.Ascending ? AscendingText : DescendingText);
    }

    /// <summary>Rejects an identity a setting cannot hold.</summary>
    /// <param name="columnId">The identity.</param>
    /// <exception cref="ArgumentException">The identity is not valid.</exception>
    private static void RequireColumnId(string columnId)
    {
        if (!IsValidColumnId(columnId))
        {
            throw new ArgumentException("A kept column has a valid identity.", nameof(columnId));
        }
    }

    /// <summary>Reads one stored text, or null.</summary>
    /// <param name="values">The settings as stored.</param>
    /// <param name="tableKey">The table's key.</param>
    /// <param name="name">The setting's name.</param>
    private static string? Read(IReadOnlyDictionary<string, string> values, string tableKey, string name)
    {
        return values.TryGetValue(SettingKey(tableKey, name), out var text) ? text : null;
    }

    /// <summary>Reads a sort exactly as <see cref="Format" /> writes it, as BMT's Details sort reads; anything else is none.</summary>
    /// <param name="text">The stored text, or null.</param>
    private static TableSort ParseSort(string? text)
    {
        if (text is null)
        {
            return TableSort.None;
        }

        var separator = text.IndexOf(':', StringComparison.Ordinal);
        var id = separator > 0 ? text[..separator] : string.Empty;
        if (!IsValidColumnId(id))
        {
            return TableSort.None;
        }

        return text[(separator + 1)..] switch
        {
            AscendingText => new TableSort(id, true),
            DescendingText => new TableSort(id, false),
            _ => TableSort.None
        };
    }

    /// <summary>Reads <c>id=width</c> entries; a malformed, repeated, non-positive or non-finite entry is skipped.</summary>
    /// <param name="text">The stored text, or null.</param>
    private static ImmutableSortedDictionary<string, double> ParseWidths(string? text)
    {
        var widths = ImmutableSortedDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var entry in Entries(text))
        {
            var separator = entry.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var id = entry[..separator];
            if (IsValidColumnId(id) && !widths.ContainsKey(id) &&
                double.TryParse(entry.AsSpan(separator + 1), NumberStyles.Float, CultureInfo.InvariantCulture,
                    out var width) && double.IsFinite(width) && width > 0)
            {
                widths.Add(id, Math.Min(width, MaxColumnWidth));
            }
        }

        return widths.ToImmutable();
    }

    /// <summary>Reads hidden column identities; an identity a setting cannot hold is skipped.</summary>
    /// <param name="text">The stored text, or null.</param>
    private static ImmutableSortedSet<string> ParseHidden(string? text)
    {
        var hidden = ImmutableSortedSet.CreateBuilder<string>(StringComparer.Ordinal);
        foreach (var id in Entries(text))
        {
            if (IsValidColumnId(id))
            {
                hidden.Add(id);
            }
        }

        return hidden.ToImmutable();
    }

    /// <summary>The non-empty entries of a stored list.</summary>
    /// <param name="text">The stored text, or null.</param>
    private static string[] Entries(string? text) =>
        text is null ? [] : text.Split(EntrySeparator, StringSplitOptions.RemoveEmptyEntries);
}
