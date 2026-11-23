// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Lowers Gamebryo Squad rotations to the Core certificate's LINEAR keys and checks Blender's two playback
///     premises.
/// </summary>
/// <remarks>
///     Blender plays the emitted keys as four component-LINEAR F-curves and normalizes when it builds the matrix, which is
///     the normalized linear interpolation the certificate's terms (1) to (4) bound; its total also charges the
///     nlerp-to-slerp
///     term (5), so it is a conservative bound here. Two destination premises are checked on the actual keys, each an
///     explicit
///     refusal: every LINEAR pair of consecutive keys has a provably positive dot product, because component interpolation
///     takes
///     the long way across a sign flip; and every key interval is at least <see cref="MinimumKeySpacingFrames" /> at the
///     importer's
///     <see cref="BlendAnimationAdmission.FramesPerSecond" />, because Blender's F-curve key search treats keys closer
///     than
///     <see cref="NativeKeySearchThresholdFrames" /> as one key. Both are checked on the certificate's source-time keys
///     and again
///     after clock retiming. Both normalization policies convert: the PC Float32 policy against the Blow FastNormalize
///     sampler,
///     the Xbox 360 estimate policy against the unit-normalization center with the certificate's hardware-estimate term
///     added to
///     every leaf (the PC formula is never its substitute).
/// </remarks>
internal static class BlendAnimationGamebryoSquadCurves
{
    /// <summary>The frame distance below which Blender's F-curve evaluation search treats two keys as one key.</summary>
    internal const double NativeKeySearchThresholdFrames = 1e-4;

    /// <summary>The smallest admitted key interval in native frames, twice the search threshold.</summary>
    internal const double MinimumKeySpacingFrames = 2 * NativeKeySearchThresholdFrames;

    /// <summary>Identifies a keyed Gamebryo Squad transform rotation, independently of the counter-warped nlerp policy.</summary>
    /// <param name="curve">The source channel retaining its declared policy.</param>
    /// <returns>Whether the certified Squad lowering applies.</returns>
    internal static bool IsSquad(BlendAnimationCurve curve)
    {
        return curve.TransformTrack is not null && curve.Property == "Rotation" &&
               curve.State == SceneAnimationChannelState.Keyed &&
               curve.Interpolation == SceneInterpolation.GamebryoSquad;
    }

    /// <summary>Returns why a Squad channel cannot be published, without allocating its emitted keys.</summary>
    /// <param name="curve">A channel for which <see cref="IsSquad" /> holds.</param>
    /// <param name="token">Cancels the certificate traversal; cancellation is never reported as a refusal.</param>
    /// <returns>The certificate's refusal reason, or null when the certificate admits the track under its declared policy.</returns>
    /// <exception cref="InvalidOperationException">The channel lost its original transform declaration.</exception>
    /// <exception cref="OperationCanceledException">The certificate traversal was canceled.</exception>
    internal static string? Unsupported(BlendAnimationCurve curve, CancellationToken token)
    {
        var track = SourceTrack(curve);
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        return analysis.IsSupported ? null : analysis.Reason;
    }

    /// <summary>Certifies an admitted channel under its declared policy, refusing any certificate refusal.</summary>
    /// <param name="curve">A channel for which <see cref="IsSquad" /> holds.</param>
    /// <param name="token">Cancels the certificate traversal.</param>
    /// <returns>
    ///     The certificate's key count, observed angular bound and, for the Xbox 360 estimate policy, the largest
    ///     hardware-estimate term that bound includes.
    /// </returns>
    /// <exception cref="NotSupportedException">The certificate refuses.</exception>
    /// <exception cref="InvalidOperationException">The channel lost its original transform declaration.</exception>
    /// <exception cref="OperationCanceledException">The certificate traversal was canceled.</exception>
    internal static SceneGamebryoSquadAnalysis Analyze(BlendAnimationCurve curve, CancellationToken token)
    {
        var track = SourceTrack(curve);
        var analysis = SceneGamebryoSquadCertificate.Analyze(track, token);
        if (!analysis.IsSupported)
        {
            throw new NotSupportedException(analysis.Reason);
        }

        return analysis;
    }

    /// <summary>Emits the certificate's keys in the original signed source-time domain, before any clock retiming.</summary>
    /// <param name="curve">A channel for which <see cref="IsSquad" /> holds.</param>
    /// <param name="token">Cancels certification and unpublished emission.</param>
    /// <returns>LINEAR normalized XYZW keys, or a single STEP key, privately owned and never aliasing the source arrays.</returns>
    /// <exception cref="NotSupportedException">The certificate or a Blender playback premise refuses.</exception>
    /// <exception cref="InvalidOperationException">The channel lost its original transform declaration.</exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled before returning complete buffers.</exception>
    internal static (IReadOnlyList<float> Times, IReadOnlyList<float> Values, SceneInterpolation Interpolation,
        IReadOnlyList<SceneInterpolation>? SegmentInterpolations) Lower(BlendAnimationCurve curve,
            CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var track = SourceTrack(curve);
        var (interpolation, times, values) = SceneGamebryoSquadCertificate.Emit(track, token);
        RequireNative(times, values, interpolation, token);
        return (times, values, interpolation, null);
    }

    /// <summary>Checks the two Blender playback premises on actual quaternion keys.</summary>
    /// <param name="times">Strictly increasing key seconds, in source time before retiming or output time after it.</param>
    /// <param name="values">Four XYZW components per key.</param>
    /// <param name="interpolation">The uniform STEP or LINEAR policy of every interval.</param>
    /// <param name="token">Cancels the key traversal.</param>
    /// <exception cref="NotSupportedException">
    ///     An interval is shorter than <see cref="MinimumKeySpacingFrames" /> at
    ///     <see cref="BlendAnimationAdmission.FramesPerSecond" />, or a LINEAR interval's dot product is not provably
    ///     positive.
    /// </exception>
    /// <remarks>
    ///     Both quantities use Core's outward interval arithmetic, so neither is accepted on a rounded-up measurement:
    ///     the spacing is the lower end of the exact difference of the two Float32 times multiplied exactly by the
    ///     power-of-two
    ///     frame rate, and the dot product is the lower end of the exact sum of the four exact Float32 products.
    /// </remarks>
    internal static void RequireNative(IReadOnlyList<float> times, IReadOnlyList<float> values,
        SceneInterpolation interpolation,
        CancellationToken token)
    {
        if (values.Count != times.Count * 4L)
        {
            throw new NotSupportedException(
                "A Blender Gamebryo Squad channel requires four quaternion components per key.");
        }

        for (var key = 1; key < times.Count; key++)
        {
            if ((key & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var seconds = SceneClockInterval.Exact(times[key]) - SceneClockInterval.Exact(times[key - 1]);
            var frames = seconds.Low * BlendAnimationAdmission.FramesPerSecond;
            if (!(frames >= MinimumKeySpacingFrames))
            {
                throw new NotSupportedException(FormattableString.Invariant(
                    $"Blender Gamebryo Squad keys at {times[key - 1]:R} and {times[key]:R} seconds are closer than {MinimumKeySpacingFrames:R} frame at {BlendAnimationAdmission.FramesPerSecond} FPS; Blender's F-curve search treats keys within {NativeKeySearchThresholdFrames:R} frame as one key."));
            }

            if (interpolation != SceneInterpolation.Linear)
            {
                continue;
            }

            var dot = SceneClockInterval.Exact(0);
            for (var component = 0; component < 4; component++)
            {
                dot += SceneClockInterval.Exact(values[(key - 1) * 4 + component]) *
                       SceneClockInterval.Exact(values[key * 4 + component]);
            }

            if (!(dot.Low > 0))
            {
                throw new NotSupportedException(FormattableString.Invariant(
                    $"Blender Gamebryo Squad keys at {times[key - 1]:R} and {times[key]:R} seconds have no provably positive dot product; component-LINEAR interpolation would take the long way across the sign flip."));
            }
        }
    }

    /// <summary>
    ///     Separates source-time certification from clock execution, retaining the Squad policy and every other
    ///     declaration.
    /// </summary>
    /// <param name="curve">A channel carrying its original transform declaration.</param>
    /// <returns>
    ///     The original track when it has no controller clock, otherwise a clock-free copy with the same keys, inner
    ///     points and declarations.
    /// </returns>
    /// <exception cref="InvalidOperationException">The channel lost its original transform declaration.</exception>
    internal static SceneTransformTrack SourceTrack(BlendAnimationCurve curve)
    {
        var track = curve.TransformTrack ??
                    throw new InvalidOperationException(
                        "A Gamebryo Squad curve requires its original transform declaration.");
        return track.Clock is null
            ? track
            : new SceneTransformTrack(track.NodeIndex, track.Property, track.Times, track.Values, track.Interpolation,
                null,
                track.State, track.StaticValue, track.Spline, track.TbcParameters, track.TbcEndpoints,
                track.SourcePolicy, track.GamebryoSquadPolicy);
    }
}
