// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts implicit rational spline boundaries to Float32 seconds with explicit rounding evidence.</summary>
internal static class ModelGltfSplineTimeline
{
    /// <summary>Accepts a signed spline domain, which only a clocked channel can present here.</summary>
    /// <remarks>
    ///     A clock-free channel with a negative spline start is refused by <see cref="ModelGltfTransformChannels" />
    ///     before conversion; a clocked one is converted in its signed source time and then retimed into nonnegative output
    ///     time by <see cref="ModelGltfClockLowering" />. The endpoints are already validated finite and increasing.
    /// </remarks>
    internal static void RequireDomain(SceneBSplineCurve curve)
    {
        SceneBSplineTimeline.RequireDomain(curve);
    }

    /// <summary>Returns one rounded boundary without accumulating successive interval additions.</summary>
    internal static float Time(SceneBSplineCurve curve, int numerator, int denominator)
    {
        return SceneBSplineTimeline.Time(curve, numerator, denominator);
    }

    /// <summary>Proves whether a Float32 boundary equals the exact rational source knot, including widely separated exponents.</summary>
    internal static bool IsExact(SceneBSplineCurve curve, float time, int numerator, int denominator)
    {
        return SceneBSplineTimeline.IsExact(curve, time, numerator, denominator);
    }

    /// <summary>Bounds boundary displacement against exact dyadic endpoints, not a second rounded time calculation.</summary>
    internal static double ErrorBound(SceneBSplineCurve curve, int numerator, int denominator)
    {
        return SceneBSplineTimeline.ErrorBound(curve, numerator, denominator);
    }
}
