using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Edits window-owned display preferences in place and serializes writes to one application's store.</summary>
/// <remarks>The host drains this control before disposing the localization controller or source workspace.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class ThemeLanguageSettings : UserControl, IAsyncDisposable
{
    private readonly ContentControl _additional = new();

    private readonly ComboBox _language = new()
        { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };

    private readonly LocalizationController _localization;
    private readonly InfoBar _status = new() { IsClosable = true, Severity = InfoBarSeverity.Error };
    private readonly PreferencesStore _store;

    private readonly ComboBox _theme = new()
        { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };

    private readonly FrameworkElement _themeRoot;
    private bool _disposed;
    private Task? _initialization;
    private bool _loading;
    private Task _pending = Task.CompletedTask;
    private bool _ready;

    /// <summary>Creates the common settings view without opening a source or changing its controls.</summary>
    /// <param name="localization">The controller owned by this window.</param>
    /// <param name="applicationId">The existing application's portable settings directory name.</param>
    /// <param name="themeRoot">The retained root receiving the inheritable WinUI theme.</param>
    public ThemeLanguageSettings(LocalizationController localization, string applicationId, FrameworkElement themeRoot)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(themeRoot);
        _localization = localization;
        _themeRoot = themeRoot;
        _store = new PreferencesStore(SettingsLocation.ForApplication(applicationId));
        Localization.Localization.SetContext(this, localization);
        var panel = new StackPanel { Spacing = 16, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        var title = new TextBlock { FontSize = 24 };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        Bind(title, TextBlock.TextProperty, "Title");
        panel.Children.Add(title);
        Bind(_theme, ComboBox.HeaderProperty, "Theme");
        Bind(_theme, AutomationProperties.NameProperty, "Theme");
        Bind(_language, ComboBox.HeaderProperty, "Language");
        Bind(_language, AutomationProperties.NameProperty, "Language");
        AutomationProperties.SetAutomationId(_theme, "Settings.Theme");
        AutomationProperties.SetAutomationId(_language, "Settings.Language");
        foreach (var mode in Enum.GetValues<ThemeMode>())
            _theme.Items.Add(Choice(mode.ToString(), mode, "Settings.Theme." + mode));
        _language.Items.Add(Choice("System", "", "Settings.Language.System"));
        _language.Items.Add(Choice("English", "en-US", "Settings.Language.en-US"));
        _language.Items.Add(Choice("Pseudo", "qps-ploc", "Settings.Language.qps-ploc"));
        _theme.SelectionChanged += OnSelectionChanged;
        _language.SelectionChanged += OnSelectionChanged;
        panel.Children.Add(_theme);
        panel.Children.Add(_language);
        var help = new TextBlock { TextWrapping = TextWrapping.Wrap };
        Bind(help, TextBlock.TextProperty, "LanguageHelp");
        panel.Children.Add(help);
        panel.Children.Add(_additional);
        panel.Children.Add(_status);
        // Keep the native ComboBox focus outline inside the scrollable extent.
        // ScrollViewer padding clips the template's four-pixel outward highlight.
        Content = new ScrollViewer
        {
            Content = new Border { Padding = new Thickness(24), Child = panel },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    /// <summary>Optional app-specific settings links displayed after the common preferences.</summary>
    public object? AdditionalContent
    {
        get => _additional.Content;
        set => _additional.Content = value;
    }

    /// <summary>Drains initialization and ordered saves before releasing the settings store.</summary>
    /// <returns>Completion of all already-authorized preference writes.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        _theme.SelectionChanged -= OnSelectionChanged;
        _language.SelectionChanged -= OnSelectionChanged;
        if (_initialization is not null) await _initialization;
        await _pending;
        _store.Dispose();
    }

    /// <summary>Loads the saved preference once; malformed files remain intact and appear as a visible error.</summary>
    /// <returns>The retained initialization task.</returns>
    public Task InitializeAsync()
    {
        return _initialization ??= LoadAsync();
    }

    /// <summary>Loads, applies, and reflects preferences without saving initialization events.</summary>
    /// <returns>Completion of the bounded settings read and UI update.</returns>
    private async Task LoadAsync()
    {
        _loading = true;
        try
        {
            var preferences = await _store.LoadAsync();
            if (_disposed) return;
            _localization.Language.SetLanguage(preferences.Language);
            _theme.SelectedItem =
                _theme.Items.OfType<ComboBoxItem>().First(item => Equals(item.Tag, preferences.Theme));
            EnsureLanguage(preferences.Language);
            _language.SelectedItem = _language.Items.OfType<ComboBoxItem>().First(item =>
                string.Equals(item.Tag as string, preferences.Language, StringComparison.OrdinalIgnoreCase));
            ApplyTheme(preferences.Theme);
            _ready = true;
            _theme.IsEnabled = _language.IsEnabled = true;
        }
        catch (Exception exception)
        {
            if (!_disposed) ShowError("LoadError", exception.Message);
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Applies explicit user choices immediately and appends their writes in selection order.</summary>
    /// <param name="sender">The changed common selector.</param>
    /// <param name="args">The selection notification.</param>
    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (_disposed || _loading || !_ready || _theme.SelectedItem is not ComboBoxItem { Tag: ThemeMode theme } ||
            _language.SelectedItem is not ComboBoxItem { Tag: string language }) return;
        try
        {
            if (ReferenceEquals(sender, _language)) _localization.Language.SetLanguage(language);
            ApplyTheme(theme);
            _pending = SaveAsync(_pending, new ApplicationPreferences(theme, _localization.Language.Language));
        }
        catch (Exception exception)
        {
            ShowError("ApplyError", exception.Message);
        }
    }

    /// <summary>Waits for the earlier snapshot before saving the current one.</summary>
    /// <param name="previous">The prior write, which reports its own failure.</param>
    /// <param name="preferences">The immutable selection snapshot.</param>
    /// <returns>Completion of this ordered save and optional feedback.</returns>
    private async Task SaveAsync(Task previous, ApplicationPreferences preferences)
    {
        await previous;
        try
        {
            await _store.SaveAsync(preferences);
            if (!_disposed) _status.IsOpen = false;
        }
        catch (Exception exception)
        {
            if (!_disposed) ShowError("SaveError", exception.Message);
        }
    }

    /// <summary>Retains an existing valid saved culture while identifying its untranslated text fallback honestly.</summary>
    /// <param name="language">The previously saved culture name.</param>
    private void EnsureLanguage(string language)
    {
        if (_language.Items.OfType<ComboBoxItem>().Any(item =>
                string.Equals(item.Tag as string, language, StringComparison.OrdinalIgnoreCase))) return;
        _language.Items.Add(Choice("Fallback", language, "Settings.Language." + language,
            CultureInfo.GetCultureInfo(language).NativeName));
    }

    /// <summary>Builds one stable selector item with a localized caption and invariant identifier.</summary>
    /// <param name="key">The common caption key.</param>
    /// <param name="tag">The invariant preference value.</param>
    /// <param name="id">The stable automation identifier.</param>
    /// <param name="arguments">Captured values for fallback-language captions.</param>
    /// <returns>A stable item whose visual and accessible captions refresh without replacing its preference value.</returns>
    private ComboBoxItem Choice(string key, object tag, string id, params object?[] arguments)
    {
        var item = new ComboBoxItem { Tag = tag };
        _localization.BindChoice(item, CreateRenderer(key, arguments));
        AutomationProperties.SetAutomationId(item, id);
        return item;
    }

    /// <summary>Binds common settings text through the window's language selection.</summary>
    /// <param name="target">The retained target.</param>
    /// <param name="property">The display property.</param>
    /// <param name="key">The common settings resource.</param>
    /// <param name="arguments">Immutable formatting values.</param>
    private void Bind(DependencyObject target, DependencyProperty property, string key, params object?[] arguments)
    {
        _localization.Bind(target, property, CreateRenderer(key, arguments));
    }

    /// <summary>Captures settings arguments once for display properties that share the same language-aware formatter.</summary>
    /// <param name="key">The common settings resource suffix.</param>
    /// <param name="arguments">Formatting values copied before a selector or control is bound.</param>
    /// <returns>A pure renderer using the settings catalog and current window pseudo-localization policy.</returns>
    private Func<IStringCatalog, string> CreateRenderer(string key, object?[] arguments)
    {
        var captured = (object?[])arguments.Clone();
        var resourceKey = "Settings." + key;
        return catalog =>
        {
            var settings = SettingsStrings.Create(catalog.Culture, _localization.Language.IsPseudoLocalized);
            return captured.Length == 0 ? settings.GetString(resourceKey) : settings.Format(resourceKey, captured);
        };
    }

    /// <summary>Displays a keyed failure without replacing the current page.</summary>
    /// <param name="key">The common error resource.</param>
    /// <param name="message">The original diagnostic text.</param>
    private void ShowError(string key, string message)
    {
        Bind(_status, InfoBar.MessageProperty, key, message);
        _status.IsOpen = true;
    }

    /// <summary>Applies the theme to the retained content root.</summary>
    /// <param name="theme">The selected portable theme.</param>
    private void ApplyTheme(ThemeMode theme)
    {
        _themeRoot.RequestedTheme = theme switch
        {
            ThemeMode.Dark => ElementTheme.Dark, ThemeMode.Light => ElementTheme.Light, _ => ElementTheme.Default
        };
    }
}
