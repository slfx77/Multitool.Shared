// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Records;

/// <summary>Reads the platform's text colors for the theme an element is actually shown in.</summary>
/// <remarks>
///     A resource read from the application in code follows the application's theme, which differs from an
///     element's own theme when a window overrides it. This reads the element's theme dictionary instead, and falls
///     back to the platform's documented light and dark values, so a color is always returned.
/// </remarks>
internal static class RecordThemeColors
{
    private const string PrimaryBrushKey = "TextFillColorPrimaryBrush";
    private const string SecondaryBrushKey = "TextFillColorSecondaryBrush";

    /// <summary>Reads the primary text color, the base of the row and heading bands.</summary>
    /// <param name="element">The element whose actual theme decides the color.</param>
    /// <returns>The theme's primary text color.</returns>
    internal static Color Primary(FrameworkElement element) => Resolve(element, PrimaryBrushKey,
        Color.FromArgb(0xE4, 0x00, 0x00, 0x00), Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));

    /// <summary>Reads the secondary text color, used for names, glyphs, counts and captions.</summary>
    /// <param name="element">The element whose actual theme decides the color.</param>
    /// <returns>The theme's secondary text color.</returns>
    internal static Color Secondary(FrameworkElement element) => Resolve(element, SecondaryBrushKey,
        Color.FromArgb(0x9E, 0x00, 0x00, 0x00), Color.FromArgb(0xC5, 0xFF, 0xFF, 0xFF));

    /// <summary>Resolves one solid theme brush for the element's theme without ever failing.</summary>
    /// <param name="element">The element whose actual theme decides the color.</param>
    /// <param name="key">The platform brush's resource key.</param>
    /// <param name="light">The platform's value in the light theme, used when no dictionary answers.</param>
    /// <param name="dark">The platform's value in the dark theme, used when no dictionary answers.</param>
    /// <returns>The brush's color in the element's theme, or the matching fallback.</returns>
    private static Color Resolve(FrameworkElement element, string key, Color light, Color dark)
    {
        var fallback = element.ActualTheme == ElementTheme.Dark ? dark : light;
        try
        {
            return ThemeBrush.Find(element, key) ?? fallback;
        }
        catch (Exception)
        {
            // A color lookup must never take the record down: the platform's documented values.
            return fallback;
        }
    }
}
