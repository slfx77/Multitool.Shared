using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Loads, applies and saves the window's theme and display language for whichever selectors a page shows.</summary>
/// <remarks>
///     Moved unchanged in behavior from <see cref="ThemeLanguageSettings" />: preferences load once, apply at once and
///     save in selection order through <see cref="PreferencesStore" />, whose version 1 format does not change. A page
///     that shows only the theme selector still applies the saved language, and the reverse. Use on the UI thread.
/// </remarks>
internal sealed class PreferencesController : IAsyncDisposable
{
    private readonly Action _clearError;
    private readonly LocalizationController _localization;
    private readonly Action<string, string> _showError;
    private readonly PreferencesStore _store;
    private readonly FrameworkElement _themeRoot;
    private ApplicationPreferences _current = new();
    private bool _disposed;
    private ComboBox? _language;
    private Task? _load;
    private bool _loading;
    private Task _pending = Task.CompletedTask;
    private bool _ready;
    private ComboBox? _theme;

    /// <summary>Creates the controller without reading the store.</summary>
    /// <param name="localization">The window's controller.</param>
    /// <param name="applicationId">The application's portable settings directory name.</param>
    /// <param name="themeRoot">The retained root receiving the inheritable WinUI theme.</param>
    /// <param name="showError">Shows a keyed error with its original message.</param>
    /// <param name="clearError">Hides the error after a successful save.</param>
    public PreferencesController(LocalizationController localization, string applicationId,
        FrameworkElement themeRoot, Action<string, string> showError, Action clearError)
    {
        _localization = localization;
        _themeRoot = themeRoot;
        _showError = showError;
        _clearError = clearError;
        _store = new PreferencesStore(SettingsLocation.ForApplication(applicationId));
    }

    /// <summary>Drains loading and ordered saves before releasing the store.</summary>
    /// <returns>Completion of all already-authorized preference writes.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_theme is not null)
        {
            _theme.SelectionChanged -= OnSelectionChanged;
        }

        if (_language is not null)
        {
            _language.SelectionChanged -= OnSelectionChanged;
        }

        if (_load is not null)
        {
            await _load;
        }

        await _pending;
        _store.Dispose();
    }

    /// <summary>Creates the theme selector with its existing automation identifiers.</summary>
    /// <param name="showsHeader">Whether the selector carries its own label.</param>
    /// <returns>The selector, disabled until preferences load.</returns>
    public ComboBox CreateThemeSelector(bool showsHeader = true)
    {
        _theme = new ComboBox { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };
        if (showsHeader)
        {
            Bind(_theme, ComboBox.HeaderProperty, "Settings.Theme");
        }

        Bind(_theme, AutomationProperties.NameProperty, "Settings.Theme");
        AutomationProperties.SetAutomationId(_theme, "Settings.Theme");
        foreach (var mode in Enum.GetValues<ThemeMode>())
        {
            _theme.Items.Add(Choice("Settings." + mode, mode, "Settings.Theme." + mode));
        }

        _theme.SelectionChanged += OnSelectionChanged;
        return _theme;
    }

    /// <summary>Creates the display language selector with its existing automation identifiers.</summary>
    /// <param name="showsHeader">Whether the selector carries its own label.</param>
    /// <returns>The selector, disabled until preferences load.</returns>
    public ComboBox CreateLanguageSelector(bool showsHeader = true)
    {
        _language = new ComboBox
        { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = false };
        if (showsHeader)
        {
            Bind(_language, ComboBox.HeaderProperty, "Settings.Language");
        }

        Bind(_language, AutomationProperties.NameProperty, "Settings.Language");
        AutomationProperties.SetAutomationId(_language, "Settings.Language");
        _language.Items.Add(Choice("Settings.System", "", "Settings.Language.System"));
        _language.Items.Add(Choice("Settings.English", "en-US", "Settings.Language.en-US"));
        _language.Items.Add(Choice("Settings.Pseudo", "qps-ploc", "Settings.Language.qps-ploc"));
        _language.SelectionChanged += OnSelectionChanged;
        return _language;
    }

    /// <summary>Selects the system's theme and language again; the selectors save it as any other choice.</summary>
    public void Restore()
    {
        if (!_ready || _disposed)
        {
            return;
        }

        if (_theme is not null)
        {
            _theme.SelectedItem = _theme.Items.OfType<ComboBoxItem>().First(item => Equals(item.Tag, ThemeMode.System));
        }

        if (_language is not null)
        {
            _language.SelectedIndex = 0;
        }
    }

    /// <summary>Loads the saved preference once; malformed files remain intact and appear as a visible error.</summary>
    /// <returns>The retained load task.</returns>
    public Task LoadAsync()
    {
        return _load ??= LoadCoreAsync();
    }

    /// <summary>Loads, applies, and reflects preferences without saving initialization events.</summary>
    /// <returns>Completion of the bounded settings read and UI update.</returns>
    private async Task LoadCoreAsync()
    {
        _loading = true;
        try
        {
            var preferences = await _store.LoadAsync();
            if (_disposed)
            {
                return;
            }

            _current = preferences;
            _localization.Language.SetLanguage(preferences.Language);
            if (_theme is not null)
            {
                _theme.SelectedItem =
                    _theme.Items.OfType<ComboBoxItem>().First(item => Equals(item.Tag, preferences.Theme));
            }

            if (_language is not null)
            {
                EnsureLanguage(preferences.Language);
                _language.SelectedItem = _language.Items.OfType<ComboBoxItem>().First(item =>
                    string.Equals(item.Tag as string, preferences.Language, StringComparison.OrdinalIgnoreCase));
            }

            ApplyTheme(preferences.Theme);
            _ready = true;
            if (_theme is not null)
            {
                _theme.IsEnabled = true;
            }

            if (_language is not null)
            {
                _language.IsEnabled = true;
            }
        }
        catch (Exception exception)
        {
            if (!_disposed)
            {
                _showError("Settings.LoadError", exception.Message);
            }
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
        if (_disposed || _loading || !_ready)
        {
            return;
        }

        ThemeMode? theme = null;
        if (_theme is null)
        {
            theme = _current.Theme;
        }
        else if (_theme.SelectedItem is ComboBoxItem { Tag: ThemeMode selected })
        {
            theme = selected;
        }

        string? language = null;
        if (_language is null)
        {
            language = _current.Language;
        }
        else if (_language.SelectedItem is ComboBoxItem { Tag: string chosen })
        {
            language = chosen;
        }

        if (theme is null || language is null)
        {
            return;
        }

        try
        {
            if (ReferenceEquals(sender, _language))
            {
                _localization.Language.SetLanguage(language);
            }

            ApplyTheme(theme.Value);
            _current = new ApplicationPreferences(theme.Value, _localization.Language.Language);
            _pending = SaveAsync(_pending, _current);
        }
        catch (Exception exception)
        {
            _showError("Settings.ApplyError", exception.Message);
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
            if (!_disposed)
            {
                _clearError();
            }
        }
        catch (Exception exception)
        {
            if (!_disposed)
            {
                _showError("Settings.SaveError", exception.Message);
            }
        }
    }

    /// <summary>Retains an existing valid saved culture while identifying its untranslated text fallback honestly.</summary>
    /// <param name="language">The previously saved culture name.</param>
    private void EnsureLanguage(string language)
    {
        if (_language!.Items.OfType<ComboBoxItem>().Any(item =>
                string.Equals(item.Tag as string, language, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _language.Items.Add(Choice("Settings.Fallback", language, "Settings.Language." + language,
            CultureInfo.GetCultureInfo(language).NativeName));
    }

    /// <summary>Builds one stable selector item with a localized caption and invariant identifier.</summary>
    /// <param name="key">The complete common caption key.</param>
    /// <param name="tag">The invariant preference value.</param>
    /// <param name="id">The stable automation identifier.</param>
    /// <param name="arguments">Captured values for fallback-language captions.</param>
    /// <returns>A stable item whose visual and accessible captions refresh without replacing its preference value.</returns>
    private ComboBoxItem Choice(string key, object tag, string id, params object?[] arguments)
    {
        var item = new ComboBoxItem { Tag = tag };
        _localization.BindChoice(item, SettingsTextBinding.Renderer(_localization, key, arguments));
        AutomationProperties.SetAutomationId(item, id);
        return item;
    }

    /// <summary>Binds common settings text through the window's language selection.</summary>
    private void Bind(DependencyObject target, DependencyProperty property, string key)
    {
        SettingsTextBinding.Bind(_localization, target, property, key);
    }

    /// <summary>Applies the theme to the retained content root.</summary>
    /// <param name="theme">The selected portable theme.</param>
    private void ApplyTheme(ThemeMode theme)
    {
        _themeRoot.RequestedTheme = theme switch
        {
            ThemeMode.Dark => ElementTheme.Dark,
            ThemeMode.Light => ElementTheme.Light,
            _ => ElementTheme.Default
        };
    }
}
