using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Mirrors nullable display state without binding the native property changed by a toggle.</summary>
/// <remarks>
///     Bind Value one way and route Click to the application selection command. Initialize IsChecked
///     when the checkbox loads because an initially null value equals this property's default and
///     does not invoke its change callback. This bridge owns no selection state or event subscriptions.
/// </remarks>
public static class CheckBoxState
{
    /// <summary>Identifies the one-way display state; an object default preserves a null mixed value.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
        "Value", typeof(object), typeof(CheckBoxState), new PropertyMetadata(null, OnValueChanged));

    /// <summary>Reads the bound nullable display state.</summary>
    /// <param name="target">The checkbox carrying the binding.</param>
    /// <returns>A boxed Boolean, or null for mixed state.</returns>
    public static object? GetValue(DependencyObject target)
    {
        return target.GetValue(ValueProperty);
    }

    /// <summary>Accepts a display-state update from the binding.</summary>
    /// <param name="target">The checkbox carrying the binding.</param>
    /// <param name="value">A boxed Boolean, or null for mixed state.</param>
    public static void SetValue(DependencyObject target, object? value)
    {
        target.SetValue(ValueProperty, value);
    }

    /// <summary>Applies the bound state directly to the native three-state checkbox.</summary>
    /// <param name="target">The checkbox whose bound display state changed.</param>
    /// <param name="args">The nullable state published by the application's selection owner.</param>
    private static void OnValueChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is CheckBox checkBox)
        {
            checkBox.IsChecked = (bool?)args.NewValue;
        }
    }
}
