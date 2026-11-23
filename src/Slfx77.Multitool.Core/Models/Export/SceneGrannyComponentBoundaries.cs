// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Classifies source-time intervals whose finite-Float32 endpoint preservation needs a separate time-domain
///     certificate.
/// </summary>
public static class SceneGrannyComponentBoundaries
{
    /// <summary>Measures genuine repeated-knot jumps and uncertified quadratic chord interiors in lowered source time.</summary>
    /// <param name="source">The unchanged numeric source used for component lowering.</param>
    /// <param name="times">Finite strictly increasing source-time keys returned by component lowering, before clock retiming.</param>
    /// <param name="interpolation">The returned STEP, LINEAR or CUBICSPLINE policy.</param>
    /// <param name="segmentInterpolations">The returned optional per-interval policies, with one entry fewer than keys.</param>
    /// <param name="cancellationToken">Cancels validation and each candidate-interval inspection.</param>
    /// <returns>The outward maximum affected interval width in source seconds, or zero without an affected interval.</returns>
    /// <remarks>
    ///     An adjacent pair has no representable interior Float32 source sample. Its endpoint-preserving LINEAR chord
    ///     may nevertheless smooth a true source jump or replace a curved quadratic interior in continuous destination
    ///     time. The numeric lowerer does not certify those quadratic interiors with its Bernstein component bound.
    ///     This method measures their complete time extent; it does not supply an amplitude bound or map the extent
    ///     through a clock. Ordinary continuous degree-one spans are already linear and incur no such approximation.
    ///     Cost is O(key count × log(source control count)) time and O(1) auxiliary space; source buffers never change.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source or time list is null.</exception>
    /// <exception cref="ArgumentException">The key ordering, policy or policy count is not a lowered numeric timeline.</exception>
    /// <exception cref="NotSupportedException">The key count exceeds the component lowerer's fixed output budget.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before a certificate was returned.</exception>
    public static double MeasureBridgedIntervalSeconds(SceneGrannyCurve source, IReadOnlyList<float> times,
        SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segmentInterpolations,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(times);
        if (times.Count == 0 ||
            interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear
                or SceneInterpolation.CubicSpline) ||
            (segmentInterpolations is { } policies && policies.Count != times.Count - 1))
        {
            throw new ArgumentException(
                "A lowered Granny timeline requires keys and matching standard segment policies.", nameof(times));
        }

        if (times.Count > SceneGrannyComponentConversion.MaximumKeys)
        {
            throw new NotSupportedException("Granny boundary analysis exceeds the component lowerer's key budget.");
        }

        var result = 0d;
        for (var index = 0; index < times.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!float.IsFinite(times[index]) || (index > 0 && times[index] <= times[index - 1]))
            {
                throw new ArgumentException("Lowered Granny times must be finite and strictly increasing.",
                    nameof(times));
            }

            if (index == 0)
            {
                continue;
            }

            var policy = segmentInterpolations?[index - 1] ?? interpolation;
            if (policy is not (SceneInterpolation.Step or SceneInterpolation.Linear or SceneInterpolation.CubicSpline))
            {
                throw new ArgumentException("A lowered Granny interval requires a standard interpolation policy.",
                    nameof(segmentInterpolations));
            }
#pragma warning disable S1244 // Exact Float32 adjacency is the domain boundary; an epsilon could include representable interior times.
            if (policy == SceneInterpolation.Linear && MathF.BitIncrement(times[index - 1]).Equals(times[index]) &&
                (source.Degree == 2 || SourceJumpsAt(source, times[index])))
            {
                result = Math.Max(result, Math.BitIncrement((double)times[index] - times[index - 1]));
            }
#pragma warning restore S1244
        }

        return result;
    }

    /// <summary>Identifies an exact repeated-knot discontinuity from control identities rather than nearby samples.</summary>
    /// <param name="source">The numeric source with strict-next degree-one or degree-two selection.</param>
    /// <param name="boundary">The original time at the end of a candidate adjacent-Float32 bridge.</param>
    /// <returns>Whether a component's analytic left limit differs from its next-selector boundary value.</returns>
    /// <remarks>
    ///     For a repeated run the incoming linear or quadratic limit is its first control. Linear departure selects
    ///     the run's last control. Quadratic departure has zero level-zero and level-one-A coefficients and selects
    ///     the penultimate control. At a terminal run the clamped selector shifts the selected control one place
    ///     earlier; its virtual next-knot denominator is multiplied by level zero and does not affect this limit.
    ///     Simple linear knots and simple/double quadratic knots remain continuous. Exact equal control values,
    ///     including either signed zero, do not create a jump.
    /// </remarks>
    private static bool SourceJumpsAt(SceneGrannyCurve source, float boundary)
    {
        if (source.Degree == 0)
        {
            return false;
        }

        var first = KnotBoundary(source.Times, boundary, false);
        var end = KnotBoundary(source.Times, boundary, true);
        if (end - first < 2)
        {
            return false;
        }

        var destination = end - source.Degree - (end == source.ControlPointCount ? 1 : 0);
        if (destination <= first)
        {
            return false;
        }

        for (var component = 0; component < source.ComponentCount; component++)
        {
#pragma warning disable S1244 // Exact authored component equality, including equal signed zeros, determines whether a mathematical jump exists.
            if (!source.ControlPoints[first * source.ComponentCount + component].Equals(
                    source.ControlPoints[destination * source.ComponentCount + component]))
            {
                return true;
            }
#pragma warning restore S1244
        }

        return false;
    }

    /// <summary>Locates an equal-knot run's first or exclusive final index without traversing the run.</summary>
    /// <param name="times">The original nondecreasing source knots.</param>
    /// <param name="value">The finite candidate boundary time.</param>
    /// <param name="afterEquals">True selects the first strictly later knot; false selects the first equal or later knot.</param>
    /// <returns>The requested index, or the source count when no later qualifying knot exists.</returns>
    private static int KnotBoundary(IReadOnlyList<float> times, float value, bool afterEquals)
    {
        var first = 0;
        var end = times.Count;
        while (first < end)
        {
            var middle = first + (end - first) / 2;
            if (afterEquals ? times[middle] <= value : times[middle] < value)
            {
                first = middle + 1;
            }
            else
            {
                end = middle;
            }
        }

        return first;
    }
}
