// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Localization;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>
/// The Assets results column (Filters, search, sort and view buttons above an application's gallery, its status below)
/// for a page without a folder tree, declared in XAML around the gallery.
/// </summary>
/// <remarks>
/// It offers the members of <see cref="BrowserFilterToolbar" /> a page uses for search, filters and view settings, so a
/// page moves to <see cref="AssetResultsView" /> without changing its filtering. Folder commands stay hidden.
/// </remarks>
[ContentProperty(Name = nameof(Gallery))]
public sealed partial class AssetResultsPanel : UserControl, IGalleryFilterHeader
{
    private readonly BrowserViewSelector _views = new(thumbnailsFirst: true);
    private readonly TextBlock _filtersHeading = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ContentControl _filtersHost = new() { MinWidth = 0, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private AssetResultsView? _results;
    private ThumbnailGallery? _gallery;
    private LocalizationController? _localization;
    private Task? _disposal;

    /// <summary>Creates the panel; the gallery is supplied as its content.</summary>
    public AssetResultsPanel()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _filtersHeading.Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"];
        _views.SettingsFailed += OnSettingsFailed;
    }

    /// <summary>The application's gallery, shown below the header. Set once.</summary>
    /// <exception cref="InvalidOperationException">A gallery was already set.</exception>
    public ThumbnailGallery? Gallery
    {
        get => _gallery;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_results is not null)
            {
                throw new InvalidOperationException("The results panel already has a gallery.");
            }
            _gallery = value;
            var results = new AssetResultsView(_views, value);
            results.ToggleTree.Visibility = Visibility.Collapsed;
            results.Recursive.Visibility = Visibility.Collapsed;
            results.Shortcuts.Visibility = Visibility.Collapsed;
            results.SelectFolder.Visibility = Visibility.Collapsed;
            results.SelectVisible.Visibility = Visibility.Collapsed;
            results.Search.TextChanged += OnSearchTextChanged;
            AutomationProperties.SetAutomationId(results.Search, "Browser.Search");
            AutomationProperties.SetAutomationId(results.Filter, "Browser.Filters");
            _results = results;
            ShowFilters();
            Content = results;
        }
    }

    /// <summary>The header, check row and status of the shared results column.</summary>
    /// <exception cref="InvalidOperationException">No gallery was set.</exception>
    public AssetResultsView Results => _results ?? throw new InvalidOperationException("The results panel has no gallery.");

    /// <summary>Optional application-owned filter controls, opened from Filters; null hides Filters.</summary>
    public UIElement? Filters
    {
        get => _filtersHost.Content as UIElement;
        set
        {
            _filtersHost.Content = value;
            ShowFilters();
        }
    }

    /// <summary>The search text.</summary>
    public string Query
    {
        get => _results?.Search.Text ?? "";
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            Results.Search.Text = value;
        }
    }

    /// <summary>Raised when the search text changes.</summary>
    public event EventHandler? SearchChanged;

    /// <summary>Forwards recoverable view-setting failures from the view buttons.</summary>
    public event EventHandler<Exception>? SettingsFailed;

    /// <summary>Connects captions and the view buttons to the gallery, restoring its view preference when settings are given.</summary>
    /// <param name="gallery">The panel's gallery.</param>
    /// <param name="localization">The window's localization controller.</param>
    /// <param name="settings">Optional view persistence.</param>
    /// <exception cref="InvalidOperationException">The gallery is not the panel's own, or the panel is already connected.</exception>
    public async Task InitializeAsync(ThumbnailGallery gallery, LocalizationController localization,
        BrowserViewSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(gallery);
        ArgumentNullException.ThrowIfNull(localization);
        ObjectDisposedException.ThrowIf(_disposal is not null, this);
        if (_localization is not null)
        {
            throw new InvalidOperationException("The results panel is already connected.");
        }
        if (_gallery is null)
        {
            Gallery = gallery;
        }
        else if (!ReferenceEquals(_gallery, gallery))
        {
            throw new InvalidOperationException("The results panel shows another gallery.");
        }
        _localization = localization;
        var results = Results;
        Bind(results.Search, TextBox.PlaceholderTextProperty, "Browser.Search");
        Bind(results.Search, AutomationProperties.NameProperty, "Browser.Search");
        Bind(results.Sort, AutomationProperties.NameProperty, "Browser.Sort");
        Bind(results.Sort, ToolTipService.ToolTipProperty, "Browser.Sort");
        Bind(_filtersHeading, TextBlock.TextProperty, "Browser.Filters");
        DisplayLocalization.SetContext(_filtersHost, localization);
        localization.Language.Changed += OnLanguageChanged;
        OnLanguageChanged(null, EventArgs.Empty);
        await _views.InitializeAsync(gallery, localization, settings);
    }

    /// <summary>Stops input and retires the view buttons' setting writes.</summary>
    public ValueTask DisposeAsync() => new(_disposal ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        _views.SettingsFailed -= OnSettingsFailed;
        if (_results is not null)
        {
            _results.Search.TextChanged -= OnSearchTextChanged;
        }
        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }
        await _views.DisposeAsync();
    }

    private void ShowFilters()
    {
        if (_results is null)
        {
            return;
        }
        var shown = _filtersHost.Content is not null;
        _results.Filter.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        _results.Filter.Flyout = shown
            ? new Flyout { Content = new StackPanel { MinWidth = 0, MaxWidth = 320, Spacing = 8, Children = { _filtersHeading, _filtersHost } } }
            : null;
    }

    private void Bind(DependencyObject target, DependencyProperty property, string key)
    {
        var localization = _localization!;
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (_localization is { } localization && _results is { } results)
        {
            results.FilterLabel = SharedStrings.Create(localization.Language.Culture, localization.Language.IsPseudoLocalized)
                .GetString("Browser.Filters");
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs args) => SearchChanged?.Invoke(this, EventArgs.Empty);

    private void OnSettingsFailed(object? sender, Exception failure) => SettingsFailed?.Invoke(this, failure);
}
