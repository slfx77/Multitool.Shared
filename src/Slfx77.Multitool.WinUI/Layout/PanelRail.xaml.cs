// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     A side pane's icon rail as BMT draws it beside its Assets preview and its Maps side panel: a 38-DIP card strip on
///     the pane's outer edge with one 36-DIP toggle per page, top to bottom. An icon opens the pane on its page; the open
///     page's icon again collapses the pane to the rail; another icon switches page and keeps the pane open. An icon is
///     drawn checked only while its page is on screen, so a collapsed pane checks none.
/// </summary>
/// <remarks>
///     The rule itself is Core's <see cref="PanelRailState" />, tested without a window; this control draws it. Its host
///     applies the state on <see cref="Changed" /> (shows the open page, collapses or expands the pane) and reports a
///     pane collapsed by other means through <see cref="SetCollapsed" />. Each icon is a tab stop that Space or Enter
///     operates, Up and Down move between the icons, and each reports its state through the UI Automation Toggle
///     pattern; a flip from any of these is handled, not only a click. The rail's corners follow
///     <see cref="Control.CornerRadius" />. Construct, change and dispose on the UI thread.
/// </remarks>
public sealed partial class PanelRail : UserControl, IDisposable
{
    /// <summary>The rail's width beside an expanded pane, in DIPs.</summary>
    public const double DefaultWidth = 38;

    private readonly long _cornerRadiusToken;
    private readonly List<(PanelRailPage Page, ToggleButton Toggle)> _entries = [];
    private readonly PanelRailState _state = new();
    private bool _disposed;
    private LocalizationController? _localization;

    /// <summary>Creates an empty rail in the shared strip card, with BMT's width, top padding and outer corners.</summary>
    public PanelRail()
    {
        InitializeComponent();
        CornerRadius = Strip.CornerRadius;
        _cornerRadiusToken = RegisterPropertyChangedCallback(CornerRadiusProperty, OnCornerRadiusChanged);
    }

    /// <summary>The rail's pages in icon order, top to bottom; empty until <see cref="SetPages" />.</summary>
    public IReadOnlyList<PanelRailPage> Pages => _entries.Select(entry => entry.Page).ToList();

    /// <summary>The page the pane shows when open, kept while it is collapsed; null before the rail has pages.</summary>
    public PanelRailPage? OpenPage => _entries.Count == 0 ? null : _entries[_state.Page].Page;

    /// <summary>Whether only the rail is on screen.</summary>
    public bool IsCollapsed => _state.IsCollapsed;

    /// <summary>Detaches the icons and the corner observer once; the host's layout is left as it is.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var (_, toggle) in _entries)
        {
            toggle.Checked -= OnToggleChanged;
            toggle.Unchecked -= OnToggleChanged;
        }

        UnregisterPropertyChangedCallback(CornerRadiusProperty, _cornerRadiusToken);
        Changed = null;
        _localization = null;
    }

    /// <summary>Raised once after each change of the open page or of the collapsed state, whatever asked for it.</summary>
    public event EventHandler? Changed;

    /// <summary>Binds the icons' tooltips and accessible names, and optionally the rail's own name, to the window's language.</summary>
    /// <param name="localization">The window's live localization owner, borrowed until disposal.</param>
    /// <param name="nameKey">The resource key of the rail's accessible name, or null to leave it unnamed.</param>
    /// <exception cref="ArgumentNullException">The localization owner is null.</exception>
    /// <exception cref="ArgumentException">The name key is blank.</exception>
    /// <exception cref="InvalidOperationException">The rail is already initialized.</exception>
    /// <exception cref="ObjectDisposedException">The rail has been disposed.</exception>
    public void Initialize(LocalizationController localization, string? nameKey = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(localization);
        if (nameKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        }

        if (_localization is not null)
        {
            throw new InvalidOperationException("The panel rail is already initialized.");
        }

        _localization = localization;
        if (nameKey is not null)
        {
            localization.Bind(Icons, AutomationProperties.NameProperty, nameKey);
        }

        foreach (var (page, toggle) in _entries)
        {
            BindCaption(toggle, page.CaptionKey);
        }
    }

    /// <summary>
    ///     Replaces the rail's pages. An icon is kept for a page that stays; the open page stays open if it is still
    ///     there, else the first page opens, which raises <see cref="Changed" />.
    /// </summary>
    /// <param name="pages">At least one page, each once, each with a caption key and a glyph.</param>
    /// <exception cref="ArgumentNullException">The list is null.</exception>
    /// <exception cref="ArgumentException">The list is empty, or a page is null, repeated, or lacks a caption or glyph.</exception>
    /// <exception cref="ObjectDisposedException">The rail has been disposed.</exception>
    public void SetPages(IReadOnlyList<PanelRailPage> pages)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(pages);
        ValidatePages(pages);
        var open = OpenPage;
        var previous = _entries.ToList();
        _entries.Clear();
        Icons.Children.Clear();
        foreach (var page in pages)
        {
            var toggle = FindToggle(previous, page) ?? CreateToggle(page);
            if (page.AutomationId is { Length: > 0 } automationId)
            {
                AutomationProperties.SetAutomationId(toggle, automationId);
            }

            _entries.Add((page, toggle));
            Icons.Children.Add(toggle);
        }

        foreach (var (page, toggle) in previous)
        {
            if (IndexOf(page) < 0)
            {
                toggle.Checked -= OnToggleChanged;
                toggle.Unchecked -= OnToggleChanged;
            }
        }

        _state.SetPages(_entries.Count, open is null ? 0 : Math.Max(0, IndexOf(open)));
        Sync();
        if (open is not null && !ReferenceEquals(open, OpenPage))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Whether <paramref name="page" /> is on screen now: open and chosen, never while collapsed.</summary>
    /// <param name="page">The page to test.</param>
    /// <returns>True only while the pane is open on that page.</returns>
    public bool IsShowing(PanelRailPage page)
    {
        return _state.IsShowing(IndexOf(page));
    }

    /// <summary>
    ///     Opens the pane on <paramref name="page" />, as BMT's Extract selected opens its extraction page. Does nothing
    ///     when the pane already shows it, or after disposal.
    /// </summary>
    /// <param name="page">One of the rail's pages.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is not on this rail.</exception>
    public void Show(PanelRailPage page)
    {
        var index = RequireIndex(page);
        if (_disposed || !_state.Show(index))
        {
            return;
        }

        Present();
    }

    /// <summary>
    ///     Moves the pane to <paramref name="page" /> without opening or closing it, as BMT's Maps panel does for an
    ///     inspected click: a collapsed pane stays collapsed, and the next icon the user invokes opens it on that icon's
    ///     page. Does nothing when the page is already the open one, or after disposal.
    /// </summary>
    /// <param name="page">One of the rail's pages.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is not on this rail.</exception>
    public void Reveal(PanelRailPage page)
    {
        var index = RequireIndex(page);
        if (_disposed || !_state.Reveal(index))
        {
            return;
        }

        Present();
    }

    /// <summary>Records that the pane collapsed or expanded by other means (its arrow, a shortcut, a restored layout).</summary>
    /// <param name="collapsed">Whether only the rail is on screen now.</param>
    public void SetCollapsed(bool collapsed)
    {
        if (_disposed || !_state.SetCollapsed(collapsed))
        {
            return;
        }

        Present();
    }

    /// <summary>Moves keyboard focus to the open page's icon, as BMT does when the pane it replaces collapses.</summary>
    /// <returns>True when the icon took focus.</returns>
    public bool FocusOpenPageToggle()
    {
        return !_disposed && _entries.Count != 0 && _entries[_state.Page].Toggle.Focus(FocusState.Programmatic);
    }

    /// <summary>Rejects page lists the rail cannot draw or tell apart, before anything uses them.</summary>
    /// <param name="pages">The requested pages.</param>
    /// <exception cref="ArgumentException">The list is empty, or a page is null, repeated, or lacks a caption or glyph.</exception>
    internal static void ValidatePages(IReadOnlyList<PanelRailPage> pages)
    {
        if (pages.Count == 0)
        {
            throw new ArgumentException("A panel rail needs at least one page.", nameof(pages));
        }

        for (var index = 0; index < pages.Count; index++)
        {
            var page = pages[index];
            if (!IsDrawable(page))
            {
                throw new ArgumentException("Each rail page needs a caption key and a glyph.", nameof(pages));
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                if (ReferenceEquals(pages[earlier], page))
                {
                    throw new ArgumentException("A rail page can appear only once.", nameof(pages));
                }
            }
        }
    }

    /// <summary>Whether the rail can draw an icon for a page: it exists and has a caption key and a glyph.</summary>
    /// <param name="page">The page, possibly null.</param>
    /// <returns>True when the page has both.</returns>
    internal static bool IsDrawable(PanelRailPage? page)
    {
        return page is not null && !string.IsNullOrWhiteSpace(page.CaptionKey) &&
            !string.IsNullOrWhiteSpace(page.Glyph);
    }

    /// <summary>Finds the icon an earlier page list gave a page.</summary>
    /// <param name="entries">The earlier pages and icons.</param>
    /// <param name="page">The page.</param>
    /// <returns>Its icon, or null for a new page.</returns>
    private static ToggleButton? FindToggle(List<(PanelRailPage Page, ToggleButton Toggle)> entries, PanelRailPage page)
    {
        foreach (var (candidate, toggle) in entries)
        {
            if (ReferenceEquals(candidate, page))
            {
                return toggle;
            }
        }

        return null;
    }

    /// <summary>Builds one icon with BMT's rail toggle look (Assets and Maps rails alike).</summary>
    /// <param name="page">The page the icon opens.</param>
    /// <returns>The connected toggle, captioned once the rail has a localization owner.</returns>
    private ToggleButton CreateToggle(PanelRailPage page)
    {
        var toggle = new ToggleButton
        {
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 36,
            Height = 36,
            Padding = new Thickness(0),
            MinWidth = 0,
            Content = new FontIcon { Glyph = page.Glyph, FontSize = 16 }
        };
        toggle.Checked += OnToggleChanged;
        toggle.Unchecked += OnToggleChanged;
        BindCaption(toggle, page.CaptionKey);
        return toggle;
    }

    /// <summary>Gives an icon its page's caption as tooltip and accessible name, live with the window's language.</summary>
    /// <param name="toggle">The icon.</param>
    /// <param name="captionKey">The page's caption key.</param>
    private void BindCaption(ToggleButton toggle, string captionKey)
    {
        if (_localization is not { } localization)
        {
            return;
        }

        localization.Bind(toggle, AutomationProperties.NameProperty, captionKey);
        localization.Bind(toggle, ToolTipService.ToolTipProperty, captionKey);
    }

    /// <summary>The index of a page on the rail.</summary>
    /// <param name="page">The page.</param>
    /// <returns>Its index, or -1 when it is not on the rail.</returns>
    private int IndexOf(PanelRailPage page)
    {
        for (var index = 0; index < _entries.Count; index++)
        {
            if (ReferenceEquals(_entries[index].Page, page))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>The index of a page the host names.</summary>
    /// <param name="page">The page.</param>
    /// <returns>Its index.</returns>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is not on this rail.</exception>
    private int RequireIndex(PanelRailPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var index = IndexOf(page);
        if (index < 0)
        {
            throw new ArgumentException("The page is not on this rail.", nameof(page));
        }

        return index;
    }

    /// <summary>
    ///     An icon was flipped (pointer, Space or Enter, or UI Automation's Toggle pattern, which need not raise Click):
    ///     the open page's icon collapses the pane; any other icon opens or switches to its page. A value that already
    ///     matches the state is the rail's own sync, ignored however the platform delivers it.
    /// </summary>
    /// <param name="sender">The flipped icon.</param>
    /// <param name="args">The native state notification.</param>
    private void OnToggleChanged(object sender, RoutedEventArgs args)
    {
        if (_disposed || sender is not ToggleButton flipped)
        {
            return;
        }

        var index = -1;
        for (var candidate = 0; candidate < _entries.Count; candidate++)
        {
            if (ReferenceEquals(_entries[candidate].Toggle, flipped))
            {
                index = candidate;
                break;
            }
        }

        if (index < 0 || flipped.IsChecked == (_state.Selected == index))
        {
            return;
        }

        _state.Activate(index);
        Present();
    }

    /// <summary>Checks only the icon of the page on screen, then notifies once.</summary>
    private void Present()
    {
        Sync();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Checks only the icon of the page on screen; none while the pane is collapsed.</summary>
    private void Sync()
    {
        var selected = _state.Selected;
        for (var index = 0; index < _entries.Count; index++)
        {
            _entries[index].Toggle.IsChecked = selected == index;
        }
    }

    /// <summary>Gives the strip card the rail's corners, which the host changes when the rail replaces a collapsed pane.</summary>
    /// <param name="sender">This rail.</param>
    /// <param name="property">The corner radius property.</param>
    private void OnCornerRadiusChanged(DependencyObject sender, DependencyProperty property)
    {
        Strip.CornerRadius = CornerRadius;
    }
}
