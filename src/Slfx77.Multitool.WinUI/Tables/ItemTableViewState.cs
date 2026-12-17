// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     One binding's link to its table's kept view (<see cref="TableOptions.SettingsKey" />). When the binding starts it
///     applies the kept sort, widths and hidden columns, at once when the table has already read or kept them, else when
///     the read ends; and it hands each choice the user makes to the table to keep, in its store or, without one, for
///     the table's life. As BMT's Details list restores its sort (AssetGalleryTable.RestoreSortAsync), a sort chosen
///     after binding, by the user or by code, wins over a kept sort that arrives later; the options' default sort is no
///     choice, and a kept sort replaces it.
/// </summary>
/// <remarks>
///     Only the user's choices are kept: a header activation, a dragged or fitted width, and a column the user hid. A
///     sort set from code, a column set the application changes and a width the table fitted by itself are not. Use on
///     the UI thread.
/// </remarks>
internal sealed class ItemTableViewState
{
    private readonly Action<TableViewSettings, bool> _apply;
    private readonly string? _key;
    private readonly ItemTableSettings _settings;
    private bool _sortChosen;
    private bool _stopped;

    /// <summary>Links a binding to its table's kept views.</summary>
    /// <param name="settings">The table's kept views.</param>
    /// <param name="key">The binding's settings key, or null to keep nothing across bindings.</param>
    /// <param name="apply">Applies a kept view, and whether its sort applies too.</param>
    internal ItemTableViewState(ItemTableSettings settings, string? key, Action<TableViewSettings, bool> apply)
    {
        _settings = settings;
        _key = key;
        _apply = apply;
    }

    /// <summary>The view mode setting under the same key, for the toolbar's view switch, or null without a key or store.</summary>
    /// <returns>The setting, or null.</returns>
    internal BrowserViewSettings? CreateViewModeSettings() =>
        _key is { } key && _settings.Store is { } store ? new BrowserViewSettings(store, key) : null;

    /// <summary>Applies the kept view: at once when the table has read or kept it, else when the read ends.</summary>
    internal void Start()
    {
        if (_key is not { } key)
        {
            return;
        }

        if (_settings.TryGetKnown(key, out var view))
        {
            _apply(view, true);
            return;
        }

        _ = RestoreAsync(key);
    }

    /// <summary>Notes a sort set after binding, and keeps it when the user chose it.</summary>
    /// <param name="sort">The sort now chosen.</param>
    /// <param name="byUser">Whether the user chose it, as by a header activation.</param>
    internal void SortChosen(TableSort sort, bool byUser)
    {
        _sortChosen = true;
        if (byUser && _key is { } key)
        {
            _settings.Change(key, TableViewSettings.SortName, view => view.WithSort(sort));
        }
    }

    /// <summary>Keeps a width the user chose; a width that is not positive is forgotten instead.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="width">The width in DIPs, or null for a column that now takes a share of the remaining width.</param>
    internal void WidthChosen(string columnId, double? width)
    {
        if (_key is { } key)
        {
            var kept = width is { } value && double.IsFinite(value) && value > 0 ? width : null;
            _settings.Change(key, TableViewSettings.ColumnWidthsName, view => view.WithColumnWidth(columnId, kept));
        }
    }

    /// <summary>Keeps a column the user hid or showed again.</summary>
    /// <param name="columnId">The column's identity.</param>
    /// <param name="hidden">Whether it is hidden.</param>
    internal void HiddenChosen(string columnId, bool hidden)
    {
        if (_key is { } key)
        {
            _settings.Change(key, TableViewSettings.HiddenColumnsName, view => view.WithColumnHidden(columnId, hidden));
        }
    }

    /// <summary>Stops applying a view whose read ends after the binding ended.</summary>
    internal void Stop() => _stopped = true;

    /// <summary>Applies the kept view once the table has read it, unless the binding ended meanwhile.</summary>
    /// <param name="key">The settings key.</param>
    /// <returns>Completion; a failed read was reported by the table and applies nothing.</returns>
    private async Task RestoreAsync(string key)
    {
        var view = await _settings.ReadAsync(key);
        if (view is not null && !_stopped)
        {
            _apply(view, !_sortChosen);
        }
    }
}
