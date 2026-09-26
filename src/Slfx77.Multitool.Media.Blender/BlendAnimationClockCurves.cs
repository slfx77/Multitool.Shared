// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Adapts shared clock partitioning to native raw component curves and a finite authored playback window.</summary>
internal static class BlendAnimationClockCurves
{
    /// <summary>Identifies clock declarations without inferring controller behavior from key ranges.</summary>
    internal static bool HasClock(SceneAnimation clip) => clip.Clock is not null ||
        clip.TransformTracks.Any(static t => t.Clock is not null) ||
        clip.EulerRotationTracks.Any(static t => t.Clock is not null) ||
        clip.MorphTracks.Any(static t => t.Clock is not null) ||
        clip.MorphTargetTracks.Any(static t => t.Clock is not null) ||
        clip.MatrixTracks.Any(static t => t.Clock is not null);

    /// <summary>Identifies an effective controller on this independent channel.</summary>
    internal static bool HasClock(BlendAnimationCurve curve) => curve.ClipClock is not null || curve.TrackClock is not null;

    /// <summary>Retimes converted source components, retaining raw quaternion amplitudes and complete source metadata.</summary>
    /// <param name="curve">The unchanged source declaration and explicit closed output window.</param>
    /// <param name="times">Converted source times, including signed domains.</param>
    /// <param name="values">Converted raw component values and per-second derivatives.</param>
    /// <param name="interpolation">The converted STEP, LINEAR or CUBICSPLINE policy.</param>
    /// <param name="token">Cancels certificate, partitioning and unpublished output creation.</param>
    /// <returns>Private retimed arrays and independently scoped key-time and channel-error evidence.</returns>
    /// <exception cref="NotSupportedException">A matrix policy, aggregate precision or bounded native payload cannot be admitted.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation, double KeyErrorUlp,
        double ValueError, SceneClockPrecision Precision) Lower(BlendAnimationCurve curve,
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (curve.MatrixTrack is not null)
            throw new NotSupportedException("Matrix controller clocks require piecewise native retiming.");
        var precision = BlendAnimationClockPrecision.Create(curve, times, values, interpolation, token);
        var perKey = sizeof(float) * (1L + curve.Width * (interpolation == SceneInterpolation.CubicSpline ? 3L : 1L)) +
            curve.Width * 80L;
        var keyLimit = (int)Math.Min(1_048_576, 128L * 1024 * 1024 / perKey);
        var lowered = SceneClockConversion.RetimeKeys(times, values, curve.Width, interpolation,
            sphericalRotation: false, angularRotation: curve.Property == "Rotation", requireUnitRotationKeys: false,
            curve.ClipClock, curve.TrackClock, (curve.PlaybackDurationSeconds, false, true), precision, token,
            maximumKeys: keyLimit);
        return (lowered.Times, lowered.Values, lowered.Interpolation, lowered.ErrorUlp, lowered.ValueError, precision);
    }
}
