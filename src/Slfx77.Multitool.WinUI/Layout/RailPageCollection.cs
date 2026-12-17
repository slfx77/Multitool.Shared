// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
///     An <see cref="AssetBrowserLayout" />'s rail pages after Preview, each with the presenter that shows its content in
///     the preview pane. A page is checked as it is added, so a page the rail cannot use never enters the list.
/// </summary>
/// <remarks>
///     <para>
///         Preview sits in the pane's upper row and every other page in the lower row. One page fills the pane, unless
///         the application keeps Preview above the open page, as BMT shows the previewed movie above Extraction settings
///         (upper row 1*, lower row 1.15*).
///     </para>
///     <para>
///         A null page, the Preview page and a repeated page are rejected at once. A page's caption key and glyph are
///         checked from <see cref="RequireCompletePages" /> on, which the layout calls once it has checked the pages
///         declared before it was initialized. Construct, change and present on the layout's UI thread.
///     </para>
/// </remarks>
internal sealed class RailPageCollection : ObservableCollection<PanelRailPage>
{
    private static readonly GridLength UpperRowHeight = new(1, GridUnitType.Star);
    private static readonly GridLength LowerRowHeight = new(1.15, GridUnitType.Star);
    private static readonly GridLength HiddenRowHeight = new(0);

    private readonly Grid _host;
    private readonly RowDefinition _lowerRow;
    private readonly Dictionary<PanelRailPage, ContentPresenter> _presenters = new(ReferenceEqualityComparer.Instance);
    private readonly PanelRailPage _previewPage;
    private readonly RowDefinition _upperRow;
    private bool _requireComplete;

    /// <summary>Creates an empty list over the preview pane's page grid, whose Preview presenter already sits in it.</summary>
    /// <param name="host">The pane's two-row page grid.</param>
    /// <param name="upperRow">The grid's upper row, Preview's.</param>
    /// <param name="lowerRow">The grid's lower row, the other pages'.</param>
    /// <param name="previewPage">The built-in first page, never a member of this list.</param>
    /// <param name="previewPresenter">The presenter of the Preview page's content, in the upper row.</param>
    internal RailPageCollection(Grid host, RowDefinition upperRow, RowDefinition lowerRow, PanelRailPage previewPage,
        ContentPresenter previewPresenter)
    {
        _host = host;
        _upperRow = upperRow;
        _lowerRow = lowerRow;
        _previewPage = previewPage;
        _presenters.Add(previewPage, previewPresenter);
        previewPresenter.RegisterPropertyChangedCallback(ContentPresenter.ContentProperty, (_, _) => Inset(previewPage, previewPresenter));
    }

    /// <summary>The room around a page that doesn't fill the pane.</summary>
    internal Thickness PageInset { get; set; }

    /// <summary>The rail's pages: Preview, then this list in order.</summary>
    /// <returns>A new list.</returns>
    internal List<PanelRailPage> AllPages()
    {
        var pages = new List<PanelRailPage>(Count + 1) { _previewPage };
        pages.AddRange(this);
        return pages;
    }

    /// <summary>From now on, also rejects a page without a caption key or a glyph as it is added.</summary>
    internal void RequireCompletePages()
    {
        _requireComplete = true;
    }

    /// <summary>Gives each page in the list a presenter in the lower row and retires removed pages' presenters.</summary>
    internal void SyncPresenters()
    {
        foreach (var page in _presenters.Keys.ToList())
        {
            if (!ReferenceEquals(page, _previewPage) && !this.Any(candidate => ReferenceEquals(candidate, page)))
            {
                var presenter = _presenters[page];
                presenter.Content = null;
                _host.Children.Remove(presenter);
                _presenters.Remove(page);
            }
        }

        foreach (var page in this)
        {
            if (!_presenters.ContainsKey(page))
            {
                var presenter = new ContentPresenter
                {
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch,
                    Visibility = Visibility.Collapsed,
                    Content = page.Content
                };
                Grid.SetRow(presenter, 1);
                _host.Children.Add(presenter);
                _presenters.Add(page, presenter);
            }
        }
    }

    /// <summary>
    ///     Shows the open page's presenter, and Preview's above it when asked, refreshing each page's content; the other
    ///     presenters are hidden and their rows take no space.
    /// </summary>
    /// <param name="open">The page the pane shows.</param>
    /// <param name="previewWithPage">Whether Preview stays above a page other than Preview.</param>
    internal void Present(PanelRailPage open, bool previewWithPage)
    {
        var previewOpen = ReferenceEquals(open, _previewPage);
        var previewShown = previewOpen || previewWithPage;
        foreach (var (page, presenter) in _presenters)
        {
            if (!ReferenceEquals(page, _previewPage) && !ReferenceEquals(presenter.Content, page.Content))
            {
                presenter.Content = page.Content;
            }

            var shown = ReferenceEquals(page, _previewPage) ? previewShown : ReferenceEquals(page, open);
            presenter.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            Inset(page, presenter);
        }

        _upperRow.Height = previewShown ? UpperRowHeight : HiddenRowHeight;
        _lowerRow.Height = previewOpen ? HiddenRowHeight : LowerRowHeight;
    }

    // An inspector keeps its own inset, so the dividers of its sections reach across the pane.
    private void Inset(PanelRailPage page, ContentPresenter presenter) =>
        presenter.Margin = page.FillsPane || presenter.Content is AssetInspectorView ? default : PageInset;

    /// <summary>Adds a page after checking it.</summary>
    /// <param name="index">The position.</param>
    /// <param name="item">The page.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is Preview, already listed, or incomplete once that is checked.</exception>
    protected override void InsertItem(int index, PanelRailPage item)
    {
        Check(item, -1);
        base.InsertItem(index, item);
    }

    /// <summary>Replaces a page after checking its replacement.</summary>
    /// <param name="index">The position.</param>
    /// <param name="item">The replacement page.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is Preview, listed elsewhere, or incomplete once that is checked.</exception>
    protected override void SetItem(int index, PanelRailPage item)
    {
        Check(item, index);
        base.SetItem(index, item);
    }

    /// <summary>Rejects a page the rail cannot show or tell apart from another.</summary>
    /// <param name="item">The page to add.</param>
    /// <param name="replacing">The position the page replaces, or -1 when it is inserted.</param>
    /// <exception cref="ArgumentNullException">The page is null.</exception>
    /// <exception cref="ArgumentException">The page is Preview, listed elsewhere, or incomplete once that is checked.</exception>
    private void Check(PanelRailPage item, int replacing)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (ReferenceEquals(item, _previewPage))
        {
            throw new ArgumentException("The Preview page is already the rail's first page.", nameof(item));
        }

        for (var index = 0; index < Count; index++)
        {
            if (index != replacing && ReferenceEquals(this[index], item))
            {
                throw new ArgumentException("A rail page can appear only once.", nameof(item));
            }
        }

        if (_requireComplete && !PanelRail.IsDrawable(item))
        {
            throw new ArgumentException("Each rail page needs a caption key and a glyph.", nameof(item));
        }
    }
}
