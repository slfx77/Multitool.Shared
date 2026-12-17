// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     The CPU twin of the PS1 GPU display program (ScenePs1GpuDisplay.hlsl), line for line from NeversoftMultitool's
///     PsxV6StaticShader in single precision, with the interpolation between corners and the sRGB target's encode of the
///     pixel stage's output.
/// </summary>
/// <remarks>
///     The twin states the arithmetic, not the GPU's last bits: the GPU's pow, its interpolators (corners snapped to the
///     rasterizer's sub-pixel grid) and the target's conversion differ from it in the final bits. A test compares a
///     pixel exactly only where the designed value lies half a byte away from any rounding boundary, such as a product
///     that is a whole byte; elsewhere it compares within one.
/// </remarks>
internal static class ScenePs1GpuDisplayReference
{
    /// <summary>NeversoftMultitool's ToDisplay, with the program's hold of the pow base at zero.</summary>
    /// <param name="value">A linear channel.</param>
    /// <returns>The display value.</returns>
    internal static float ToDisplay(float value)
    {
        return value <= 0.0031308f ? 12.92f * value : 1.055f * MathF.Pow(MathF.Max(value, 0f), 1f / 2.4f) - 0.055f;
    }

    /// <summary>NeversoftMultitool's ToLinear.</summary>
    /// <param name="value">A display value in [0, 1].</param>
    /// <returns>The linear channel.</returns>
    internal static float ToLinear(float value)
    {
        return value <= 0.04045f ? value / 12.92f : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
    }

    /// <summary>The colour pixel stage for one channel: the texel times the interpolated display value, linearized.</summary>
    /// <param name="texel">The texel channel (1 when untextured).</param>
    /// <param name="display">The interpolated display value.</param>
    /// <returns>The linear output the target receives.</returns>
    internal static float Pixel(float texel, float display)
    {
        return ToLinear(Saturate(texel * Saturate(display)));
    }

    /// <summary>The byte the sRGB target stores for a linear output: the exact sRGB encode, then UNORM rounding.</summary>
    /// <param name="linear">The pixel stage's output channel.</param>
    /// <returns>The stored byte.</returns>
    internal static byte Encode(float linear)
    {
        double value = Saturate(linear);
        var display = value <= 0.0031308 ? 12.92 * value : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055;
        return ScenePs1GpuReference.Unorm(display);
    }

    /// <summary>The stored byte of one channel: the pixel stage, then the target.</summary>
    /// <param name="texel">The texel channel (1 when untextured).</param>
    /// <param name="display">The interpolated display value.</param>
    /// <returns>The stored byte.</returns>
    internal static byte Stored(float texel, float display)
    {
        return Encode(Pixel(texel, display));
    }

    /// <summary>Interpolates three corners' values at a point from its screen-space barycentric weights.</summary>
    /// <param name="weights">The point's screen-space weights of the three corners, summing to one.</param>
    /// <param name="w">The corners' clip w.</param>
    /// <param name="values">The corners' values.</param>
    /// <param name="perspective">
    ///     Whether to interpolate perspective-correct, as the program's attributes do, or affinely in screen space.
    /// </param>
    /// <returns>The interpolated value.</returns>
    internal static double Interpolate(ReadOnlySpan<double> weights, ReadOnlySpan<float> w, ReadOnlySpan<float> values,
        bool perspective)
    {
        double sum = 0;
        double divisor = 0;
        for (var corner = 0; corner < 3; corner++)
        {
            var scale = perspective ? weights[corner] / w[corner] : weights[corner];
            sum += scale * values[corner];
            divisor += scale;
        }

        return sum / divisor;
    }

    /// <summary>HLSL's saturate.</summary>
    private static float Saturate(float value)
    {
        return Math.Clamp(value, 0f, 1f);
    }
}
