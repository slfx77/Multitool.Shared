// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Adapts shared clock partitioning to native raw component curves and a finite authored playback window.</summary>
internal static class BlendAnimationClockCurves
{
    /// <summary>Identifies clock declarations without inferring controller behavior from key ranges.</summary>
    internal static bool HasClock(SceneAnimation clip)
    {
        return clip.Clock is not null ||
               clip.TransformTracks.Any(static t => t.Clock is not null) ||
               clip.EulerRotationTracks.Any(static t => t.Clock is not null) ||
               clip.MorphTracks.Any(static t => t.Clock is not null) ||
               clip.MorphTargetTracks.Any(static t => t.Clock is not null) ||
               clip.MatrixTracks.Any(static t => t.Clock is not null) ||
               clip.PropertyTracks.Any(static t => t.Clock is not null);
    }

    /// <summary>Identifies an effective controller on this independent channel.</summary>
    internal static bool HasClock(BlendAnimationCurve curve)
    {
        return curve.ClipClock is not null || curve.TrackClock is not null;
    }

    /// <summary>Converts the original independent source channel before applying its composed clocks.</summary>
    /// <remarks>
    ///     A Gamebryo Squad channel's Blender playback premises are checked on its source-time keys during source
    ///     lowering and again here on the retimed keys, whose intervals and inserted values the clocks can change.
    /// </remarks>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier)
        Lower(BlendAnimationCurve curve, CancellationToken token)
    {
        if (curve.MatrixTrack?.GrannySrt is not null)
        {
            return BlendAnimationGrannySrtCurves.LowerClock(curve, token);
        }

        if (curve.MatrixTrack is not null)
        {
            return BlendAnimationMatrixClockCurves.Lower(curve, token);
        }

        if (curve.TransformTrack?.GrannyCurve is not null)
        {
            return BlendAnimationGrannyCurves.LowerClock(curve, token);
        }

        var source = BlendAnimationCurves.LowerSource(curve, token);
        var retimed = Lower(curve, source.Times, source.Values, source.Interpolation, token);
        if (BlendAnimationGamebryoSquadCurves.IsSquad(curve))
        {
            BlendAnimationGamebryoSquadCurves.RequireNative(retimed.Times, retimed.Values, retimed.Interpolation,
                token);
        }

        return retimed;
    }

    /// <summary>Retimes converted source components, retaining raw quaternion amplitudes and complete source metadata.</summary>
    /// <param name="curve">The unchanged source declaration and explicit closed output window.</param>
    /// <param name="times">Converted source times, including signed domains.</param>
    /// <param name="values">Converted raw component values and per-second derivatives.</param>
    /// <param name="interpolation">The converted STEP, LINEAR or CUBICSPLINE policy.</param>
    /// <param name="token">Cancels certificate, partitioning and unpublished output creation.</param>
    /// <returns>
    ///     Private retimed arrays and independently scoped key-time and channel-error evidence, including what the
    ///     imperceptible time tier admitted.
    /// </returns>
    /// <exception cref="NotSupportedException">
    ///     A matrix policy, aggregate precision or bounded native payload cannot be
    ///     admitted.
    /// </exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier) Lower(BlendAnimationCurve curve,
            IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
            CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var precision = BlendAnimationClockPrecision.Create(curve, times, values, interpolation, token);
        return Retime(curve, times, values, interpolation, null, precision, token);
    }

    /// <summary>Applies shared retiming and the same native payload allowance to ordinary and mixed matrix channels.</summary>
    /// <remarks>
    ///     Every channel carries the owner's imperceptible time tier
    ///     (<see cref="SceneClockPrecision.ImperceptibleTimeSeconds" />, ruling 2026-09-27): a span that no narrower span can
    ///     certify within the channel allowance, and whose certified source-time error is within the tier, becomes one smooth
    ///     affine retime instead of held runs one output Float32 step wide, which Blender's 1e-4-frame key search cannot hold
    ///     anyway. The returned precision is the channel's own; the tier states what it admitted.
    /// </remarks>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision, SceneInterpolation[]? SegmentInterpolations,
        SceneClockTimeTier TimeTier)
        Retime(BlendAnimationCurve curve, IReadOnlyList<float> times, IReadOnlyList<float> values,
            SceneInterpolation interpolation, IReadOnlyList<SceneInterpolation>? segments,
            SceneClockPrecision precision, CancellationToken token)
    {
        var perKey = sizeof(float) * (1L + curve.Width * (interpolation == SceneInterpolation.CubicSpline ? 3L : 1L)) +
                     curve.Width * 80L +
                     (curve.MatrixTrack is null && curve.TransformTrack?.GrannyCurve is null ? 0 : sizeof(int));
        var keyLimit = (int)Math.Min(1_048_576, 128L * 1024 * 1024 / perKey);
        var tiered = precision.WithVisualTime(SceneClockPrecision.ImperceptibleTimeSeconds);
        if (curve.MatrixTrack is not null || curve.TransformTrack?.GrannyCurve is not null)
        {
            var mixed = SceneClockConversion.RetimeSegmentsWithEvidence(times, values, curve.Width, interpolation,
                segments,
                false, false, false,
                curve.ClipClock, curve.TrackClock, (curve.PlaybackDurationSeconds, false, true), tiered, token,
                keyLimit);
            return (mixed.Times, mixed.Values, mixed.Interpolation, mixed.ErrorUlp, mixed.ValueError, precision,
                mixed.SegmentInterpolations, mixed.TimeTier);
        }

        var lowered = SceneClockConversion.RetimeKeysWithEvidence(times, values, curve.Width, interpolation,
            false, curve.Property == "Rotation", false,
            curve.ClipClock, curve.TrackClock, (curve.PlaybackDurationSeconds, false, true), tiered, token,
            keyLimit);
        return (lowered.Times, lowered.Values, lowered.Interpolation, lowered.ErrorUlp, lowered.ValueError, precision,
            null,
            lowered.TimeTier);
    }
}
