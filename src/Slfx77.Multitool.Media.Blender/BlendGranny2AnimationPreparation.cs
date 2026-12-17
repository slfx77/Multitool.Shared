// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Prepares native Granny 2 candidate keys for Blender's independent matrix-channel destination.</summary>
/// <remarks>
///     The shared sampler owns native interpretation. Blender owns duration selection and native
///     matrix-curve evaluation. Neither sampled matrices nor destination-only bounds establish source fidelity.
///     Work is shared sampling plus O(K) destination preparation; owned storage is O(K), K at most 65,536.
/// </remarks>
internal static class BlendGranny2AnimationPreparation
{
    // Sample arrays stay live while destination preparation copies keys/values and builds policies and bounds.
    private const long DestinationReservation = 4096L + SceneGranny2AnimationSampling.MaximumKeys * 128L;

    /// <summary>Prepares a complete source-bound candidate without mutating clocks, controls or earlier results.</summary>
    /// <param name="curve">An original matrix-channel view produced by the shared Blender enumeration.</param>
    /// <param name="additionalOutputTimes">Optional exact native resampling keys inside the complete output interval.</param>
    /// <param name="retainedBytes">Other live conversion buffers charged against the shared 128 MiB allowance.</param>
    /// <param name="chargeWork">Persistent visit accounting; charges survive failure and cancellation.</param>
    /// <param name="cancellationToken">Cancels preflight, source sampling and private destination preparation.</param>
    /// <returns>Immutable candidate matrices and destination evidence, with no source-error claim.</returns>
    /// <exception cref="ArgumentException">The view does not retain its exact original track, clip and clocks.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The retained-memory charge or requested keys are invalid.</exception>
    /// <exception cref="NotSupportedException">Source domain, playback extent, storage or native evaluation is unsupported.</exception>
    internal static BlendGranny2AnimationCandidate Prepare(BlendAnimationCurve curve,
        IReadOnlyList<float>? additionalOutputTimes = null, long retainedBytes = 0, Action<int>? chargeWork = null,
        CancellationToken cancellationToken = default)
    {
        var (clip, track) = ValidateContext(curve, retainedBytes, false, cancellationToken);
        var samples = SceneGranny2AnimationSampling.Prepare(clip, track, () => Duration(curve, clip, cancellationToken),
            additionalOutputTimes, retainedBytes + DestinationReservation, chargeWork, cancellationToken);
        return PrepareDestination(samples, chargeWork, cancellationToken);
    }

    /// <summary>Reuses exact original frames and samples only new instants before rebuilding Blender's complete destination.</summary>
    /// <param name="curve">The unchanged source channel, clocks and complete playback context.</param>
    /// <param name="previous">An immutable candidate belonging to that exact source and playback extent.</param>
    /// <param name="additionalOutputTimes">Requested native keys; all previous keys and matrix bits are retained.</param>
    /// <param name="retainedBytes">Other live buffers; callers may conservatively include the previous sample storage again.</param>
    /// <param name="chargeWork">Persistent accounting for actual copying, new sampling and destination preparation.</param>
    /// <param name="cancellationToken">Cancels validation and private preparation before any result is published.</param>
    /// <returns>A complete independent candidate, without a source-error or export-admission claim.</returns>
    /// <exception cref="ArgumentException">The source identity or stored playback extent differs.</exception>
    /// <exception cref="NotSupportedException">Memory, key count or actual native execution cannot admit the result.</exception>
    internal static BlendGranny2AnimationCandidate Refine(BlendAnimationCurve curve,
        BlendGranny2AnimationCandidate previous, IReadOnlyList<float> additionalOutputTimes,
        long retainedBytes = 0, Action<int>? chargeWork = null, CancellationToken cancellationToken = default)
    {
        var (clip, track) = ValidateContext(curve, retainedBytes, true, cancellationToken);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(additionalOutputTimes);
        if (!ReferenceEquals(previous.Samples.Clip, clip) || !ReferenceEquals(previous.Samples.Track, track) ||
            BitConverter.SingleToInt32Bits(previous.Samples.PlaybackDurationSeconds) !=
            BitConverter.SingleToInt32Bits(Duration(curve, clip, cancellationToken)))
        {
            throw new ArgumentException(
                "Native Blender refinement requires the exact previous source and playback extent.", nameof(previous));
        }

        var samples = SceneGranny2AnimationSampling.Refine(previous.Samples, additionalOutputTimes,
            retainedBytes + DestinationReservation, chargeWork, cancellationToken);
        return PrepareDestination(samples, chargeWork, cancellationToken);
    }

    /// <summary>Checks the exact enumerated channel and reserves destination storage before native preparation.</summary>
    private static (SceneAnimation Clip, SceneMatrixTrack Track) ValidateContext(BlendAnimationCurve curve,
        long retainedBytes, bool refinement, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        if (retainedBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes - DestinationReservation)
        {
            const string message = "Retained buffers leave no working allowance for native Blender matrix curves.";
            throw refinement ? SceneBoundResourceFailure.Create(message) : new NotSupportedException(message);
        }

        if (curve.SourceAnimation is not { } clip || curve.MatrixTrack is not { Granny2Srt: not null } track ||
            curve.SourceDomain != "matrix-tracks" || curve.SourceTrack < 0 ||
            curve.SourceTrack >= clip.MatrixTracks.Count ||
            !ReferenceEquals(clip.MatrixTracks[curve.SourceTrack], track) || curve.Node != track.NodeIndex ||
            curve.Property != "LocalMatrix" || curve.Width != 16 || curve.ComponentOffset != 0 ||
            !ReferenceEquals(curve.ClipClock, clip.Clock) || !ReferenceEquals(curve.TrackClock, track.Clock))
        {
            throw new ArgumentException(
                "Native Blender candidates require the unchanged original matrix-channel context.", nameof(curve));
        }

        return (clip, track);
    }

    /// <summary>Charges and builds every destination key while retaining independently owned native samples.</summary>
    private static BlendGranny2AnimationCandidate PrepareDestination(SceneGranny2AnimationSamples samples,
        Action<int>? chargeWork, CancellationToken cancellationToken)
    {
        chargeWork?.Invoke(samples.Times.Count);
        cancellationToken.ThrowIfCancellationRequested();
        var destination = BlendMatrixDestinationCertificate.Prepare(samples.Times, samples.Values,
            SceneInterpolation.Linear, null, cancellationToken, samples.PlaybackDurationSeconds);
        cancellationToken.ThrowIfCancellationRequested();
        return new BlendGranny2AnimationCandidate(samples, destination);
    }

    /// <summary>Retains Blender's playback policy and rejects a stale or out-of-range view before allocating sample keys.</summary>
    /// <param name="curve">The exact enumerated playback context.</param>
    /// <param name="clip">Original source owner.</param>
    /// <param name="token">Cancels shared window derivation.</param>
    /// <returns>The exact admitted Float32 endpoint.</returns>
    private static float Duration(BlendAnimationCurve curve, SceneAnimation clip, CancellationToken token)
    {
        if (clip.DurationSeconds is null && BlendAnimationClockCurves.HasClock(clip) &&
            SceneClockConversion.PlaybackWindowFailure(SceneClockConversion.PlaybackWindow(clip, token)) is { } failure)
        {
            throw new NotSupportedException(failure);
        }

        var duration = BlendAnimationAdmission.Duration(clip, token);
        if (!float.IsFinite(duration) || BitConverter.SingleToInt32Bits(duration) < 0 ||
            duration > BlendAnimationAdmission.MaximumDurationSeconds)
        {
            throw new NotSupportedException("Native Blender candidate playback exceeds its finite scene timeline.");
        }

        if (BitConverter.SingleToInt32Bits(duration) != BitConverter.SingleToInt32Bits(curve.PlaybackDurationSeconds))
        {
            throw new ArgumentException("The native Blender curve has a stale playback extent.", nameof(curve));
        }

        return duration;
    }
}
