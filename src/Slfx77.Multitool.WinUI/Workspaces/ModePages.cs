// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One data tab with several ways to work on it, such as Play, Flow and Lines: their tabs on a bar of their own, and the open one's page.</summary>
/// <remarks>A page is created when its tab first opens, and keeps its state afterwards.</remarks>
public sealed partial class ModePages : UserControl
{
    private readonly LocalizationController _localization;
    private readonly string _automationPrefix;
    private readonly SelectorBar _strip = new() { Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Stretch };
    private readonly Grid _pages = new();
    private readonly Grid _commands = new() { Margin = new Thickness(0, 5, WorkspaceMetrics.Inset, 6), VerticalAlignment = VerticalAlignment.Center };
    private readonly List<Mode> _modes = [];

    /// <summary>Creates an empty bar; <see cref="Add" /> appends modes in display order.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public ModePages(LocalizationController localization, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _automationPrefix = automationPrefix;
        AutomationProperties.SetAutomationId(_strip, automationPrefix + ".Modes");
        _strip.SelectionChanged += (_, _) => Show();
        var bar = new ContentPresenter
        {
            Content = new CommandEnds { Gap = 0, Children = { _strip, _commands } },
            Style = (Style)Application.Current.Resources["WorkspaceModeBarStyle"],
            Padding = new Thickness(0),
            MinHeight = 0,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        Grid.SetRow(_pages, 1);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() }, Children = { bar, _pages } };
    }

    /// <summary>The open mode's identity, or null without modes.</summary>
    public string? SelectedId => (_strip.SelectedItem?.Tag as Mode)?.Id;

    /// <summary>Raised after another mode opened.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Appends a mode.</summary>
    /// <param name="id">The mode's stable identity, also used for automation.</param>
    /// <param name="nameKey">The string-catalog key of its tab.</param>
    /// <param name="create">Creates the page when the tab first opens.</param>
    /// <param name="commands">The mode's commands, at the right end of the bar while it is open.</param>
    public void Add(string id, string nameKey, Func<UIElement> create, params UIElement[] commands)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(nameKey);
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(commands);
        var mode = new Mode(id, create);
        _modes.Add(mode);
        if (commands.Length > 0)
        {
            mode.Commands = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap, Visibility = Visibility.Collapsed };
            foreach (var command in commands)
            {
                // A check box has no edge of its own, so what follows its label stands a little further off.
                if (command is CheckBox check)
                {
                    check.Margin = new Thickness(0, 0, WorkspaceMetrics.Gap, 0);
                }
                mode.Commands.Children.Add(command);
            }
            _commands.Children.Add(mode.Commands);
        }
        var tab = new SelectorBarItem { Style = (Style)Application.Current.Resources["WorkspaceModeTabStyle"], Tag = mode };
        _localization.Bind(tab, SelectorBarItem.TextProperty, nameKey);
        AutomationProperties.SetAutomationId(tab, _automationPrefix + ".Mode." + id);
        _strip.Items.Add(tab);
        // A bar with commands is as high as every other command bar, in all of its modes.
        if (_commands.Children.Count > 0)
        {
            foreach (var item in _strip.Items)
            {
                item.MinHeight = WorkspaceMetrics.BarHeight - 1;
            }
        }
        _commands.Visibility = _commands.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _strip.SelectedItem ??= tab;
    }

    /// <summary>Opens a mode.</summary>
    /// <returns>False when the application left that mode out.</returns>
    public bool Select(string id)
    {
        if (_strip.Items.FirstOrDefault(tab => tab.Tag is Mode mode && mode.Id == id) is not { } tab)
        {
            return false;
        }
        _strip.SelectedItem = tab;
        return true;
    }

    private void Show()
    {
        if (_strip.SelectedItem?.Tag is not Mode open)
        {
            return;
        }
        if (open.Page is null)
        {
            _pages.Children.Add(open.Page = open.Create());
        }
        foreach (var mode in _modes)
        {
            var shown = mode == open ? Visibility.Visible : Visibility.Collapsed;
            if (mode.Page is { } page)
            {
                page.Visibility = shown;
            }
            if (mode.Commands is { } commands)
            {
                commands.Visibility = shown;
            }
        }
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Mode(string id, Func<UIElement> create)
    {
        internal string Id { get; } = id;
        internal Func<UIElement> Create { get; } = create;
        internal UIElement? Page { get; set; }
        internal ResponsiveCommandPanel? Commands { get; set; }
    }
}
