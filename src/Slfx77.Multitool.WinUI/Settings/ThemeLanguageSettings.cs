using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Edits window-owned display preferences in place and serializes writes to one application's store.</summary>
/// <remarks>
///     The original settings page, kept for applications that have not adopted <see cref="SettingsView" />: a view
///     with the Appearance and Language sections and <see cref="AdditionalContent" /> as an untitled block after them.
///     The automation identifiers, the preferences file and the save order are unchanged.
///     The host drains this control before disposing the localization controller or source workspace.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class ThemeLanguageSettings : UserControl, IAsyncDisposable
{
    private readonly ContentControl _additional = new();
    private readonly SettingsView _view;

    /// <summary>Creates the common settings view without opening a source or changing its controls.</summary>
    /// <param name="localization">The controller owned by this window.</param>
    /// <param name="applicationId">The existing application's portable settings directory name.</param>
    /// <param name="themeRoot">The retained root receiving the inheritable WinUI theme.</param>
    public ThemeLanguageSettings(LocalizationController localization, string applicationId, FrameworkElement themeRoot)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(themeRoot);
        _view = new SettingsView(localization, applicationId, themeRoot).AddAppearance().AddLanguage();
        _view.AddUntitled(_additional);
        Content = _view;
    }

    /// <summary>Optional app-specific settings links displayed after the common preferences.</summary>
    public object? AdditionalContent
    {
        get => _additional.Content;
        set => _additional.Content = value;
    }

    /// <summary>Drains initialization and ordered saves before releasing the settings store.</summary>
    /// <returns>Completion of all already-authorized preference writes.</returns>
    public ValueTask DisposeAsync()
    {
        return _view.DisposeAsync();
    }

    /// <summary>Loads the saved preference once; malformed files remain intact and appear as a visible error.</summary>
    /// <returns>The retained initialization task.</returns>
    public Task InitializeAsync()
    {
        return _view.InitializeAsync();
    }
}
