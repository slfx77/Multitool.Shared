// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One check box of a <see cref="CheckMenu" />.</summary>
/// <param name="Id">Its stable identity.</param>
/// <param name="Name">Reads its localized name, for example "Level scripts (35)".</param>
/// <param name="IsOn">Whether it starts checked.</param>
/// <param name="IsEnabled">Whether the person can change it.</param>
public sealed record CheckMenuItem(string Id, Func<IStringCatalog, string> Name, bool IsOn = true, bool IsEnabled = true);

/// <summary>A button that opens a column of check boxes, such as the kinds a list shows.</summary>
public sealed partial class CheckMenu : UserControl
{
    private readonly Dictionary<string, CheckBox> _checks = [];

    /// <summary>Creates the button, named Filters unless the application names it.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="items">The check boxes in order.</param>
    /// <param name="automationId">The button's stable automation identity.</param>
    /// <param name="name">Reads the button's localized name, or null for Filters.</param>
    public CheckMenu(LocalizationController localization, IReadOnlyList<CheckMenuItem> items, string automationId, Func<IStringCatalog, string>? name = null)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        var page = new StackPanel();
        foreach (var item in items)
        {
            var check = new CheckBox { IsChecked = item.IsOn, IsEnabled = item.IsEnabled, MinWidth = 0 };
            localization.Bind(check, ContentControl.ContentProperty, item.Name);
            AutomationProperties.SetAutomationId(check, $"{automationId}.{item.Id}");
            check.Click += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            _checks.Add(item.Id, check);
            page.Children.Add(check);
        }
        var button = new Button { Height = WorkspaceMetrics.ControlHeight, Flyout = new Flyout { Content = page } };
        localization.Bind(button, ContentControl.ContentProperty, name ?? localization.Shared("Browser.Filters"));
        AutomationProperties.SetAutomationId(button, automationId);
        Content = button;
    }

    /// <summary>Raised when the person checks or clears a box.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether a box is checked.</summary>
    /// <param name="id">The box's identity.</param>
    public bool IsOn(string id) => _checks[id].IsChecked == true;

    /// <summary>Checks or clears a box without raising <see cref="Changed" />.</summary>
    /// <param name="id">The box's identity.</param>
    /// <param name="on">Whether it is checked.</param>
    public void Set(string id, bool on) => _checks[id].IsChecked = on;
}
