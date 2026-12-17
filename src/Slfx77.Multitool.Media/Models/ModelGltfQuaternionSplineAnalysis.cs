// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reports bounded quaternion conversion admission without allocating emitted key arrays.</summary>
internal readonly record struct ModelGltfQuaternionSplineAnalysis(
    bool IsSupported,
    int KeyCount,
    double MaximumErrorRadians,
    string? Reason)
{
    /// <summary>Returns a conservatively rounded angular bound in degrees.</summary>
    internal double MaximumErrorDegrees => Math.BitIncrement(
        Math.BitIncrement(MaximumErrorRadians * 180) / Math.BitDecrement(Math.PI));
}
