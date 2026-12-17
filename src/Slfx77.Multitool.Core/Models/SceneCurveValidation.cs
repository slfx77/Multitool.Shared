// SPDX-License-Identifier: 0BSD

using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Reuses numeric channel validation while keeping target and clock ownership outside a curve.</summary>
internal static class SceneCurveValidation
{
    /// <summary>Checks state/payload consistency and applies the containing track's signed-time policy.</summary>
    /// <param name="curve">The immutable numeric curve with an explicit one-through-four component domain.</param>
    /// <param name="allowSignedTimes">Whether structural validation or an explicit clip/track clock admits signed times.</param>
    /// <param name="cancellationToken">Cancels source key, value and parameter traversal.</param>
    /// <exception cref="InvalidDataException">The curve is not a valid numeric source or needs an undeclared clock.</exception>
    internal static void Validate(SceneCurve curve, bool allowSignedTimes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(curve);
        cancellationToken.ThrowIfCancellationRequested();
        if (curve.ComponentCount is < 1 or > 4)
        {
            Fail("A numeric curve requires one through four components.");
        }

        if (curve.State is not (SceneAnimationChannelState.Keyed or SceneAnimationChannelState.Constant))
        {
            Fail("A numeric curve must be keyed or constant; undriven state belongs to a track.");
        }

        if (curve.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step
            or SceneInterpolation.CubicSpline or
            SceneInterpolation.Hermite or SceneInterpolation.Tbc or SceneInterpolation.BSpline))
        {
            Fail("A numeric curve requires component interpolation; quaternion policies belong to rotation tracks.");
        }

        if (curve.StaticValue is { } value)
        {
            if (value.Count != curve.ComponentCount)
            {
                Fail("A static curve value requires its complete component vector.");
            }

            foreach (var component in value)
            {
                if (!float.IsFinite(component))
                {
                    Fail("Static curve values must be finite.");
                }
            }
        }

        if (curve.State == SceneAnimationChannelState.Constant)
        {
            if (curve.StaticValue is null)
            {
                Fail("A constant curve requires its complete static value.");
            }

            if (curve.Times.Count != 0 || curve.Values.Count != 0 || curve.Spline is not null ||
                curve.TbcParameters is not null || curve.TbcEndpoints is not null)
            {
                Fail("A constant curve cannot carry key, spline or TBC payloads.");
            }

            return;
        }

        SceneTbcTrackValidation.Validate(curve.Interpolation, curve.Times.Count, curve.ComponentCount,
            curve.TbcParameters, curve.TbcEndpoints, cancellationToken);
        if (curve.Interpolation == SceneInterpolation.BSpline)
        {
            if (curve.Spline is null || curve.Spline.ComponentCount != curve.ComponentCount ||
                curve.Times.Count != 0 || curve.Values.Count != 0)
            {
                Fail("A keyed B-spline curve requires exact-width source controls and no expanded key arrays.");
            }

            if (!allowSignedTimes && curve.Spline!.StartSeconds < 0)
            {
                Fail("A signed B-spline source interval requires an explicit clip or track clock.");
            }

            return;
        }

        if (curve.Spline is not null)
        {
            Fail("Only keyed B-spline interpolation can carry source spline controls.");
        }

        SceneAnimationValidation.ValidateValues(curve.Times, curve.Values, curve.ComponentCount, curve.Interpolation,
            allowSignedTimes, cancellationToken);
    }
}
