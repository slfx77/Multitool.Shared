// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     WCAG 2.x contrast (ours, from the WCAG 2.2 definitions of relative luminance and contrast ratio): the
///     luminance of an sRGB color, the ratio of two colors, and the composite of a translucent color over an opaque
///     one, as XAML blends a brush over what lies under it.
/// </summary>
public static class WcagContrast
{
    /// <summary>The relative luminance of the color's red, green and blue (its alpha is not read).</summary>
    /// <param name="color">The color.</param>
    /// <returns>0 for black through 1 for white.</returns>
    public static double RelativeLuminance(ArgbColor color) =>
        (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    /// <summary>The contrast ratio of two opaque colors: (lighter + 0.05) / (darker + 0.05), 1 to 21.</summary>
    /// <param name="first">One color.</param>
    /// <param name="second">The other color; the order does not matter.</param>
    /// <returns>The ratio, never below 1.</returns>
    public static double Ratio(ArgbColor first, ArgbColor second)
    {
        var a = RelativeLuminance(first);
        var b = RelativeLuminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>
    ///     The opaque color a translucent <paramref name="top" /> gives over an opaque <paramref name="bottom" />: each
    ///     channel top x a + bottom x (1 - a), a = alpha / 255, rounded half to even.
    /// </summary>
    /// <param name="top">The color drawn over.</param>
    /// <param name="bottom">The opaque color under it.</param>
    /// <returns>The opaque composite.</returns>
    /// <exception cref="ArgumentException">The bottom color is not opaque.</exception>
    public static ArgbColor Over(ArgbColor top, ArgbColor bottom)
    {
        if (!bottom.IsOpaque)
        {
            throw new ArgumentException($"The color under {top} must be opaque: {bottom}.", nameof(bottom));
        }

        var alpha = top.A / 255.0;
        return new ArgbColor(0xFF, Blend(top.R, bottom.R, alpha), Blend(top.G, bottom.G, alpha),
            Blend(top.B, bottom.B, alpha));
    }

    /// <summary>The color with its alpha scaled by a brush's Opacity (alpha x opacity, rounded half to even).</summary>
    /// <param name="color">The brush color.</param>
    /// <param name="opacity">The brush's Opacity, from 0 to 1.</param>
    /// <returns>The color with the scaled alpha.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The opacity is below 0 or above 1.</exception>
    public static ArgbColor WithOpacity(ArgbColor color, double opacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(opacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(opacity, 1.0);
        return color with { A = (byte)Math.Round(color.A * opacity, MidpointRounding.ToEven) };
    }

    /// <summary>Parses a XAML hex color: #AARRGGBB or #RRGGBB (opaque). Throws on anything else.</summary>
    /// <param name="text">The XAML text.</param>
    /// <returns>The color.</returns>
    /// <exception cref="FormatException">The text is not one of the two hex forms.</exception>
    public static ArgbColor ParseXamlColor(string text)
    {
        return TryParseXamlColor(text, out var color)
            ? color
            : throw new FormatException($"Not a XAML hex color (#AARRGGBB or #RRGGBB): '{text}'.");
    }

    /// <summary>Parses a XAML hex color: #AARRGGBB or #RRGGBB (opaque); false for a named color or else.</summary>
    /// <param name="text">The XAML text, or null.</param>
    /// <param name="color">The color when parsed; the default value otherwise.</param>
    /// <returns>Whether the text is one of the two hex forms.</returns>
    public static bool TryParseXamlColor(string? text, out ArgbColor color)
    {
        color = default;
        var digits = text?.Trim();
        if (digits is null || !digits.StartsWith('#'))
        {
            return false;
        }

        digits = digits[1..];
        if (digits.Length == 6)
        {
            digits = "FF" + digits;
        }

        if (digits.Length != 8 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture,
                out var value))
        {
            return false;
        }

        color = ArgbColor.FromArgb(value);
        return true;
    }

    /// <summary>One sRGB channel as linear light.</summary>
    /// <param name="channel">The channel value.</param>
    /// <returns>0 through 1.</returns>
    private static double Linear(byte channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    /// <summary>One channel of a translucent color over an opaque one.</summary>
    /// <param name="top">The channel drawn over.</param>
    /// <param name="bottom">The channel under it.</param>
    /// <param name="alpha">The top color's alpha, 0 to 1.</param>
    /// <returns>The blended channel, rounded half to even.</returns>
    private static byte Blend(byte top, byte bottom, double alpha) =>
        (byte)Math.Round((top * alpha) + (bottom * (1 - alpha)), MidpointRounding.ToEven);
}
