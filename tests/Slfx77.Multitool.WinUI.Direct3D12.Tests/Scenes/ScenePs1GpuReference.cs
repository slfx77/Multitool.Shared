// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     The CPU reference of the PS1 GPU program's arithmetic, written from NeversoftMultitool's PsxV3StaticShader
///     formulas: the 4x4 dither matrix, 5-bit texels modulated by the packet colour over 16, 5-bit quantizing, and the
///     four blend equations on display values.
/// </summary>
internal static class ScenePs1GpuReference
{
    private static readonly int[] DitherMatrix = [-4, 0, -3, 1, 2, -2, 3, -1, -3, 1, -4, 0, 3, -1, 2, -2];

    /// <summary>The dither value of a pixel.</summary>
    internal static int Dither(int x, int y)
    {
        return DitherMatrix[(y & 3) * 4 + (x & 3)];
    }

    /// <summary>One channel's 5-bit result.</summary>
    /// <param name="textured">Whether the corner is textured.</param>
    /// <param name="gouraud">Whether the corner is Gouraud.</param>
    /// <param name="dither">Whether the draw mode dithers.</param>
    /// <param name="texel">The texel byte.</param>
    /// <param name="packet">The packet colour byte.</param>
    /// <param name="x">The pixel column.</param>
    /// <param name="y">The pixel row.</param>
    /// <returns>0 to 31.</returns>
    internal static int Channel(bool textured, bool gouraud, bool dither, byte texel, byte packet, int x, int y)
    {
        var offset = dither && (textured || gouraud) ? Dither(x, y) : 0;
        var display8 = textured ? (int)Math.Floor(texel / 255.0 * 31.0 + 0.5) * packet / 16 : packet;
        return Math.Clamp((int)Math.Floor((display8 + offset) / 8.0), 0, 31);
    }

    /// <summary>The UNORM byte of a value.</summary>
    internal static byte Unorm(double value)
    {
        return (byte)Math.Round(Math.Clamp(value, 0, 1) * 255.0, MidpointRounding.ToEven);
    }

    /// <summary>The stored byte of a 5-bit result.</summary>
    internal static byte Byte5(int value)
    {
        return Unorm(value / 31.0);
    }

    /// <summary>The stored byte of a front 5-bit result blended over a back byte by a rate.</summary>
    /// <param name="rate">0 average, 1 add, 2 subtract, 3 add a quarter.</param>
    /// <param name="front">The front's 5-bit value.</param>
    /// <param name="back">The back byte.</param>
    internal static byte Blend(int rate, int front, byte back)
    {
        var f = front / 31.0;
        var b = back / 255.0;
        return Unorm(rate switch
        {
            0 => f * 0.5 + b * 0.5,
            1 => b + f,
            2 => b - f,
            _ => b + f * 0.25
        });
    }
}
