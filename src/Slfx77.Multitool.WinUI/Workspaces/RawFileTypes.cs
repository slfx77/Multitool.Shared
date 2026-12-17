// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The list of file types that a <see cref="RawWorkspace" /> shows or hides, by family.</summary>
internal sealed class RawFileTypes
{
    private readonly LocalizationController _localization;
    private readonly List<CheckBox> _checks = [];
    private readonly StackPanel _list = new() { MinWidth = 220 };
    private bool _updating;

    internal RawFileTypes(LocalizationController localization, string automationPrefix)
    {
        _localization = localization;
        AutomationProperties.SetAutomationId(Button, automationPrefix + ".Types");
        Button.Flyout = new Flyout { Content = new ScrollViewer { Content = _list, MaxHeight = 380 } };
        Name();
    }

    /// <summary>The button that opens the list.</summary>
    internal DropDownButton Button { get; } = new();

    /// <summary>The types left out.</summary>
    internal HashSet<string> Hidden { get; } = [];

    /// <summary>Raised after a type was shown or hidden.</summary>
    internal event EventHandler? Changed;

    /// <summary>Lists the types of the files, all of them shown.</summary>
    internal void Show(IReadOnlyList<RawFile> files)
    {
        Hidden.Clear();
        _checks.Clear();
        _list.Children.Clear();
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
        commands.Children.Add(Command("Raw.SelectAll", true));
        commands.Children.Add(Command("Raw.SelectNone", false));
        _list.Children.Add(commands);
        foreach (var family in files.GroupBy(file => file.Family).OrderBy(group => group.Key, StringComparer.CurrentCulture))
        {
            _list.Children.Add(new TextBlock
            {
                Text = family.Key,
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                Margin = new Thickness(0, 12, 0, 2)
            });
            foreach (var type in family.GroupBy(file => file.Type).OrderBy(group => group.Key, StringComparer.CurrentCulture))
            {
                string name = type.Key;
                var check = PanelRow.Check($"{name} ({type.Count().ToString("N0", _localization.Language.Culture)})", isOn: true);
                check.Tag = name;
                check.Checked += (_, _) => Read();
                check.Unchecked += (_, _) => Read();
                _checks.Add(check);
                _list.Children.Add(check);
            }
        }
        Button.IsEnabled = _checks.Count > 0;
        Name();
    }

    private Button Command(string key, bool state)
    {
        var button = new Button();
        _localization.BindShared(button, ContentControl.ContentProperty, key);
        button.Click += (_, _) =>
        {
            _updating = true;
            foreach (var check in _checks)
            {
                check.IsChecked = state;
            }
            _updating = false;
            Read();
        };
        return button;
    }

    private void Read()
    {
        if (_updating)
        {
            return;
        }
        Hidden.Clear();
        foreach (var check in _checks)
        {
            if (check.IsChecked != true)
            {
                Hidden.Add((string)check.Tag);
            }
        }
        Name();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Name() => _localization.Bind(Button, ContentControl.ContentProperty,
        Hidden.Count == 0 ? _localization.Shared("Raw.Types") : _localization.SharedFormat("Raw.TypesHidden", Hidden.Count));
}
