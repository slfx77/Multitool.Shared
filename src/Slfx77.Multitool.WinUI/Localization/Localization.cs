using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Associates a window-owned display controller with a retained visual subtree.</summary>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class Localization : DependencyObject
{
    /// <summary>The explicit owner inherited by lookup through visual ancestors.</summary>
    public static readonly DependencyProperty ContextProperty = DependencyProperty.RegisterAttached(
        "Context", typeof(object), typeof(Localization), new PropertyMetadata(null));

    /// <summary>Assigns the owner without rebuilding or traversing the subtree.</summary>
    /// <param name="target">The root or detached control that belongs to this window.</param>
    /// <param name="value">The window-owned controller, or null to clear the explicit association.</param>
    public static void SetContext(DependencyObject target, LocalizationController? value)
        => target.SetValue(ContextProperty, value);

    /// <summary>Finds an explicit owner on this object or its nearest visual ancestor.</summary>
    /// <param name="target">An existing visual; detached flyouts require an explicit owner.</param>
    /// <returns>The associated controller, or null before the visual is mounted.</returns>
    public static LocalizationController? GetContext(DependencyObject target)
    {
        for (DependencyObject? current = target; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current.GetValue(ContextProperty) is LocalizationController context) return context;
        return null;
    }
}
