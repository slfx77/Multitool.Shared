// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A few choices side by side in equal widths, one of them always chosen, such as Orbit, Fly and Walk.</summary>
public sealed partial class ChoiceButtons : UserControl
{
    private readonly List<ToggleButton> _buttons = [];

    /// <summary>Creates the buttons and chooses the first.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="nameKey">The string-catalog key of what is chosen, such as "Navigation", for screen readers.</param>
    /// <param name="choices">The choices from left to right.</param>
    /// <param name="automationPrefix">The start of the buttons' automation identities.</param>
    public ChoiceButtons(LocalizationController localization, string nameKey, IReadOnlyList<WorkspaceChoice> choices, string automationPrefix)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentOutOfRangeException.ThrowIfZero(choices.Count);
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/ExploreChoiceResources.xaml") });
        foreach (var choice in choices)
        {
            var button = new ToggleButton { Tag = choice.Id, Height = WorkspaceMetrics.ControlHeight };
            localization.Bind(button, ContentControl.ContentProperty, choice.NameKey);
            AutomationProperties.SetAutomationId(button, automationPrefix + "." + choice.Id);
            button.Click += OnClick;
            _buttons.Add(button);
        }
        localization.Bind(this, AutomationProperties.NameProperty, nameKey);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = ModelPreview.Equal([.. _buttons]);
        Selected = choices[0].Id;
    }

    /// <summary>Raised when the person chooses another button.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>The chosen button's identity. Setting it raises nothing.</summary>
    public string Selected
    {
        get => (string)_buttons.First(static button => button.IsChecked == true).Tag;
        set
        {
            if (!_buttons.Exists(button => (string)button.Tag == value))
            {
                throw new ArgumentException("Unknown choice.", nameof(value));
            }
            foreach (var button in _buttons)
            {
                button.IsChecked = (string)button.Tag == value;
                button.BorderThickness = new Thickness(1, 1, 1, button.IsChecked == true ? 2 : 1);
            }
        }
    }

    private void OnClick(object sender, RoutedEventArgs args)
    {
        // The click has already switched the button, so the one chosen before is another checked one.
        bool changed = _buttons.Exists(button => !ReferenceEquals(button, sender) && button.IsChecked == true);
        Selected = (string)((ToggleButton)sender).Tag;
        if (changed)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
