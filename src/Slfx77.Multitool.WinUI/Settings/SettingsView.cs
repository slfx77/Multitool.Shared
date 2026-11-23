using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The common settings page: opt-in shared sections and application sections, in the order added.</summary>
/// <remarks>
///     Compose on the UI thread: add sections, then call <see cref="InitializeAsync" />; adding after that throws.
///     Each section is a card with a level 2 heading under the page's level 1 title, in a 620-pixel column that
///     scrolls. Theme and language keep their automation identifiers (<c>Settings.Theme</c>, <c>Settings.Language</c>
///     and their choices), and the saved preferences load once even when the page shows only one of them. The host
///     calls <see cref="RefreshAsync" /> when Settings becomes the visible destination, and drains the view with
///     <see cref="DisposeAsync" /> before disposing the localization controller or the cache owner.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class SettingsView : UserControl, IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly LocalizationController _localization;
    private readonly PreferencesController _preferences;
    private readonly StackPanel _sectionPanel = new() { Spacing = 16 };
    private readonly List<SettingsSection> _sections = [];
    private readonly InfoBar _status = new() { IsClosable = true, Severity = InfoBarSeverity.Error };
    private bool _appearance;
    private Task? _disposal;
    private Task? _initialization;
    private bool _language;
    private bool _thumbnailCache;

    /// <summary>Creates an empty page without opening a store, a cache or a source.</summary>
    /// <param name="localization">The controller owned by this window.</param>
    /// <param name="applicationId">The application's portable settings directory name.</param>
    /// <param name="themeRoot">The retained root receiving the inheritable WinUI theme.</param>
    /// <exception cref="ArgumentNullException">The controller or theme root is null.</exception>
    public SettingsView(LocalizationController localization, string applicationId, FrameworkElement themeRoot)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(themeRoot);
        _localization = localization;
        _preferences = new PreferencesController(localization, applicationId, themeRoot, ShowError,
            () => _status.IsOpen = false);
        Localization.Localization.SetContext(this, localization);
        Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml") });
        var panel = new StackPanel { Spacing = 16, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        var title = new TextBlock { FontSize = 24 };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        SettingsTextBinding.Bind(localization, title, TextBlock.TextProperty, "Settings.Title");
        panel.Children.Add(title);
        panel.Children.Add(_sectionPanel);
        panel.Children.Add(_status);
        // Keep the native ComboBox focus outline inside the scrollable extent.
        // ScrollViewer padding clips the template's four-pixel outward highlight.
        Content = new ScrollViewer
        {
            Content = new Border { Padding = new Thickness(24), Child = panel },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    /// <summary>Adds the shared Appearance section: the theme selector.</summary>
    /// <returns>This view, for chaining.</returns>
    /// <exception cref="InvalidOperationException">The view is initialized or already shows Appearance.</exception>
    public SettingsView AddAppearance()
    {
        ThrowIfSealed();
        if (_appearance)
        {
            throw new InvalidOperationException("The settings view already shows Appearance.");
        }

        _appearance = true;
        AddSection(new SettingsSection("Settings.Appearance", Heading("Settings.Appearance"),
            _preferences.CreateThemeSelector()));
        return this;
    }

    /// <summary>Adds the shared Language section: the display language selector and its note.</summary>
    /// <returns>This view, for chaining.</returns>
    /// <exception cref="InvalidOperationException">The view is initialized or already shows Language.</exception>
    public SettingsView AddLanguage()
    {
        ThrowIfSealed();
        if (_language)
        {
            throw new InvalidOperationException("The settings view already shows Language.");
        }

        _language = true;
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(_preferences.CreateLanguageSelector());
        var help = new TextBlock { TextWrapping = TextWrapping.Wrap };
        SettingsTextBinding.Bind(_localization, help, TextBlock.TextProperty, "Settings.LanguageHelp");
        content.Children.Add(help);
        AddSection(new SettingsSection("Settings.LanguageSection", Heading("Settings.LanguageSection"), content));
        return this;
    }

    /// <summary>Adds the shared thumbnail cache section for one application's cache owner.</summary>
    /// <param name="cache">The owner the application's producers already use; the view never disposes it.</param>
    /// <returns>This view, for chaining.</returns>
    /// <exception cref="ArgumentNullException">The cache is null.</exception>
    /// <exception cref="InvalidOperationException">The view is initialized or already shows the cache section.</exception>
    /// <remarks>
    ///     The section shows the size in use, the limit slider (Off, then 16 MB steps to 16 GB), Clear, the folder and
    ///     Open folder. Its automation identifiers start with <c>Settings.ThumbnailCache</c>.
    /// </remarks>
    public SettingsView AddThumbnailCache(ApplicationThumbnailCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ThrowIfSealed();
        if (_thumbnailCache)
        {
            throw new InvalidOperationException("The settings view already shows the thumbnail cache.");
        }

        _thumbnailCache = true;
        var section = new ThumbnailCacheSection(cache, _localization, FindStyle("MultitoolIoTextBoxStyle"));
        AddSection(section.CreateSection(Heading("Settings.ThumbnailCache.Title")));
        return this;
    }

    /// <summary>Adds an application section after the sections already added.</summary>
    /// <param name="section">The section; its header is bound by the application.</param>
    /// <returns>This view, for chaining.</returns>
    /// <exception cref="ArgumentNullException">The section is null.</exception>
    /// <exception cref="InvalidOperationException">The view is initialized or the section was already added.</exception>
    public SettingsView AddSection(SettingsSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        ThrowIfSealed();
        if (_sections.Contains(section))
        {
            throw new InvalidOperationException("The section was already added.");
        }

        _sections.Add(section);
        _sectionPanel.Children.Add(section.Header is null ? section.Content : Card(section));
        return this;
    }

    /// <summary>
    ///     Loads the saved preferences once (when Appearance or Language is shown), then initializes each section in
    ///     order.
    /// </summary>
    /// <returns>The retained initialization task.</returns>
    public Task InitializeAsync()
    {
        return _initialization ??= InitializeCoreAsync();
    }

    /// <summary>Refreshes each section; the host calls it when Settings becomes the visible destination.</summary>
    /// <returns>Completion of every section's refresh.</returns>
    public async Task RefreshAsync()
    {
        if (_disposal is not null)
        {
            return;
        }

        await InitializeAsync();
        foreach (var section in _sections)
        {
            if (section.Refresh is { } refresh)
            {
                await RunAsync(refresh);
            }
        }
    }

    /// <summary>Drains initialization, every section's accepted work and ordered preference saves.</summary>
    /// <returns>The retained retirement task.</returns>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(_disposal ??= DisposeCoreAsync());
    }

    /// <summary>Adds the legacy untitled block used by <see cref="ThemeLanguageSettings.AdditionalContent" />.</summary>
    /// <param name="content">The block's host.</param>
    internal void AddUntitled(UIElement content)
    {
        AddSection(new SettingsSection(content));
    }

    /// <summary>Loads preferences, then initializes sections without letting one failure stop the others.</summary>
    /// <remarks>A page that shows neither Appearance nor Language leaves the window's theme and language alone.</remarks>
    private async Task InitializeCoreAsync()
    {
        if (_appearance || _language)
        {
            await _preferences.LoadAsync();
        }

        foreach (var section in _sections)
        {
            if (section.Initialize is { } initialize)
            {
                await RunAsync(initialize);
            }
        }
    }

    /// <summary>Retires sections in order, then preferences.</summary>
    private async Task DisposeCoreAsync()
    {
        await _lifetime.CancelAsync();
        if (_initialization is not null)
        {
            try
            {
                await _initialization;
            }
            catch (Exception error)
            {
                Debug.WriteLine(error);
            }
        }

        foreach (var section in _sections)
        {
            if (section.Retire is { } retire)
            {
                try
                {
                    await retire();
                }
                catch (Exception error)
                {
                    Debug.WriteLine(error);
                }
            }
        }

        await _preferences.DisposeAsync();
        _lifetime.Dispose();
    }

    /// <summary>Runs one section callback; cancellation at retirement and section failures stay inside the section.</summary>
    private async Task RunAsync(Func<CancellationToken, Task> callback)
    {
        try
        {
            await callback(_lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // The view is retiring; the section's own retirement drains what it accepted.
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
        }
    }

    /// <summary>Wraps a titled section in the shared card with a level 2 heading.</summary>
    private Border Card(SettingsSection section)
    {
        var header = section.Header!;
        AutomationProperties.SetHeadingLevel(header, AutomationHeadingLevel.Level2);
        header.TextWrapping = TextWrapping.Wrap;
        if (header.ReadLocalValue(FrameworkElement.StyleProperty) == DependencyProperty.UnsetValue)
        {
            // The subtitle ramp (20 px semibold), set directly as the page title sets its size.
            header.FontSize = 20;
            header.FontWeight = FontWeights.SemiBold;
        }

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(header);
        if (section.Description is { } description)
        {
            description.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(description);
        }

        body.Children.Add(section.Content);
        var card = new Border
            { Style = FindStyle("MultitoolCardBorderStyle"), Padding = new Thickness(16), Child = body };
        AutomationProperties.SetAutomationId(card, section.AutomationId ?? string.Empty);
        return card;
    }

    /// <summary>Looks up a shared style; a missing key leaves the control's default look and never throws.</summary>
    /// <param name="key">The style key in the merged theme dictionary.</param>
    /// <returns>The style, or null when the theme does not supply it.</returns>
    private Style? FindStyle(string key)
    {
        try
        {
            return Resources[key] as Style;
        }
        catch (Exception error) when (error is KeyNotFoundException or COMException)
        {
            Debug.WriteLine(error);
            return null;
        }
    }

    /// <summary>Creates a shared section heading bound to a common key.</summary>
    private TextBlock Heading(string key)
    {
        var heading = new TextBlock();
        SettingsTextBinding.Bind(_localization, heading, TextBlock.TextProperty, key);
        return heading;
    }

    /// <summary>Displays a keyed preference failure without replacing the current page.</summary>
    /// <param name="key">The complete common error key.</param>
    /// <param name="message">The original diagnostic text.</param>
    private void ShowError(string key, string message)
    {
        SettingsTextBinding.Bind(_localization, _status, InfoBar.MessageProperty, key, message);
        _status.IsOpen = true;
    }

    /// <summary>Rejects composition after initialization started.</summary>
    private void ThrowIfSealed()
    {
        if (_initialization is not null || _disposal is not null)
        {
            throw new InvalidOperationException("Add settings sections before the view is initialized.");
        }
    }
}
