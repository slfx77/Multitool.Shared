// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>The sort menu of a browser without a table header: its columns, then Ascending and Descending.</summary>
/// <remarks>The entries and their rules are the shared table's own (<see cref="TableSortMenu" />). Use on the UI thread.</remarks>
public static class BrowserSortMenu
{
    /// <summary>Creates a menu that shows the sort in effect each time it opens.</summary>
    /// <param name="localization">The window's localization, which holds the columns' captions.</param>
    /// <param name="automationId">The menu's automation identity; an entry appends .SortMenu. and its own.</param>
    /// <param name="columns">Each column's identity and the string-catalog key of its caption, in menu order.</param>
    /// <param name="effective">Reads the sort in effect.</param>
    /// <param name="choose">Applies a chosen sort.</param>
    /// <returns>The menu, for <see cref="Layout.AssetResultsView.Sort" /> or another button.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The automation identity is blank.</exception>
    public static MenuFlyout Create(LocalizationController localization, string automationId,
        IReadOnlyList<(string Id, string CaptionKey)> columns, Func<TableSort> effective, Action<TableSort> choose)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(effective);
        ArgumentNullException.ThrowIfNull(choose);
        var menu = new MenuFlyout();
        void Fill()
        {
            var sort = effective();
            ItemTableSortMenu.Fill(menu, TableSortMenu.Choices(columns, sort), sort, localization, automationId, choose);
        }

        Fill();
        menu.Opening += (_, _) => Fill();
        return menu;
    }
}
