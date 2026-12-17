// SPDX-License-Identifier: 0BSD
// Owned NMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     The pager under a paged table, as NMT's Hash Reviewer pages its candidates: a Previous button, the page number
///     ("Page 2 of 5") centred, and a Next button, each button naming the page size ("&lt; Prev 10", "Next 10 &gt;").
///     Previous is enabled past the first page and Next while rows follow; with no rows the page number is blank.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>
///     The pager drives the binding's <see cref="TablePageView{TRow}" />, which the table's gallery shows; a summary
///     such as NMT's "Candidates (11-20 of 47)" stays the application's, read from the binding's pages. Captions come
///     from the window's catalog. Use on the UI thread.
/// </remarks>
internal sealed class ItemTablePaging<TRow> where TRow : class
{
    private readonly LocalizationController _localization;
    private readonly TablePageView<TRow> _pages;
    private readonly ItemTable.PagerParts _parts;
    private readonly string _prefix;
    private bool _stopped;

    /// <summary>Creates the pager of one binding; it shows once attached.</summary>
    /// <param name="parts">The table's pager controls.</param>
    /// <param name="pages">The binding's pages.</param>
    /// <param name="localization">The window's localization.</param>
    /// <param name="prefix">The table's automation identity.</param>
    internal ItemTablePaging(ItemTable.PagerParts parts, TablePageView<TRow> pages,
        LocalizationController localization, string prefix)
    {
        _parts = parts;
        _pages = pages;
        _localization = localization;
        _prefix = prefix;
    }

    /// <summary>Shows the pager with the binding's page size and follows the pages.</summary>
    internal void Attach()
    {
        var size = _pages.Page.Size;
        _localization.Bind(_parts.Previous, ContentControl.ContentProperty, "Table.PagePrevious", size);
        _localization.Bind(_parts.Next, ContentControl.ContentProperty, "Table.PageNext", size);
        AutomationProperties.SetAutomationId(_parts.Previous, _prefix + ".PreviousPage");
        AutomationProperties.SetAutomationId(_parts.Next, _prefix + ".NextPage");
        AutomationProperties.SetAutomationId(_parts.Text, _prefix + ".Page");
        _parts.Previous.Click += Previous_Click;
        _parts.Next.Click += Next_Click;
        _pages.PageChanged += Pages_PageChanged;
        _parts.Panel.Visibility = Visibility.Visible;
        Show();
    }

    /// <summary>Hides the pager and stops following the pages when the binding ends.</summary>
    internal void Stop()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        _parts.Previous.Click -= Previous_Click;
        _parts.Next.Click -= Next_Click;
        _pages.PageChanged -= Pages_PageChanged;
        // The window's localization may already be gone; the hidden pager's captions wait for the next paged binding.
        _parts.Panel.Visibility = Visibility.Collapsed;
        _parts.Previous.IsEnabled = false;
        _parts.Next.IsEnabled = false;
    }

    /// <summary>Shows which moves are possible and the page number, or a blank number with no rows.</summary>
    private void Show()
    {
        var page = _pages.Page;
        _parts.Previous.IsEnabled = page.CanMovePrevious;
        _parts.Next.IsEnabled = page.CanMoveNext;
        if (page.Total == 0)
        {
            _localization.Bind(_parts.Text, TextBlock.TextProperty, _ => string.Empty);
        }
        else
        {
            _localization.Bind(_parts.Text, TextBlock.TextProperty, "Table.PageNumber", page.Index + 1,
                page.PageCount);
        }
    }

    /// <summary>Shows the page before.</summary>
    /// <param name="sender">The Previous button.</param>
    /// <param name="args">Unused.</param>
    private void Previous_Click(object sender, RoutedEventArgs args)
    {
        if (!_stopped)
        {
            _pages.MovePrevious();
        }
    }

    /// <summary>Shows the page after.</summary>
    /// <param name="sender">The Next button.</param>
    /// <param name="args">Unused.</param>
    private void Next_Click(object sender, RoutedEventArgs args)
    {
        if (!_stopped)
        {
            _pages.MoveNext();
        }
    }

    /// <summary>Shows the moved or republished page.</summary>
    /// <param name="sender">The pages.</param>
    /// <param name="args">Unused.</param>
    private void Pages_PageChanged(object? sender, EventArgs args)
    {
        if (!_stopped)
        {
            Show();
        }
    }
}
