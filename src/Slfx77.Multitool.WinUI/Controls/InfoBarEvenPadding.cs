// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Centres a message-only <see cref="InfoBar" />'s text between equal space above and below.</summary>
/// <remarks>
///     With a message and no title the bar's inner panel lays its one child out vertically and pads it 14 above and 18
///     below (WinUI's InfoBarPanelVerticalOrientationPadding), so the text, the icon and the close button all sit high
///     and the bar grows past its 48-pixel minimum. The template reads that value as a static resource, so a resource
///     override on the bar does not reach it; the panel's own property is set instead. The owner noted the uneven
///     spacing on the Explore status bar on December 7, 2026.
/// </remarks>
public static class InfoBarEvenPadding
{
    /// <summary>The padding the panel gets: 14 above and below, the space WinUI already gives above.</summary>
    public static readonly Thickness VerticalPadding = new(0, 14, 0, 14);

    /// <summary>Applies the even padding now and each time the bar is loaded into a window again.</summary>
    /// <param name="bar">The status bar.</param>
    /// <exception cref="ArgumentNullException">The bar is null.</exception>
    public static void Attach(InfoBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        bar.Loaded += static (sender, _) =>
        {
            if (sender is InfoBar loaded)
            {
                Apply(loaded);
            }
        };
        Apply(bar);
    }

    /// <summary>Sets the even padding on the bar's inner panel when its template is present.</summary>
    /// <param name="bar">The status bar.</param>
    /// <returns>Whether the panel was found.</returns>
    /// <exception cref="ArgumentNullException">The bar is null.</exception>
    public static bool Apply(InfoBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        bar.ApplyTemplate();
        if (FindPanel(bar) is not { } panel)
        {
            return false;
        }

        panel.VerticalOrientationPadding = VerticalPadding;
        return true;
    }

    private static InfoBarPanel? FindPanel(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is InfoBarPanel panel)
            {
                return panel;
            }

            if (FindPanel(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
