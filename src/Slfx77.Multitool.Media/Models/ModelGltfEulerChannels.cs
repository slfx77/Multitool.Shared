// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Integrates independently keyed Euler axes with bounded ordinary quaternion channels.</summary>
internal static class ModelGltfEulerChannels
{
    /// <summary>Counts complete derived rotations and records source-indexed angular admission before emission.</summary>
    /// <param name="clip">The original clip, including common controller clocks and authored hold duration.</param>
    /// <param name="clipIndex">Its original ordinal, independent of output clip omission and duplicate names.</param>
    /// <param name="budget">Shared document key and numeric-payload limits.</param>
    /// <param name="limitations">Receives failures preventing partial clip publication.</param>
    /// <param name="token">Cancels source conversion and continuous angular certification.</param>
    /// <returns>One conversion or refusal row per original Euler rotation track.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(SceneAnimation clip, int clipIndex,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        for (var index = 0; index < clip.EulerRotationTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.EulerRotationTracks[index];
            var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
            var feature = "animation/euler-rotation-tracks/" + index.ToString(CultureInfo.InvariantCulture) +
                          "/rotation";
            ModelFidelityRow row;
            try
            {
                var analysis = ModelGltfEulerRotation.Analyze(track, token);
                if (!analysis.IsSupported)
                {
                    throw new NotSupportedException(analysis.Reason);
                }

                var count = !HasKeyedAxis(track) && clip.DurationSeconds is > 0 ? 2 : analysis.KeyCount;
                budget.Reserve(count);
                budget.ReserveMorphBytes(checked(80L * count));
                row = new ModelFidelityRow(target, feature, ModelFidelityOutcome.Approximated,
                    "animation.euler-rotation-converted",
                    "Independent Euler XYZ axes compose as qZ*qY*qX and become bounded quaternion keys. " +
                    "Adaptive angular certification preserves winding instead of interpolating only the original endpoint orientations. " +
                    "Axis conversion, source arithmetic and output precision are included; source curves, order, clocks and policy remain metadata. " +
                    "The source-runtime envelope assumes MathF sine/cosine absolute error at most 2^-20; platform qualification remains separate. " +
                    "The conversion reserves 0.05 degrees within the combined 0.1-degree rotation and clock allowance.",
                    new ModelFidelityBounds("Euler XYZ rotation", "degrees", 0.1, analysis.MaximumErrorDegrees));
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                                  or InvalidDataException)
            {
                limitations.Add(exception.Message);
                row = new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                    "animation.euler-rotation-unrepresentable", exception.Message);
            }

            yield return row;
        }
    }

    /// <summary>Emits certified local rotations without modifying source axes or other local TRS components.</summary>
    /// <param name="clip">The original admitted clip and its optional output timeline.</param>
    /// <param name="token">Cancels source conversion, clock expansion and unpublished key allocation.</param>
    /// <returns>One quaternion channel for each exact original node target.</returns>
    internal static IEnumerable<SceneTransformTrack> Lower(SceneAnimation clip, CancellationToken token)
    {
        (double Seconds, bool Repeats, bool Commensurate)? window =
            ModelGltfClockLowering.HasClock(clip, token) ? ModelGltfClockLowering.Window(clip, token) : null;
        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            var output = ModelGltfEulerRotation.Emit(track, token);
            SceneTransformTrack lowered;
            if (!HasKeyedAxis(track) && clip.DurationSeconds is > 0)
            {
                lowered = new SceneTransformTrack(track.NodeIndex, SceneTransformProperty.Rotation,
                    [0, clip.DurationSeconds.Value],
                    output.Values.Concat(output.Values), SceneInterpolation.Step);
            }
            else
            {
                lowered = new SceneTransformTrack(track.NodeIndex, SceneTransformProperty.Rotation, output.Times,
                    output.Values, output.Interpolation);
            }

            yield return HasKeyedAxis(track) && window is { } timeline &&
                         (clip.Clock is not null || track.Clock is not null)
                ? ModelGltfClockLowering.RetimeEuler(lowered, clip, track, timeline, token)
                : lowered;
        }
    }

    /// <summary>Distinguishes an authored keyed timeline from three constant axes whose controller cannot change the value.</summary>
    /// <param name="track">The validated three-axis source declaration.</param>
    /// <returns>True when at least one original axis owns keys or spline controls.</returns>
    internal static bool HasKeyedAxis(SceneEulerRotationTrack track)
    {
        return track.X.State == SceneAnimationChannelState.Keyed || track.Y.State == SceneAnimationChannelState.Keyed ||
               track.Z.State == SceneAnimationChannelState.Keyed;
    }
}
