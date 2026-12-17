using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Combines a searchable gallery and batch footer with resizable preview and inspector panes.</summary>
/// <remarks>The two views share one native items collection. Applications supply their items, thumbnail requests, preview and inspector content.</remarks>
public partial class GalleryBrowserView : UserControl, IAsyncDisposable
{
    private Task? _disposeTask;
    private readonly ContentPresenter _footer = new()
    {
        Style = (Style)Application.Current.Resources["ExploreBrowserFooterStyle"],
        Visibility = Visibility.Collapsed
    };
    private readonly ContentPresenter _header = new();

    /// <summary>Optional application heading and source context above the three panes.</summary>
    public UIElement? Header { get => _header.Content as UIElement; set => _header.Content = value; }

    /// <summary>Optional application-owned batch commands below the scrolling actor list.</summary>
    public UIElement? BrowserFooter
    {
        get => _footer.Content as UIElement;
        set
        {
            _footer.Content = value;
            _footer.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Creates the three resizable panes and starts the browser in Details view.</summary>
    public GalleryBrowserView() : this(useLabeledViews: true) { }

    internal GalleryBrowserView(bool useLabeledViews)
    {
        // Normalize the board's 1.1 : 1.65 : 1 proportions to the workspace's one-star center.
        Workspace.InitialBrowserWidth = new GridLength(2.0 / 3, GridUnitType.Star);
        Workspace.InitialInspectorWidth = new GridLength(1 / 1.65, GridUnitType.Star);
        Workspace.BrowserMinimumWidth = 200;
        Workspace.PreviewMinimumWidth = 210;
        Workspace.InspectorMinimumWidth = 185;
        if (useLabeledViews) Toolbar.UseLabeledViews();
        Gallery.RevealUncheckedCheckForSelection = false;
        Gallery.ViewMode = BrowserViewMode.List;
        var browser = new Grid { RowSpacing = 6 };
        browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        browser.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_footer, 2);
        browser.Children.Add(_footer);
        browser.Children.Add(Toolbar);
        Grid.SetRow(Gallery, 1);
        browser.Children.Add(Gallery);
        Workspace.BrowserContent = browser;
        var page = new Grid();
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        page.Children.Add(_header);
        Grid.SetRow(Workspace, 1);
        page.Children.Add(Workspace);
        Content = page;
    }

    /// <summary>Provides collapse, resizing, and slots for categories, the preview and the application's inspector.</summary>
    public BrowserWorkspace Workspace { get; } = new();

    /// <summary>Provides search, filter and action slots and the same view selector used by Assets.</summary>
    public BrowserFilterToolbar Toolbar { get; } = new();

    /// <summary>Receives the browser rows, their optional list template and on-demand thumbnail provider.</summary>
    public ThumbnailGallery Gallery { get; } = new();

    /// <summary>Connects localized captions and optional view preferences scoped to this application's browser.</summary>
    public Task InitializeAsync(LocalizationController localization, string browserTitleKey, string inspectorTitleKey,
        string automationPrefix, BrowserViewSettings? settings = null)
    {
        ObjectDisposedException.ThrowIf(_disposeTask is not null, this);
        Workspace.Initialize(localization, browserTitleKey, inspectorTitleKey, automationPrefix);
        return Toolbar.InitializeAsync(Gallery, localization, settings);
    }

    /// <summary>Releases control subscriptions and drains outstanding view-setting writes.</summary>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        try { await Toolbar.DisposeAsync(); }
        finally
        {
            Gallery.Dispose();
            Workspace.Dispose();
        }
    }
}
