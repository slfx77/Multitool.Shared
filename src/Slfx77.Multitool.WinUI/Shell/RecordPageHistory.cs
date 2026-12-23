// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Navigation;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>
///     The title bar's Back and Forward for the record page on screen in this window, in every tool where BMT has
///     them (owner, December 21: "Title bar like BMT").
/// </summary>
/// <remarks>
///     A record page presents itself here through <see cref="TitleBarRecordHistory" /> while it is on screen and
///     withdraws when it is hidden or closed, so the buttons show only over a record page and always operate the one
///     the person sees. Pages come and go with the opened source; the window keeps this one owner. Use on the
///     window's UI thread.
/// </remarks>
internal sealed class RecordPageHistory : IRecordHistoryOwner
{
    private readonly List<IRecordHistoryOwner> _pages = [];

    /// <inheritdoc />
    public bool OwnsRecordNavigation => _pages.Count > 0;

    /// <inheritdoc />
    public bool CanGoBack => Current?.CanGoBack ?? false;

    /// <inheritdoc />
    public bool CanGoForward => Current?.CanGoForward ?? false;

    /// <inheritdoc />
    public event EventHandler? HistoryChanged;

    private IRecordHistoryOwner? Current => _pages.Count > 0 ? _pages[^1] : null;

    /// <inheritdoc />
    public void GoBack()
    {
        Current?.GoBack();
    }

    /// <inheritdoc />
    public void GoForward()
    {
        Current?.GoForward();
    }

    /// <summary>Makes a record page that came on screen the one the buttons operate.</summary>
    /// <param name="page">The page's history.</param>
    internal void Present(IRecordHistoryOwner page)
    {
        if (!_pages.Remove(page))
        {
            page.HistoryChanged += OnPageChanged;
        }

        _pages.Add(page);
        Changed();
    }

    /// <summary>Releases a record page that was hidden or closed.</summary>
    /// <param name="page">The page's history.</param>
    internal void Withdraw(IRecordHistoryOwner page)
    {
        if (_pages.Remove(page))
        {
            page.HistoryChanged -= OnPageChanged;
            Changed();
        }
    }

    private void OnPageChanged(object? sender, EventArgs args)
    {
        Changed();
    }

    private void Changed()
    {
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }
}
