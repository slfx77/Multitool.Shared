// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     Fills a sort menu as BMT's Assets gallery fills its own when it opens: a check item per shown sortable column, a
///     separator, then Ascending and Descending (<see cref="TableSortMenu" />). Thumbnail mode has no header, so this is
///     how it sorts; the menu works in List mode too.
/// </summary>
/// <remarks>
///     Captions come from the window's catalog: the columns' caption keys and the two direction keys. A chosen entry
///     reads the sort in effect when the menu opened, as BMT's does. Use on the UI thread.
/// </remarks>
internal static class ItemTableSortMenu
{
    /// <summary>Replaces a menu's entries with the sort choices of a table.</summary>
    /// <typeparam name="TRow">The application's row object.</typeparam>
    /// <param name="menu">The menu that is opening.</param>
    /// <param name="projection">The table's rows, columns and sort.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The table's automation identity.</param>
    /// <param name="choose">Applies a chosen sort as the user's choice.</param>
    internal static void Populate<TRow>(MenuFlyout menu, TableProjection<TRow> projection,
        LocalizationController localization, string prefix, Action<TableSort> choose) where TRow : class =>
        Fill(menu, TableSortMenu.Choices(projection.Columns, projection.EffectiveSort), projection.EffectiveSort,
            localization, prefix, choose);

    /// <summary>Replaces a menu's entries with the given sort choices.</summary>
    /// <param name="menu">The menu that is opening.</param>
    /// <param name="choices">The columns, then the directions.</param>
    /// <param name="effective">The sort the choices were made from.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The owner's automation identity.</param>
    /// <param name="choose">Applies a chosen sort as the user's choice.</param>
    internal static void Fill(MenuFlyout menu, IReadOnlyList<TableSortChoice> choices, TableSort effective,
        LocalizationController localization, string prefix, Action<TableSort> choose)
    {
        menu.Items.Clear();
        var directions = false;
        foreach (var choice in choices)
        {
            if (choice.ColumnId is null && !directions)
            {
                directions = true;
                if (menu.Items.Count > 0)
                {
                    menu.Items.Add(new MenuFlyoutSeparator());
                }
            }

            var item = new ToggleMenuFlyoutItem { IsChecked = choice.IsChecked, IsEnabled = choice.IsEnabled };
            localization.Bind(item, MenuFlyoutItem.TextProperty, choice.CaptionKey);
            AutomationProperties.SetAutomationId(item, prefix + ".SortMenu." + (choice.ColumnId ??
                (choice.Ascending == true ? "Ascending" : "Descending")));
            item.Click += (_, _) => choose(TableSortMenu.Choose(choice, effective));
            menu.Items.Add(item);
        }
    }
}
