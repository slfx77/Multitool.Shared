// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>Collects an application's menu commands for a context gesture on one shown row of an item table.</summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     <see cref="ItemTableBinding{TRow}.ContextRequested" /> raises this on the UI thread for a right-click, a press and
///     hold, the context-menu key or Shift+F10 on a row; a key on the table itself stands for its focused row, else its
///     selected one. Handlers add their entries before returning. The table then shows one menu: the entries, a
///     separator and its own Copy, or Copy alone when no entry was added. The gesture never selects or checks the row,
///     as the Shared gallery's item menu does not.
/// </remarks>
public sealed class ItemTableContextRequestedEventArgs<TRow> : EventArgs where TRow : class
{
    /// <summary>Describes one gesture with an empty command list.</summary>
    /// <param name="item">The application's row under the gesture.</param>
    /// <param name="fromKeyboard">Whether the gesture was a key rather than a pointer or touch.</param>
    internal ItemTableContextRequestedEventArgs(TRow item, bool fromKeyboard)
    {
        Item = item;
        FromKeyboard = fromKeyboard;
    }

    /// <summary>The application's row the gesture is for.</summary>
    public TRow Item { get; }

    /// <summary>Whether the gesture was the context-menu key or Shift+F10.</summary>
    public bool FromKeyboard { get; }

    /// <summary>The application's menu entries for this gesture, in display order.</summary>
    /// <remarks>
    ///     Add new, unparented, non-null items synchronously; entries added after the handler returns are ignored. Each
    ///     item's text is its accessible name, so give icon-only entries an AutomationProperties.Name.
    /// </remarks>
    public IList<MenuFlyoutItemBase> Items { get; } = [];
}
