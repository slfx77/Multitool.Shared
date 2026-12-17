// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Charges source conversion and clock arithmetic to the same explicitly scoped native channel allowance.</summary>
internal static class BlendAnimationClockPrecision
{
    /// <summary>Retains source-conversion error instead of granting a fresh allowance after interpolation conversion.</summary>
    /// <param name="curve">The original source declaration.</param>
    /// <param name="times">Lowered source keys before retiming.</param>
    /// <param name="values">Lowered components, including cubic tangent triples.</param>
    /// <param name="interpolation">The lowered numeric policy.</param>
    /// <param name="token">Cancels component traversal and continuous source-curve proof.</param>
    /// <returns>A quaternion-degree or local-component-ratio policy excluding native runtime and world-space amplification.</returns>
    /// <exception cref="NotSupportedException">The original tangent conversion cannot be certified.</exception>
    internal static SceneClockPrecision Create(BlendAnimationCurve curve, IReadOnlyList<float> times,
        IReadOnlyList<float> values, SceneInterpolation interpolation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (curve.Property == "Rotation")
        {
            return new SceneClockPrecision(.1, "normalized quaternion orientation", "degrees", 1, false, false,
                RotationPrior(curve, token));
        }

        var error = 0d;
        if (curve.Spline is { } spline)
        {
            error = SceneBSplineComponentConversion.Analyze(spline, token).Error;
        }
        else if (curve.Interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc &&
                 !SceneSourceTangentBounds.TryError(curve.Times, curve.Values, curve.Width, curve.Interpolation,
                     curve.TbcParameters, curve.TbcEndpoints, false, out error, out _, token))
        {
            throw new NotSupportedException(
                "The original source tangents cannot be certified before Blender clock retiming.");
        }

        // Use one fixed denominator for both certificates. Key values are contained in their analytic control hull;
        // tangents are not values and must not enlarge this denominator simply because their units are per second.
        var magnitude = 1d;
        var parts = interpolation == SceneInterpolation.CubicSpline ? 3 : 1;
        var valueOffset = parts == 3 ? curve.Width : 0;
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < curve.Width; component++)
            {
                magnitude = Math.Max(magnitude,
                    Math.Abs((double)values[key * parts * curve.Width + valueOffset + component]));
            }
        }

        var factor = Math.BitIncrement(1 / magnitude);
        var prior = error > 0 ? Math.BitIncrement(error * factor) : 0;
        return new SceneClockPrecision(.000001, "local components / max(1, lowered source key magnitude)", "ratio",
            factor, false, false, prior);
    }

    /// <summary>Reuses the source interpolation's continuous angular certificate, preserving each distinct arithmetic model.</summary>
    private static double RotationPrior(BlendAnimationCurve curve, CancellationToken token)
    {
        if (curve.Spline is { } spline)
        {
            var analysis = SceneBSplineComponentConversion.Analyze(spline, token);
            return SceneQuaternionBSplineAdmission.Analyze(spline, analysis.Error, token).MaximumAngularErrorDegrees;
        }

        if (BlendAnimationGamebryoSquadCurves.IsSquad(curve))
        {
            return BlendAnimationGamebryoSquadCurves.Analyze(curve, token).MaximumErrorDegrees;
        }

        if (BlendAnimationGamebryoCurves.IsGamebryo(curve))
        {
            return SceneGamebryoComponentConversion.Analyze(BlendAnimationGamebryoCurves.SourceTrack(curve), token)
                .MaximumAngularErrorDegrees;
        }

        if (BlendAnimationQuaternionCurves.IsPolynomial(curve))
        {
            return SceneQuaternionPolynomialAdmission.Analyze(curve.Times, curve.Values, curve.Interpolation, token)
                .MaximumAngularErrorDegrees;
        }

        return SceneQuaternionComponentConversion.Analyze(curve.Times, curve.Values, curve.Interpolation, token);
    }
}
