// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Layout;

/// <summary>
///     The rule of a side pane's icon rail, free of WinUI types so it is tested for real: an icon opens the pane on its
///     page; the open page's icon again collapses the pane to the rail alone; another icon switches page without
///     collapsing. An icon is drawn selected only while its page is on screen, so a collapsed pane selects none.
/// </summary>
/// <remarks>
///     Pages are counted from 0, top to bottom. A rail starts open on page 0 with no pages; the WinUI rail gives it
///     the count through <see cref="SetPages" /> and applies every change. Nothing is persisted. Use on one thread.
/// </remarks>
public sealed class PanelRailState
{
    /// <summary>The number of pages on the rail; 0 until <see cref="SetPages" />.</summary>
    public int PageCount { get; private set; }

    /// <summary>The page the pane shows when open, kept while it is collapsed.</summary>
    public int Page { get; private set; }

    /// <summary>Whether only the rail is on screen.</summary>
    public bool IsCollapsed { get; private set; }

    /// <summary>The icon drawn selected: the open page, or none while the pane is collapsed or the rail has no pages.</summary>
    public int? Selected => IsCollapsed || PageCount == 0 ? null : Page;

    /// <summary>Whether <paramref name="page" /> is on screen now (open and chosen).</summary>
    /// <param name="page">The page to test; any value is accepted.</param>
    /// <returns>True only while the pane is open on that page.</returns>
    public bool IsShowing(int page)
    {
        return Selected == page;
    }

    /// <summary>Replaces the page list, keeping the collapsed state.</summary>
    /// <param name="count">The new number of pages, at least one.</param>
    /// <param name="openPage">The page the pane shows when open, within the new list.</param>
    /// <exception cref="ArgumentOutOfRangeException">The count is below one or the open page is outside the list.</exception>
    public void SetPages(int count, int openPage)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(openPage);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(openPage, count);
        PageCount = count;
        Page = openPage;
    }

    /// <summary>
    ///     A rail icon was invoked (click, Space, Enter or UI Automation's Toggle): the open page's icon collapses the
    ///     pane; any icon on a collapsed pane opens it on that page; another icon switches page and keeps the pane open.
    ///     Every call changes the pane.
    /// </summary>
    /// <param name="page">The invoked icon's page.</param>
    /// <exception cref="ArgumentOutOfRangeException">The page is not on the rail.</exception>
    public void Activate(int page)
    {
        Validate(page);
        if (IsShowing(page))
        {
            IsCollapsed = true;
            return;
        }

        Page = page;
        IsCollapsed = false;
    }

    /// <summary>
    ///     The application opens the pane on a page, as BMT's Extract selected opens its extraction page: a collapsed
    ///     pane opens, an open pane switches, and the page already on screen stays open rather than collapsing.
    /// </summary>
    /// <param name="page">The page to show.</param>
    /// <returns>True when the pane changed; false when it already showed <paramref name="page" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page is not on the rail.</exception>
    public bool Show(int page)
    {
        Validate(page);
        if (IsShowing(page))
        {
            return false;
        }

        Page = page;
        IsCollapsed = false;
        return true;
    }

    /// <summary>
    ///     The application moves the pane to a page on its own (BMT's Maps panel: an inspected click goes to Inspection):
    ///     an open pane switches; a collapsed pane stays collapsed, the user's choice, with no icon selected, and the next
    ///     icon the user invokes opens it on that icon's page.
    /// </summary>
    /// <param name="page">The page to move to.</param>
    /// <returns>True when the page changed; false when it already was <paramref name="page" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The page is not on the rail.</exception>
    public bool Reveal(int page)
    {
        Validate(page);
        if (Page == page)
        {
            return false;
        }

        Page = page;
        return true;
    }

    /// <summary>The pane collapsed or expanded by other means (its arrow, a shortcut, a restored layout).</summary>
    /// <param name="collapsed">Whether only the rail is on screen now.</param>
    /// <returns>True when the state changed; false when it already was <paramref name="collapsed" />.</returns>
    public bool SetCollapsed(bool collapsed)
    {
        if (IsCollapsed == collapsed)
        {
            return false;
        }

        IsCollapsed = collapsed;
        return true;
    }

    /// <summary>Rejects a page outside the rail.</summary>
    /// <param name="page">The requested page.</param>
    /// <exception cref="ArgumentOutOfRangeException">The page is negative or not below <see cref="PageCount" />.</exception>
    private void Validate(int page)
    {
        if (page < 0 || page >= PageCount)
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "The page is not on this rail.");
        }
    }
}
