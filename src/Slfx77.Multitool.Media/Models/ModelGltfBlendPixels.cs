// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares bounded opaque sRGB PNGs for explicitly selected source-blend equations.</summary>
/// <remarks>
///     Input RGB is sRGB and alpha is a linear fraction. The source remains borrowed and unchanged.
///     Nonlinear operations do not commute with filtering; material admission must classify that separately.
///     Quantization evidence covers stored texels using the same float32 transfer as shared vertex-color preparation.
/// </remarks>
internal static class ModelGltfBlendPixels
{
    /// <summary>Transforms independent stored pixels, measures their linear error and encodes a separately owned PNG.</summary>
    /// <param name="source">Stable top-left RGBA8 pixels; their owner remains responsible for their lifetime.</param>
    /// <param name="recipe">The explicitly admitted per-texel equation.</param>
    /// <param name="alphaFactor">A finite [0,1] multiplier used only by OneMinusAlpha; ignored by the other recipes.</param>
    /// <param name="maximumWorkingBytes">The inclusive conservative source, conversion and encoding budget.</param>
    /// <param name="cancellationToken">Cancels before allocation, at each row and each 1,024 pixels, and during encoding.</param>
    /// <returns>A complete owned PNG and measured stored-texel quantization error; no partial result is returned.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The recipe, inverse-alpha factor or budget is invalid.</exception>
    /// <exception cref="InvalidDataException">Preparation exceeds the admitted memory or encoded-output budget.</exception>
    /// <exception cref="NotSupportedException">The output cannot fit one managed pixel or PNG array.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested before completion.</exception>
    internal static ModelGltfBlendPixelResult Apply(DecodedImage source, ModelGltfBlendPixelRecipe recipe,
        float alphaFactor = 1, long maximumWorkingBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(recipe))
        {
            throw new ArgumentOutOfRangeException(nameof(recipe));
        }

        if (recipe == ModelGltfBlendPixelRecipe.OneMinusAlpha &&
            (!float.IsFinite(alphaFactor) || alphaFactor is < 0 or > 1))
        {
            throw new ArgumentOutOfRangeException(nameof(alphaFactor));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        var required = RequiredWorkingBytes(source.Width, source.Height);
        if (required > maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "Blend pixel preparation exceeds its working-byte budget before allocation.");
        }

        var output = new byte[source.Pixels.Length];
        var input = source.Pixels.Span;
        var stride = checked(source.Width * 4);
        var maximumError = 0d;
        for (var y = 0; y < source.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = y * stride;
            for (var x = 0; x < source.Width; x++)
            {
                if ((x & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var offset = row + x * 4;
                var alpha = input[offset + 3] / 255d;
                for (var channel = 0; channel < 3; channel++)
                {
                    var linear = ModelGltfVertexColors.ToLinear(input[offset + channel] / 255f);
                    var target = recipe switch
                    {
                        ModelGltfBlendPixelRecipe.SourceColorSquared => (double)linear * linear,
                        ModelGltfBlendPixelRecipe.SourceColorTimesAlpha => linear * alpha,
                        _ => 1 - alpha * alphaFactor
                    };
                    var encoded = Encode(target);
                    output[offset + channel] = encoded;
                    var restored = ModelGltfVertexColors.ToLinear(encoded / 255f);
                    maximumError = Math.Max(maximumError, Math.Abs(restored - target));
                }

                output[offset + 3] = 255;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var png = PngExporter.Encode(new DecodedImage(source.Width, source.Height, output), cancellationToken);
        if (png.LongLength > MaximumPngBytes(source.Width, source.Height))
        {
            throw new InvalidDataException("The derived blend PNG exceeds its admitted encoded-output bound.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfBlendPixelResult(png, maximumError, required);
    }

    /// <summary>Calculates conservative simultaneous retention for pixels, encoder buffers and complete PNG output.</summary>
    /// <param name="width">The positive output width.</param>
    /// <param name="height">The positive output height.</param>
    /// <returns>The inclusive byte admission, including the borrowed RGBA source.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="NotSupportedException">One managed output array cannot represent these dimensions.</exception>
    /// <remarks>The coefficients match shared image preparation and reserve encoder overhead; they do not measure process RSS.</remarks>
    internal static long RequiredWorkingBytes(int width, int height)
    {
        var png = MaximumPngBytes(width, height);
        return checked(8L * width * height * 4 + 6 * png + 8L * 1024 * 1024);
    }

    /// <summary>Bounds RGBA scanline compression and container overhead before any output allocation.</summary>
    /// <param name="width">The positive output width.</param>
    /// <param name="height">The positive output height.</param>
    /// <returns>The conservative PNG byte ceiling used by shared image preparation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="NotSupportedException">The pixel or encoded output exceeds one managed array.</exception>
    private static long MaximumPngBytes(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixels = (long)width * height;
        if (pixels > Array.MaxLength / 4)
        {
            throw new NotSupportedException("Blend pixels exceed the managed RGBA array domain.");
        }

        var rgba = pixels * 4;
        var png = checked(rgba + height + rgba / 128 + 1024 * 1024);
        if (png > Array.MaxLength)
        {
            throw new NotSupportedException("The blend PNG bound exceeds the managed encoded array domain.");
        }

        return png;
    }

    /// <summary>
    ///     Encodes admitted linear color with the shared image pipeline's standard sRGB transfer and half-up byte
    ///     rounding.
    /// </summary>
    /// <param name="linear">A finite unit-range linear component.</param>
    /// <returns>The nearest sRGB byte, clamped only for floating-point boundary error.</returns>
    private static byte Encode(double linear)
    {
        var srgb = linear <= .0031308 ? linear * 12.92 : 1.055 * Math.Pow(linear, 1 / 2.4) - .055;
        return (byte)Math.Clamp((int)Math.Floor(srgb * 255 + .5), 0, 255);
    }
}
