// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Lowers retained Granny translation and scale with source-window, segment and precision ownership intact.</summary>
internal static class BlendAnimationGrannyCurves
{
    /// <summary>Converts the signed source hull actually reached by the declared clocks, or the unclocked playback window.</summary>
    /// <param name="curve">The retained numeric transform declaration and its playback context.</param>
    /// <param name="token">Cancels range discovery and complete polynomial conversion.</param>
    /// <returns>Owned source-window keys and separate component-storage and inclusive-boundary certificates.</returns>
    /// <exception cref="NotSupportedException">The component semantics or bounded polynomial conversion are not supported.</exception>
    internal static (int ComponentCount, float[] Times, float[] Values, SceneInterpolation Interpolation,
        SceneInterpolation[]? SegmentInterpolations, double MaximumNormalizedComponentError,
        double MaximumAbsoluteComponentError, double Magnitude, double MaximumBoundaryShiftSeconds)
        Source(BlendAnimationCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var granny = curve.TransformTrack?.GrannyCurve ??
                     throw new InvalidOperationException("Granny conversion requires its retained source controls.");
        if (curve.Property is not ("Translation" or "Scale") || curve.Width != 3)
        {
            throw new NotSupportedException("Granny native curves currently support translation and scale only.");
        }

        var range = BlendAnimationClockCurves.HasClock(curve)
            ? SceneClockSampling.ReachedRange(curve.ClipClock, curve.TrackClock,
                curve.PlaybackDurationSeconds, SceneGrannyComponentConversion.MaximumKeys, token)
            : (Minimum: 0f, Maximum: curve.PlaybackDurationSeconds);
        var lowered = SceneGrannyComponentConversion.LowerWindow(granny, range.Minimum, range.Maximum, token);
        var bridged = SceneGrannyComponentBoundaries.MeasureBridgedIntervalSeconds(granny, lowered.Times,
            lowered.Interpolation, lowered.SegmentInterpolations, token);
        if (Math.Max(bridged, lowered.MaximumBoundaryShiftSeconds) > SceneClockPrecision.ImperceptibleTimeSeconds)
        {
            throw new NotSupportedException(
                "A Granny source-boundary interval exceeds the supported sub-millisecond time allowance.");
        }

        return lowered;
    }

    /// <summary>Retimes all mixed segments while charging the prior source-storage error to the same component allowance.</summary>
    /// <param name="curve">A keyed translation or scale with explicit clip or controller clocks.</param>
    /// <param name="token">Cancels source conversion, retiming and native handle precision checks.</param>
    /// <returns>Native output buffers with clock evidence; inclusive source-boundary shift remains separately reported.</returns>
    /// <exception cref="NotSupportedException">Aggregate precision, native storage or bounded conversion cannot be admitted.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier) LowerClock(BlendAnimationCurve curve, CancellationToken token)
    {
        var source = Source(curve, token);
        var factor = Math.BitIncrement(1 / source.Magnitude);
        var prior = source.MaximumAbsoluteComponentError > 0
            ? Math.BitIncrement(source.MaximumAbsoluteComponentError * factor)
            : 0;
        var precision = new SceneClockPrecision(.000001,
            "local Granny components / max(1, lowered source key magnitude)", "ratio", factor, false, false, prior);
        var output = BlendAnimationClockCurves.Retime(curve, source.Times, source.Values,
            source.Interpolation, source.SegmentInterpolations, precision, token);
        var valueError = BlendAnimationMatrixNativePrecision.Apply(output.Times, output.Values,
            output.Interpolation, output.SegmentInterpolations, precision, output.ValueError, token,
            out var nativeError, curve.Width);
        var tier = output.TimeTier;
        if (tier.Used && nativeError > 0)
        {
            tier = tier with
            {
                ValueError = Math.BitIncrement(tier.ValueError + nativeError),
                ValueBound = Math.BitIncrement(tier.ValueBound + nativeError)
            };
        }

        return (output.Times, output.Values, output.Interpolation, output.KeyErrorUlp,
            valueError, precision, output.SegmentInterpolations, tier);
    }
}
