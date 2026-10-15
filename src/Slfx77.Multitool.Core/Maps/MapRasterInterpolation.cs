// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>How a map view resamples a raster drawn at another size than its pixels.</summary>
/// <remarks>
///     Each value names the Direct2D interpolation mode of the same name, which views map one to one; Direct2D's plain
///     Cubic mode is not offered. <see cref="MapRasterSampling.Choose" /> decides which one a draw takes.
/// </remarks>
public enum MapRasterInterpolation
{
    /// <summary>Each output pixel takes the one source pixel under its center, so texels stay hard-edged squares.</summary>
    NearestNeighbor,

    /// <summary>One bilinear sample of the four source pixels around each output pixel's center.</summary>
    Linear,

    /// <summary>The average of four bilinear samples inside each output pixel, for reductions by small factors.</summary>
    MultiSampleLinear,

    /// <summary>Anisotropic filtering over a mipmap chain, following the transformed shape of each output pixel.</summary>
    Anisotropic,

    /// <summary>A variable-size cubic prefilter for reductions, then cubic interpolation.</summary>
    HighQualityCubic
}
