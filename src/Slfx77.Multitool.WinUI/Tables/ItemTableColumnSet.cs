// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     A binding's columns in two layers: the application's column set, which changes with the source or scope
///     (<see cref="ItemTableBinding{TRow}.SetColumns" />, <see cref="ItemTableBinding{TRow}.SetColumnVisible" />), and the
///     columns the user hid (<see cref="ItemTableBinding{TRow}.SetColumnHidden" />), which stay hidden whatever set the
///     application shows and are kept with the table's view. The table shows the application's visible columns less the
///     hidden ones, so a scope rule such as BMT's Folder column never overrides the user's choice, and the user's choice
///     never decides which columns a source has.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
internal sealed class ItemTableColumnSet<TRow> where TRow : class
{
    private readonly HashSet<string> _hidden = new(StringComparer.Ordinal);
    private readonly TableOptions _options;
    private readonly IReadOnlyDictionary<string, DataTemplate> _templates;
    private TableColumn<TRow>[] _all;

    /// <summary>Starts with the application's validated columns and nothing hidden.</summary>
    /// <param name="columns">The columns in display order.</param>
    /// <param name="options">The table's options.</param>
    /// <param name="templates">The custom columns' templates by identity; the binding keeps them current.</param>
    internal ItemTableColumnSet(IReadOnlyList<TableColumn<TRow>> columns, TableOptions options,
        IReadOnlyDictionary<string, DataTemplate> templates)
    {
        _all = columns.ToArray();
        _options = options;
        _templates = templates;
    }

    /// <summary>The application's columns in display order, hidden ones included.</summary>
    internal IReadOnlyList<TableColumn<TRow>> All => _all;

    /// <summary>The identities the user hid, including those of columns the current set does not have.</summary>
    internal IReadOnlyCollection<string> Hidden => _hidden;

    /// <summary>
    ///     Rejects what the rows cannot draw and inconsistent options, before anything changes: a check column without
    ///     checks, a custom column without a template, a header check-all without a check column or in a tree,
    ///     thumbnails or pages of rows that expand, pages of thumbnails, two columns with one identity, and with a
    ///     settings key an identity no setting can hold.
    /// </summary>
    /// <param name="columns">The columns.</param>
    /// <param name="options">The options.</param>
    /// <param name="templates">The custom columns' templates.</param>
    /// <exception cref="ArgumentException">A rule is broken.</exception>
    internal static void Validate(IReadOnlyList<TableColumn<TRow>> columns, TableOptions options,
        IReadOnlyDictionary<string, DataTemplate> templates)
    {
        ValidateViews(options);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var hasCheck = false;
        foreach (var column in columns)
        {
            if (column is null)
            {
                throw new ArgumentException("A column is null.", nameof(columns));
            }

            if (!ids.Add(column.Id))
            {
                throw new ArgumentException($"Two columns are named {column.Id}.", nameof(columns));
            }

            if (options.SettingsKey is not null && !TableViewSettings.IsValidColumnId(column.Id))
            {
                throw new ArgumentException(
                    $"The column {column.Id} cannot be kept under a settings key: use 1 to 128 ASCII letters, digits, dots, hyphens or underscores.",
                    nameof(columns));
            }

            switch (column.Kind)
            {
                case TableColumnKind.Check when options.Checks == TableCheckMode.None:
                    throw new ArgumentException("A check column needs a table with checks.", nameof(columns));
                case TableColumnKind.Check:
                    hasCheck = true;
                    break;
                case TableColumnKind.Custom when !templates.ContainsKey(column.Id):
                    throw new ArgumentException($"The custom column {column.Id} has no cell template.", nameof(columns));
            }
        }

        if (options.CheckAll == TableCheckAll.Header && !hasCheck)
        {
            throw new ArgumentException("A header check-all needs a check column.", nameof(options));
        }

        if (options.CheckAll == TableCheckAll.Header && options.Expansion == TableExpansion.Rows)
        {
            throw new ArgumentException(
                "A tree has no header check-all: its check boxes sit in the rows' naming cells, as in BMT's and OTV's trees.",
                nameof(options));
        }
    }

    /// <summary>
    ///     Rejects views the table cannot draw: a gallery of tiles is flat and pages are counted in shown rows, so neither
    ///     goes with rows that expand; no table in use pages its thumbnails or selects a row in pages.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <exception cref="ArgumentException">A rule is broken.</exception>
    private static void ValidateViews(TableOptions options)
    {
        if (options.Expansion != TableExpansion.None &&
            (options.Views == TableViews.ListAndThumbnails || options.PageSize > 0))
        {
            throw new ArgumentException(
                "Thumbnails and pages show a flat list: a table that shows either has no expanding rows.",
                nameof(options));
        }

        if (options.Views == TableViews.ListAndThumbnails && options.PageSize > 0)
        {
            throw new ArgumentException("A table that shows thumbnails shows every row, without pages.",
                nameof(options));
        }

        // A page shows a copy of its rows that is replaced after each change, which would read as the user clearing
        // the selection; NMT's paged hash candidates select nothing either.
        if (options.PageSize > 0 && options.Selection != TableSelection.None)
        {
            throw new ArgumentException("A paged table selects no row: use TableSelection.None.", nameof(options));
        }
    }

    /// <summary>The columns as the table shows them: the application's, with the ones the user hid marked not visible.</summary>
    /// <returns>A new array in display order.</returns>
    internal TableColumn<TRow>[] Effective()
    {
        var effective = new TableColumn<TRow>[_all.Length];
        for (var index = 0; index < effective.Length; index++)
        {
            var column = _all[index];
            effective[index] = column.Visible && _hidden.Contains(column.Id) ? column with { Visible = false } : column;
        }

        return effective;
    }

    /// <summary>Takes the application's new column set after validating it; an equal set changes nothing.</summary>
    /// <param name="columns">The columns in display order, hidden ones included.</param>
    /// <returns>Whether the set changed.</returns>
    /// <exception cref="ArgumentException">A rule of <see cref="Validate" /> is broken.</exception>
    internal bool Replace(IReadOnlyList<TableColumn<TRow>> columns)
    {
        if (columns.SequenceEqual(_all))
        {
            return false;
        }

        Validate(columns, _options, _templates);
        _all = columns.ToArray();
        return true;
    }

    /// <summary>The application's set with one column shown or hidden, or null when it is so already.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="visible">Whether the application shows it.</param>
    /// <returns>A new set, or null.</returns>
    /// <exception cref="ArgumentException">The set has no such column.</exception>
    internal TableColumn<TRow>[]? WithVisible(string columnId, bool visible)
    {
        var index = IndexOf(columnId);
        if (_all[index].Visible == visible)
        {
            return null;
        }

        var columns = _all.ToArray();
        columns[index] = columns[index] with { Visible = visible };
        return columns;
    }

    /// <summary>Hides or shows a column of the current set as the user's choice.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="hidden">Whether the user hid it.</param>
    /// <returns>Whether the choice changed.</returns>
    /// <exception cref="ArgumentException">The set has no such column.</exception>
    internal bool SetHidden(string columnId, bool hidden)
    {
        _ = IndexOf(columnId);
        return hidden ? _hidden.Add(columnId) : _hidden.Remove(columnId);
    }

    /// <summary>Takes the hidden columns of a kept view, which may name columns the current set does not have.</summary>
    /// <param name="hidden">The kept identities.</param>
    /// <returns>Whether the hidden columns changed.</returns>
    internal bool RestoreHidden(IReadOnlyCollection<string> hidden)
    {
        if (_hidden.SetEquals(hidden))
        {
            return false;
        }

        _hidden.Clear();
        _hidden.UnionWith(hidden);
        return true;
    }

    /// <summary>The index of a column of the current set by identity.</summary>
    /// <param name="columnId">The identity.</param>
    /// <exception cref="ArgumentException">The set has no such column.</exception>
    internal int IndexOf(string columnId)
    {
        for (var index = 0; index < _all.Length; index++)
        {
            if (StringComparer.Ordinal.Equals(_all[index].Id, columnId))
            {
                return index;
            }
        }

        throw new ArgumentException($"The table has no column {columnId}.", nameof(columnId));
    }
}
