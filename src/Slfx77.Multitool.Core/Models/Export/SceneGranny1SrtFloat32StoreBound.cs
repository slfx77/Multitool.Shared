// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds one round-to-nearest Float32 store over its complete independently enclosed runtime input box.</summary>
internal static class SceneGranny1SrtFloat32StoreBound
{
    /// <summary>Returns a conservative absolute rounding radius, or infinity when a finite store is not proved.</summary>
    /// <param name="low">Inclusive input lower bound, including every preceding arithmetic and source error.</param>
    /// <param name="high">Inclusive input upper bound, including every preceding arithmetic and source error.</param>
    /// <returns>Half the largest relevant binary32 spacing, exactly representable in binary64, or positive infinity.</returns>
    /// <remarks>The shared binary32 conversion contract preserves this source-specific call site's existing behavior.</remarks>
    internal static double MaximumRoundoff(double low, double high)
    {
        return Float32RoundingBound.MaximumRoundoff(low, high);
    }
}
