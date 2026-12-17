// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>The controls of a setting that holds a file or folder: what is set, Browse and Reset.</summary>
/// <remarks>The application opens the picker, checks the choice and shows the result with <see cref="Show" />.</remarks>
public sealed partial class SettingsPath : UserControl
{
    private readonly LocalizationController _localization;
    private readonly ToolTip _tip = new();
    private readonly TextBlock _state = new() { FontSize = 13, MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _browse = new();
    private readonly Button _reset = new() { IsEnabled = false };

    /// <summary>Creates the controls.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationId">The stable automation identity of the setting.</param>
    /// <param name="name">Reads the setting's name for the buttons' accessible names.</param>
    public SettingsPath(LocalizationController localization, string automationId, Func<IStringCatalog, string> name)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        ArgumentNullException.ThrowIfNull(name);
        _localization = localization;
        _state.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        AutomationProperties.SetAutomationId(_state, automationId + ".State");
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        ToolTipService.SetToolTip(_state, _tip);
        Command(_browse, "Settings.Browse", "Settings.BrowseFor", automationId + ".Browse", name);
        Command(_reset, "Settings.Reset", "Settings.ResetName", automationId + ".Reset", name);
        _browse.Click += (_, _) => BrowseRequested?.Invoke(this, EventArgs.Empty);
        _reset.Click += (_, _) => ResetRequested?.Invoke(this, EventArgs.Empty);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _state, _browse, _reset } };
    }

    /// <summary>Raised when the user wants to choose a file or folder.</summary>
    public event EventHandler? BrowseRequested;

    /// <summary>Raised when the user wants the default back.</summary>
    public event EventHandler? ResetRequested;

    /// <summary>Shows what is set.</summary>
    /// <param name="state">Reads a short state such as "Automatic", or the chosen name.</param>
    /// <param name="isSet">Whether there is a choice to reset.</param>
    /// <param name="path">The whole path as hover text, or null.</param>
    public void Show(Func<IStringCatalog, string> state, bool isSet, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        _localization.Bind(_state, TextBlock.TextProperty, state);
        if (path is null)
        {
            _localization.Bind(_tip, ContentControl.ContentProperty, state);
        }
        else
        {
            _tip.Content = path;
        }
        _reset.IsEnabled = isSet;
    }

    private void Command(Button button, string key, string nameKey, string automationId, Func<IStringCatalog, string> name)
    {
        button.Width = SettingsView.CommandWidth;
        button.Height = WorkspaceMetrics.ControlHeight;
        AutomationProperties.SetAutomationId(button, automationId);
        _localization.BindShared(button, ContentControl.ContentProperty, key);
        _localization.Bind(button, AutomationProperties.NameProperty, catalog => SharedStrings
            .Create(catalog.Culture, _localization.Language.IsPseudoLocalized).Format(nameKey, name(catalog)));
    }
}
