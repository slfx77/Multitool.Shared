using System.Globalization;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Localization;
using WinRT;
using DisplayLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Supplies shared splitter styles with localized, independently overridable default names.</summary>
/// <remarks>
///     A target-local binding connects the actual splitter's automation name to LocalizedName only
///     while no application value, binding or meaningful derived-style name overrides it. Removing
///     NameKey retires its observers and only its own binding. No window or localization owner is created.
///     The partial declaration supports C#/WinRT generated exposure for attached XAML properties.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed class SplitterPresentation : DependencyObject
{
    private static readonly DependencyProperty NameBindingProperty = DependencyProperty.RegisterAttached(
        "NameBinding", typeof(object), typeof(SplitterPresentation), new PropertyMetadata(null));

    /// <summary>The shared catalog key supplying the style's default accessible name.</summary>
    public static readonly DependencyProperty NameKeyProperty = DependencyProperty.RegisterAttached(
        "NameKey", typeof(string), typeof(SplitterPresentation), new PropertyMetadata(null, OnNameKeyChanged));

    /// <summary>The localized style value; native AutomationProperties.Name remains independently overridable.</summary>
    public static readonly DependencyProperty LocalizedNameProperty = DependencyProperty.RegisterAttached(
        "LocalizedName", typeof(string), typeof(SplitterPresentation), new PropertyMetadata(string.Empty));

    /// <summary>Gets the target's current shared default-name resource key.</summary>
    /// <param name="target">The existing styled splitter.</param>
    /// <returns>The key, or null when the style supplies none.</returns>
    public static string? GetNameKey(DependencyObject target)
    {
        return (string?)target.GetValue(NameKeyProperty);
    }

    /// <summary>Changes the style's shared default-name key without taking ownership of the actual accessible name.</summary>
    /// <param name="target">The retained styled splitter.</param>
    /// <param name="value">A shared key, or null to remove this default.</param>
    public static void SetNameKey(DependencyObject target, string? value)
    {
        target.SetValue(NameKeyProperty, value);
    }

    /// <summary>Gets the current readable default consumed by the actual splitter's native binding.</summary>
    /// <param name="target">The retained styled splitter.</param>
    /// <returns>The localized default, initially en-US when unowned.</returns>
    public static string GetLocalizedName(DependencyObject target)
    {
        return (string)target.GetValue(LocalizedNameProperty);
    }

    /// <summary>Publishes an explicit default value while retiring its former shared localization binding.</summary>
    /// <param name="target">The retained styled splitter.</param>
    /// <param name="value">The untranslated default value.</param>
    public static void SetLocalizedName(DependencyObject target, string value)
    {
        DisplayLocalization.SetRaw(target, LocalizedNameProperty, value);
    }

    /// <summary>Provides an unowned en-US fallback, then delegates live ownership to existing deferred localization.</summary>
    /// <param name="target">The existing styled splitter; no native control is replaced.</param>
    /// <param name="args">The style or application's new resource-key value.</param>
    private static void OnNameKeyChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var key = args.NewValue as string;
        if (string.IsNullOrWhiteSpace(key))
        {
            (target.GetValue(NameBindingProperty) as SplitterNameBinding)?.Dispose();
            target.ClearValue(NameBindingProperty);
            DisplayLocalization.SetRaw(target, LocalizedNameProperty, string.Empty);
            return;
        }

        if (target is not FrameworkElement element)
        {
            throw new ArgumentException("A shared splitter name requires a FrameworkElement target.", nameof(target));
        }

        var fallback = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US")).GetString(key);
        DisplayLocalization.SetRaw(target, LocalizedNameProperty, fallback);
        DisplayLocalization.BindShared(target, LocalizedNameProperty, key);
        if (target.GetValue(NameBindingProperty) is not SplitterNameBinding)
        {
            target.SetValue(NameBindingProperty, new SplitterNameBinding(element));
        }
    }
}
