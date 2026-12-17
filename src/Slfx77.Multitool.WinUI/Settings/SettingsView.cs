using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The common settings page: opt-in shared sections and application sections, in the order added.</summary>
/// <remarks>
///     Compose on the UI thread: add sections, then call <see cref="InitializeAsync" />; adding after that throws.
///     Each section is a card with a level 2 heading under the page's level 1 title, in a column that defaults to 620 DIPs and
///     scrolls. Theme and language keep their automation identifiers (<c>Settings.Theme</c>, <c>Settings.Language</c>
///     and their choices), and the saved preferences load once even when the page shows only one of them. The host
///     calls <see cref="RefreshAsync" /> when Settings becomes the visible destination, and drains the view with
///     <see cref="DisposeAsync" /> before disposing the localization controller or the cache owner.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class SettingsView : UserControl, IAsyncDisposable
{
    /// <summary>The width of the commands at the right end of the rows, so they stand in one column.</summary>
    internal const double CommandWidth = 104;

    private readonly CancellationTokenSource _lifetime = new();
    private readonly LocalizationController _localization;
    private readonly PreferencesController _preferences;
    private readonly StackPanel _sectionPanel = new() { Spacing = 16 };
    private readonly List<SettingsSection> _sections = [];
    private readonly InfoBar _status = new() { IsClosable = true, Severity = InfoBarSeverity.Error };
    private readonly StackPanel _panel = new() { Spacing = 16, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly List<SettingsRow> _rows = [];
    private readonly TextBlock _title = new() { FontSize = 24 };
    private bool _explore;
    private SettingsGroup? _group;
    private SettingsGroup? _personal;
    private ThumbnailCacheSection? _cache;
    private Action? _syncTheme;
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
        var panel = _panel;
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        SettingsTextBinding.Bind(localization, _title, TextBlock.TextProperty, "Settings.Title");
        panel.Children.Add(_title);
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

    /// <summary>Uses the Explore page: groups of rows, with the theme as three small windows. Call before adding sections.</summary>
    /// <remarks>
    ///     Theme and language share one group and the thumbnail cache has its own. <see cref="AddRow" /> adds an
    ///     application's setting to the group added last, and <see cref="AddGroup" /> starts another group.
    /// </remarks>
    public SettingsView UseExploreLayout()
    {
        ThrowIfSealed();
        if (_sections.Count > 0)
        {
            throw new InvalidOperationException("Choose a layout before adding Settings sections.");
        }
        _explore = true;
        // The rail already says where the user is.
        _title.Visibility = Visibility.Collapsed;
        _panel.HorizontalAlignment = HorizontalAlignment.Stretch;
        _panel.MaxWidth = 1012;
        _panel.Spacing = 6;
        _sectionPanel.Spacing = 24;
        SizeChanged += (_, args) =>
        {
            double side = Math.Clamp(args.NewSize.Width * 0.036, 12, 44);
            ((Border)((ScrollViewer)Content).Content).Padding = new Thickness(side, 20, side, 36);
        };
        return this;
    }

    /// <summary>Starts a group of an application's own settings. Only on the Explore page.</summary>
    /// <param name="group">The group with its rows.</param>
    /// <returns>This view, for chaining.</returns>
    public SettingsView AddGroup(SettingsGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        ThrowIfCompact();
        _group = group;
        _rows.AddRange(group.Rows);
        _sectionPanel.Children.Add(group);
        return this;
    }

    /// <summary>Adds an application's own setting to the group added last. Only on the Explore page.</summary>
    /// <param name="row">The setting.</param>
    /// <returns>This view, for chaining.</returns>
    public SettingsView AddRow(SettingsRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        ThrowIfCompact();
        (_group ?? throw new InvalidOperationException("Add a group before its rows.")).Add(row);
        _rows.Add(row);
        return this;
    }

    /// <summary>Adds the command that sets everything back, after a question. Only on the Explore page.</summary>
    /// <param name="application">Resets the application's own settings, or null when it has none.</param>
    /// <returns>This view, for chaining.</returns>
    public SettingsView AddRestoreDefaults(Func<Task>? application = null)
    {
        ThrowIfCompact();
        var button = new Button { HorizontalAlignment = HorizontalAlignment.Right, Height = 32 };
        SettingsTextBinding.Bind(_localization, button, ContentControl.ContentProperty, "Settings.Restore");
        AutomationProperties.SetAutomationId(button, "Settings.Restore");
        button.Click += async (_, _) =>
        {
            if (!await SettingsRestoreDialog.AskAsync(_localization, XamlRoot) || _disposal is not null)
            {
                return;
            }

            _preferences.Restore();
            _cache?.RestoreLimit();
            if (application is not null)
            {
                await RunAsync(_ => application());
            }
        };
        _panel.Children.Insert(_panel.Children.IndexOf(_sectionPanel), button);
        return this;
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
        var theme = _preferences.CreateThemeSelector(showsHeader: !_explore);
        if (_explore)
        {
            return AddPersonal(new SettingsRow(_localization, "Settings.Appearance", "\uE790", Text("Settings.Theme"),
                Text("Settings.ThemeHint"), ThemePreviews.Create(theme, _localization, out _syncTheme)));
        }

        AddSection(new SettingsSection("Settings.Appearance", Heading("Settings.Appearance"), theme));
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
        if (_explore)
        {
            var language = _preferences.CreateLanguageSelector(showsHeader: false);
            (language.Width, language.Height) = (228, 32);
            return AddPersonal(new SettingsRow(_localization, "Settings.LanguageSection", "\uF2B7", Text("Settings.Language"),
                Text("Settings.LanguageHint"), language));
        }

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
        var section = new ThumbnailCacheSection(cache, _localization, FindStyle("MultitoolIoTextBoxStyle")) { UsePortableLocation = _explore };
        _cache = section;
        if (_explore)
        {
            return AddGroup(new SettingsGroup(_localization, "Settings.Storage", Text("Settings.Storage"), null, section.CreateRows()));
        }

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
        _sectionPanel.Children.Add(section.Header is null ? section.Content : _explore ? Block(section) : Card(section));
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
        foreach (var refresh in _sections.Select(section => section.Refresh).Concat(_rows.Select(row => row.Refresh)))
        {
            if (refresh is not null)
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
            _syncTheme?.Invoke();
        }

        foreach (var initialize in _sections.Select(section => section.Initialize).Concat(_rows.Select(row => row.Initialize)))
        {
            if (initialize is not null)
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

        foreach (var retire in _sections.Select(section => section.Retire).Concat(_rows.Select(row => row.Retire)))
        {
            if (retire is not null)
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

    /// <summary>Adds a row to the group of the theme and the language.</summary>
    private SettingsView AddPersonal(SettingsRow row)
    {
        if (_personal is null)
        {
            AddGroup(_personal = new SettingsGroup(_localization, "Settings.Personalization", Text("Settings.Personalization")));
        }

        _personal.Add(row);
        _rows.Add(row);
        return this;
    }

    /// <summary>Shows a section that isn't made of rows as one block under its heading.</summary>
    private static SettingsGroup Block(SettingsSection section)
    {
        var body = new StackPanel { Spacing = 8, Margin = new Thickness(18, 15, 18, 15) };
        if (section.Description is { } description)
        {
            description.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(description);
        }

        body.Children.Add(section.Content);
        var group = new SettingsGroup(section.Header!, section.AutomationId!);
        group.Add(body);
        return group;
    }

    private Func<IStringCatalog, string> Text(string key) => SettingsTextBinding.Renderer(_localization, key);

    private void ThrowIfCompact()
    {
        ThrowIfSealed();
        if (!_explore)
        {
            throw new InvalidOperationException("Rows need the Explore layout.");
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
