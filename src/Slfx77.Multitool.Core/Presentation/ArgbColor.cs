// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An sRGB color with its alpha, as XAML states one (#AARRGGBB, or #RRGGBB for an opaque color).</summary>
/// <param name="A">The alpha, from 0 (transparent) to 255 (opaque).</param>
/// <param name="R">The red channel.</param>
/// <param name="G">The green channel.</param>
/// <param name="B">The blue channel.</param>
public readonly record struct ArgbColor(byte A, byte R, byte G, byte B)
{
    /// <summary>Whether the color covers what lies under it.</summary>
    public bool IsOpaque => A == 0xFF;

    /// <summary>The color of a packed 0xAARRGGBB value.</summary>
    /// <param name="argb">Alpha in the top byte, then red, green and blue.</param>
    /// <returns>The unpacked color.</returns>
    public static ArgbColor FromArgb(uint argb) =>
        new((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    /// <summary>#RRGGBB for an opaque color, #AARRGGBB otherwise.</summary>
    /// <returns>The XAML hex form, in upper case.</returns>
    public override string ToString() => IsOpaque
        ? string.Create(CultureInfo.InvariantCulture, $"#{R:X2}{G:X2}{B:X2}")
        : string.Create(CultureInfo.InvariantCulture, $"#{A:X2}{R:X2}{G:X2}{B:X2}");
}
