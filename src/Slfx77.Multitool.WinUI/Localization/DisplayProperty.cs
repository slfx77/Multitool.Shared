using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Resolves an explicit vocabulary of display properties without reflecting over arbitrary controls.</summary>
internal static class DisplayProperty
{
    /// <summary>Maps authored property declarations to their typed WinUI dependency property.</summary>
    /// <param name="target">The existing resource target.</param>
    /// <param name="name">The display property or supported attached-property spelling.</param>
    /// <returns>The exact property to update.</returns>
    /// <exception cref="ArgumentException">The target/property pair is outside the supported display vocabulary.</exception>
    internal static DependencyProperty Resolve(DependencyObject target, string name)
    {
        return (name, target) switch
        {
            ("Text", TextBlock) => TextBlock.TextProperty,
            ("Text", MenuFlyoutItem) => MenuFlyoutItem.TextProperty,
            ("Text", MenuFlyoutSubItem) => MenuFlyoutSubItem.TextProperty,
            ("Text", SelectorBarItem) => SelectorBarItem.TextProperty,
            ("Content", ContentControl) => ContentControl.ContentProperty,
            ("Header", ComboBox) => ComboBox.HeaderProperty,
            ("Header", TextBox) => TextBox.HeaderProperty,
            ("Header", ToggleSwitch) => ToggleSwitch.HeaderProperty,
            ("OnContent", ToggleSwitch) => ToggleSwitch.OnContentProperty,
            ("OffContent", ToggleSwitch) => ToggleSwitch.OffContentProperty,
            ("Header", NumberBox) => NumberBox.HeaderProperty,
            ("Header", Expander) => Expander.HeaderProperty,
            ("Header", TabViewItem) => TabViewItem.HeaderProperty,
            ("PlaceholderText", TextBox) => TextBox.PlaceholderTextProperty,
            ("PlaceholderText", ComboBox) => ComboBox.PlaceholderTextProperty,
            ("PlaceholderText", AutoSuggestBox) => AutoSuggestBox.PlaceholderTextProperty,
            ("ToolTip" or "ToolTipService.ToolTip" or "[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip", _) =>
                ToolTipService.ToolTipProperty,
            ("AutomationName" or "AutomationProperties.Name"
                or "[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name", _) => AutomationProperties
                    .NameProperty,
            ("AutomationProperties.HelpText", _) => AutomationProperties.HelpTextProperty,
            _ => throw new ArgumentException($"Unsupported display property {target.GetType().Name}.{name}.",
                nameof(name))
        };
    }
}
