// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Navigation;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>
///     Stands a record page's Back and Forward in the window's title bar while the page is on screen, where BMT has
///     them (owner, December 21: "Title bar like BMT"). Shared's Records page uses it, and so does an application's
///     own record page, so every page with a record history has its buttons in the same place.
/// </summary>
/// <remarks>
///     The title bar takes the buttons only in a window whose shell called
///     <see cref="ApplicationShell.ShowRecordHistory" />. While <see cref="InTitleBar" /> is true the page shows no
///     Back or Forward of its own; hidden behind another tab, closed, or in a window without the title-bar history it
///     keeps them. Use on the window's UI thread; dispose with the page.
/// </remarks>
public sealed class TitleBarRecordHistory : IDisposable
{
    private readonly FrameworkElement _page;
    private readonly IRecordHistoryOwner _history;
    private readonly PresentationWatch _presentation;
    private RecordPageHistory? _titleBar;

    /// <summary>Follows the page from now on; it may not be loaded yet.</summary>
    /// <param name="page">The record page.</param>
    /// <param name="history">
    ///     The page's history. It raises <see cref="IRecordHistoryOwner.HistoryChanged" /> whenever Back or Forward
    ///     gains or loses somewhere to go. Being on screen decides whether the title bar operates it, so its
    ///     <see cref="IRecordHistoryOwner.OwnsRecordNavigation" /> is not read.
    /// </param>
    /// <exception cref="ArgumentNullException">The page or the history is null.</exception>
    public TitleBarRecordHistory(FrameworkElement page, IRecordHistoryOwner history)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(history);
        _page = page;
        _history = history;
        _presentation = new PresentationWatch(page);
        _presentation.Changed += OnPresentationChanged;
        Follow();
    }

    /// <summary>Whether the title bar shows the page's Back and Forward now.</summary>
    public bool InTitleBar => _titleBar is not null;

    /// <summary>Raised after <see cref="InTitleBar" /> changed, so the page can show or hide its own buttons.</summary>
    public event EventHandler? Changed;

    /// <summary>Releases the title bar's buttons and stops following the page.</summary>
    public void Dispose()
    {
        _presentation.Changed -= OnPresentationChanged;
        _presentation.Dispose();
        _titleBar?.Withdraw(_history);
        _titleBar = null;
    }

    private void OnPresentationChanged(object? sender, EventArgs args)
    {
        Follow();
    }

    private void Follow()
    {
        RecordPageHistory? titleBar = null;
        if (_presentation.IsPresented)
        {
            for (DependencyObject? node = _page; node is not null && titleBar is null; node = VisualTreeHelper.GetParent(node))
            {
                titleBar = (node as ApplicationShell)?.RecordPages;
            }
        }

        if (ReferenceEquals(titleBar, _titleBar))
        {
            return;
        }

        _titleBar?.Withdraw(_history);
        _titleBar = titleBar;
        titleBar?.Present(_history);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
