// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Forwards the retained GLB proof entry points to the shared portable numeric kernel.</summary>
internal static class ModelGltfSourceNormalizationImages
{
    /// <summary>Bounds source normalization using signed extrema of x / sqrt(x*x + otherSquares).</summary>
    /// <param name="raw">Four finite stored-component intervals from the original sampler.</param>
    /// <param name="images">Receives four complete stored source images, or an empty array on an unsupported box.</param>
    /// <returns>Whether the box excludes the zero quaternion and the optional finite proof completes.</returns>
    /// <remarks>
    ///     Each finite Float32 square is exact in binary64: it needs at most 48 significant bits and every nonzero
    ///     square lies between 2^-298 and 2^256. The four-square sum is below 2^258. Thus all nonzero norm arithmetic
    ///     is normal binary64, without overflow. Three nonnegative additions incur gamma(3) &lt; 4u relative error;
    ///     square root and division each add at most u. Their combined normalized-component displacement is below
    ///     16u in absolute value because the exact normalized magnitude is at most one. This allowance is charged
    ///     before the final nearest-even Float32 store. Exact zero numerators remain exactly zero.
    /// </remarks>
    internal static bool TryEnclose(IReadOnlyList<B> raw, out B[] images)
    {
        return SceneTrsSourceNormalizationImages.TryEnclose(raw, out images);
    }
}
