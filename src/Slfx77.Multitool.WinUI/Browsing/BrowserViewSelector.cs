using Slfx77.Multitool.WinUI.Styles;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Provides a thumbnail size slider and view buttons for an existing browser toolbar.</summary>
/// <remarks>The caller drains disposal before closing the window so explicit layout choices reach disk.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class BrowserViewSelector : UserControl, IAsyncDisposable
{
    // Every browser toolbar control is exactly 32 high, as BMT's Assets toolbar.
    private readonly ToggleButton _list = new()
    {
        Content = new FontIcon { Glyph = "\uE8FD", FontSize = 16 },
        Height = 32,
        MinHeight = 0,
        Width = 36,
        Padding = new Thickness(0),
        BorderThickness = new Thickness(1, 1, 1, 2)
    };

    private readonly ToggleButton _thumbnails = new()
    {
        Content = new FontIcon { Glyph = "\uF0E2", FontSize = 16 },
        Height = 32,
        MinHeight = 0,
        Width = 36,
        Padding = new Thickness(0),
        BorderThickness = new Thickness(1, 1, 1, 2)
    };

    private readonly Slider _size = new()
    {
        Minimum = 0,
        Maximum = ThumbnailSize.MaximumStep,
        StepFrequency = 1,
        SmallChange = 1,
        LargeChange = 2,
        Value = 4,
        Width = 96,
        MinWidth = 0,
        Height = 32,
        MinHeight = 0,
        Margin = new Thickness(0, 0, 6, 0)
    };
    private bool _syncing;
    private readonly bool _thumbnailsFirst;
    private bool _useLabels;

    internal void UseLabels()
    {
        if (_useLabels)
        {
            return;
        }
        _useLabels = true;
        foreach (var button in new[] { _list, _thumbnails })
        {
            button.ClearValue(WidthProperty);
            button.Padding = new Thickness(10, 0, 10, 0);
            button.FontSize = 13;
            button.Checked += (_, _) => Underline(button);
            button.Unchecked += (_, _) => Underline(button);
            Underline(button);
            button.Height = 32;
            button.Paint(Control.BorderBrushProperty, "ButtonBorderBrush");
        }
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/ExploreChoiceResources.xaml"),
        });
    }

    /// <summary>Leaves the size control out of a bar too narrow for it; the two view buttons still switch the view.</summary>
    internal void HideSize() => _size.Visibility = Visibility.Collapsed;

    private static void Underline(ToggleButton button) => button.BorderThickness = new Thickness(1, 1, 1, button.IsChecked == true ? 2 : 1);

    private long _choiceRevision;
    private bool _disposed;
    private ThumbnailGallery? _gallery;
    private Task _pending = Task.CompletedTask;
    private Exception? _pendingSaveFailure;
    private BrowserViewSettings? _settings;

    /// <summary>Creates mutually exclusive buttons without opening settings or acquiring a source.</summary>
    public BrowserViewSelector() : this(false) { }

    /// <summary>Creates a view switcher with the thumbnail command first for a file browser.</summary>
    public BrowserViewSelector(bool thumbnailsFirst)
    {
        _thumbnailsFirst = thumbnailsFirst;
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/ExploreChoiceResources.xaml"),
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        if (thumbnailsFirst)
        {
            buttons.Spacing = 0;
            foreach (var button in new[] { _list, _thumbnails })
            {
                button.BorderThickness = new Thickness(0, 0, 0, 2);
                // Balance the selection underline so the glyph shares the other commands' center.
                button.Padding = new Thickness(0, 2, 0, 0);
                button.CornerRadius = new CornerRadius(2);
            }
            _list.Content = new FontIcon { Glyph = "\uE80A", FontSize = 14 };
        }
        AutomationProperties.SetAutomationId(_size, "Browser.View.ThumbnailSize");
        buttons.Children.Add(_size);
        _size.ValueChanged += OnSizeChanged;
        buttons.Children.Add(thumbnailsFirst ? _thumbnails : _list);
        buttons.Children.Add(thumbnailsFirst ? _list : _thumbnails);
        Content = buttons;
        AutomationProperties.SetAutomationId(_list, "Browser.View.List");
        AutomationProperties.SetAutomationId(_thumbnails, "Browser.View.Thumbnails");
        _list.Click += OnListClick;
        _thumbnails.Click += OnThumbnailsClick;
        IsEnabled = false;
    }

    /// <summary>Detaches native events immediately and waits for already accepted preference writes.</summary>
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            IsEnabled = false;
            _size.ValueChanged -= OnSizeChanged;
            _list.Click -= OnListClick;
            _thumbnails.Click -= OnThumbnailsClick;
            if (_gallery is not null)
            {
                _gallery.ViewModeChanged -= OnViewModeChanged;
            }

            _gallery = null;
        }

        await _pending;
        SettingsFailed = null;
        if (_pendingSaveFailure is { } failure)
        {
            throw new IOException("The last browser view choice could not be saved.", failure);
        }
    }

    /// <summary>Connects a retained gallery without settings; its host explicitly refreshes live display strings.</summary>
    /// <param name="gallery">The existing gallery.</param>
    /// <param name="strings">The current shared display catalog.</param>
    /// <exception cref="InvalidOperationException">The selector was already configured.</exception>
    public void Initialize(ThumbnailGallery gallery, IStringCatalog strings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(gallery);
        ArgumentNullException.ThrowIfNull(strings);
        if (_gallery is not null)
        {
            throw new InvalidOperationException("The browser view selector is already configured.");
        }

        _gallery = gallery;
        SetStrings(strings);
        gallery.ViewModeChanged += OnViewModeChanged;
        RefreshChecks();
        IsEnabled = true;
    }

    /// <summary>Refreshes explicit-host captions without changing view, source, selection or persistence.</summary>
    /// <param name="strings">The host's current shared display catalog.</param>
    public void SetStrings(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var sizeCaption = strings.GetString("Browser.View.ThumbnailSize");
        AutomationProperties.SetName(_size, sizeCaption);
        ToolTipService.SetToolTip(_size, sizeCaption);
        foreach (var (button, key) in new[] { (_list, "Browser.View.Details"), (_thumbnails, "Browser.View.Thumbnails") })
        {
            var caption = strings.GetString(key);
            if (_useLabels)
            {
                button.Content = strings.GetString(button == _list ? "Browser.View.Details" : "Browser.View.ThumbnailsLabel");
            }
            AutomationProperties.SetName(button, caption);
            ToolTipService.SetToolTip(button, caption);
        }
    }

    /// <summary>Reports a recoverable workflow read or write failure without undoing a user's visual choice.</summary>
    public event EventHandler<Exception>? SettingsFailed;

    /// <summary>Connects retained controls, common live strings and an optional workflow setting once.</summary>
    /// <param name="gallery">The browser's existing native gallery.</param>
    /// <param name="localization">The window's shared live localization owner.</param>
    /// <param name="settings">Optional persistence; the development gallery may omit it.</param>
    /// <returns>Completion of initial preference loading. A newer user choice always wins.</returns>
    /// <exception cref="InvalidOperationException">The selector was already configured.</exception>
    public async Task InitializeAsync(ThumbnailGallery gallery, LocalizationController localization,
        BrowserViewSettings? settings = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(gallery);
        ArgumentNullException.ThrowIfNull(localization);
        if (_gallery is not null)
        {
            throw new InvalidOperationException("The browser view selector is already configured.");
        }

        _gallery = gallery;
        _settings = settings;
        if (_useLabels)
        {
            localization.Bind(_list, ContentControl.ContentProperty, "Browser.View.Details");
            localization.Bind(_thumbnails, ContentControl.ContentProperty, "Browser.View.ThumbnailsLabel");
        }

        Bind(_size, "Browser.View.ThumbnailSize", localization);
        Bind(_list, _useLabels || _thumbnailsFirst ? "Browser.View.Details" : "Browser.View.List", localization);
        Bind(_thumbnails, "Browser.View.Thumbnails", localization);
        gallery.ViewModeChanged += OnViewModeChanged;
        RefreshChecks();
        IsEnabled = true;
        if (settings is null)
        {
            return;
        }

        var revision = _choiceRevision;
        try
        {
            var saved = await settings.LoadAsync(gallery.ViewMode);
            if (!_disposed && revision == _choiceRevision)
            {
                gallery.ViewMode = saved;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            if (!_disposed)
            {
                SettingsFailed?.Invoke(this, error);
            }
        }
    }

    /// <summary>Binds tooltip and assistive text through the common catalog and the window's existing language selection.</summary>
    private static void Bind(Control button, string key, LocalizationController localization)
    {
        localization.Bind(button, AutomationProperties.NameProperty,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
        localization.Bind(button, ToolTipService.ToolTipProperty,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    private void OnSizeChanged(object sender, RangeBaseValueChangedEventArgs args)
    {
        if (_syncing || _disposed || _gallery is null)
        {
            return;
        }

        var step = (int)Math.Round(args.NewValue);
        if (step > 0)
        {
            _gallery.SetThumbnailSize(step);
        }

        var mode = step == 0 ? BrowserViewMode.List : BrowserViewMode.Thumbnails;
        if (_gallery.ViewMode != mode)
        {
            Choose(mode);
        }
        else
        {
            // A late settings read must not undo a drag. Don't write a preference on every tick.
            ++_choiceRevision;
        }
    }

    /// <summary>Applies the list button's explicit choice; clicking the active choice keeps it selected.</summary>
    private void OnListClick(object sender, RoutedEventArgs args)
    {
        Choose(BrowserViewMode.List);
    }

    /// <summary>Applies the thumbnail button's explicit choice without changing source or selection.</summary>
    private void OnThumbnailsClick(object sender, RoutedEventArgs args)
    {
        Choose(BrowserViewMode.Thumbnails);
    }

    /// <summary>Publishes a user choice and queues its durable write after earlier choices.</summary>
    private void Choose(BrowserViewMode mode)
    {
        if (_disposed || _gallery is null)
        {
            return;
        }

        ++_choiceRevision;
        _gallery.ViewMode = mode;
        RefreshChecks();
        if (_settings is { } settings)
        {
            _pending = SaveAsync(_pending, settings, mode);
        }
    }

    /// <summary>Preserves selection order without blocking pointer input while file locks are held.</summary>
    private async Task SaveAsync(Task previous, BrowserViewSettings settings, BrowserViewMode mode)
    {
        await previous;
        try
        {
            await settings.SaveAsync(mode);
            _pendingSaveFailure = null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            _pendingSaveFailure = error;
            if (!_disposed)
            {
                SettingsFailed?.Invoke(this, error);
            }
        }
    }

    /// <summary>Reflects programmatic changes without storing a new user preference.</summary>
    private void OnViewModeChanged(object? sender, EventArgs args)
    {
        RefreshChecks();
    }

    /// <summary>Maintains exactly one checked button after native ToggleButton input.</summary>
    private void RefreshChecks()
    {
        _syncing = true;
        try
        {
            _size.Value = _gallery?.ViewMode == BrowserViewMode.Thumbnails ? _gallery.ThumbnailSizeStep : 0;
        }
        finally
        {
            _syncing = false;
        }
        _list.IsChecked = _gallery?.ViewMode == BrowserViewMode.List;
        _thumbnails.IsChecked = _gallery?.ViewMode == BrowserViewMode.Thumbnails;
    }
}
