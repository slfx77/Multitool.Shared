// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns one derived PNG and measured stored-texel error without retaining source pixels.</summary>
internal sealed class ModelGltfBlendPixelResult
{
    /// <summary>Takes ownership of the complete derived encoding and its preparation accounting.</summary>
    /// <param name="png">The newly allocated PNG, transferred to the result.</param>
    /// <param name="maximumLinearError">The largest absolute linear RGB error across stored texel components.</param>
    /// <param name="requiredWorkingBytes">The conservative memory admission used before conversion.</param>
    internal ModelGltfBlendPixelResult(byte[] png, double maximumLinearError, long requiredWorkingBytes)
    {
        Png = png;
        MaximumLinearError = maximumLinearError;
        RequiredWorkingBytes = requiredWorkingBytes;
    }

    /// <summary>The owned derived PNG, with opaque alpha; no source array is reused.</summary>
    internal byte[] Png { get; }

    /// <summary>The maximum absolute RGB quantization error against the shared float32 linear transfer at stored texels.</summary>
    /// <remarks>This does not bound interpolation, filtering, mip generation or complete rendered blending.</remarks>
    internal double MaximumLinearError { get; }

    /// <summary>The admitted source, conversion and encoder working-byte bound, independent of final PNG compression.</summary>
    internal long RequiredWorkingBytes { get; }
}
