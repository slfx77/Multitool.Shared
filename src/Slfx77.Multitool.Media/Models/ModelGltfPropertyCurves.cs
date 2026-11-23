// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers target-free property curves through the existing numeric tangent and spline implementations.</summary>
internal static class ModelGltfPropertyCurves
{
    /// <summary>Reserves half the absolute component allowance for curve conversion and clock arithmetic.</summary>
    internal const double StageAllowance = 0.0000005;

    /// <summary>Limits one expanded property curve before packing and pointer-channel allocation.</summary>
    internal const int MaximumKeys = 65_536;

    /// <summary>Produces standard numeric keys in source time without inventing a mesh or transform target.</summary>
    /// <param name="curve">The immutable numeric source curve.</param>
    /// <param name="duration">Optional authored hold duration for a constant.</param>
    /// <param name="token">Cancels analytic certification and numeric conversion.</param>
    /// <returns>A borrowed source or owned derived standard curve; its arrays are never mutated.</returns>
    /// <exception cref="NotSupportedException">Expansion or continuous conversion error exceeds the admitted bound.</exception>
    internal static ModelGltfNumericCurve Lower(SceneCurve curve, float? duration, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (curve.State == SceneAnimationChannelState.Constant)
        {
            var count = duration is > 0 ? 2 : 1;
            var values = new float[count * curve.ComponentCount];
            for (var key = 0; key < count; key++)
            for (var component = 0; component < curve.ComponentCount; component++)
            {
                values[key * curve.ComponentCount + component] = curve.StaticValue![component];
            }

            return new ModelGltfNumericCurve(count == 2 ? [0, duration!.Value] : [0], values, curve.ComponentCount,
                SceneInterpolation.Step);
        }

        var keys = curve.Spline is { } spline
            ? checked(spline.ControlPointCount - spline.Degree + 1)
            : curve.Times.Count;
        if (keys > MaximumKeys)
        {
            throw new NotSupportedException("A property curve exceeds the 65,536-key preparation limit.");
        }

        var precision = ModelGltfClockPrecision.Property(curve, token);
        if (precision.RequireExact || !precision.Admits(0))
        {
            throw new NotSupportedException(
                "Property curve conversion exceeds its reserved absolute component allowance.");
        }

        if (curve.Spline is { } sourceSpline)
        {
            var lowered = ModelGltfBSpline.LowerNumeric(sourceSpline, token);
            return new ModelGltfNumericCurve(lowered.Times, lowered.Values, curve.ComponentCount,
                lowered.Interpolation);
        }

        if (ModelGltfSourceCurves.IsSource(curve.Interpolation))
        {
            var lowered = ModelGltfSourceCurves.Lower(curve.Times, curve.Values, curve.ComponentCount,
                curve.Interpolation, curve.TbcParameters, curve.TbcEndpoints, token);
            return new ModelGltfNumericCurve(curve.Times, lowered.Values, curve.ComponentCount, lowered.Interpolation);
        }

        return new ModelGltfNumericCurve(curve.Times, curve.Values, curve.ComponentCount, curve.Interpolation);
    }
}
