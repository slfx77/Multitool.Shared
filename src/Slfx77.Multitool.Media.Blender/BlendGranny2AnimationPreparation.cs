// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Prepares native Granny 2 candidate keys for Blender's independent matrix-channel destination.</summary>
/// <remarks>The shared sampler owns native interpretation. Blender owns duration selection and native
/// matrix-curve evaluation. Neither sampled matrices nor destination-only bounds establish source fidelity.
/// Work is shared sampling plus O(K) destination preparation; owned storage is O(K), K at most 65,536.</remarks>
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
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        if (retainedBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes - DestinationReservation)
            throw new NotSupportedException("Retained buffers leave no working allowance for native Blender matrix curves.");
        if (curve.SourceAnimation is not { } clip || curve.MatrixTrack is not { Granny2Srt: not null } track ||
            curve.SourceDomain != "matrix-tracks" || curve.SourceTrack < 0 || curve.SourceTrack >= clip.MatrixTracks.Count ||
            !ReferenceEquals(clip.MatrixTracks[curve.SourceTrack], track) || curve.Node != track.NodeIndex ||
            curve.Property != "LocalMatrix" || curve.Width != 16 || curve.ComponentOffset != 0 ||
            !ReferenceEquals(curve.ClipClock, clip.Clock) || !ReferenceEquals(curve.TrackClock, track.Clock))
            throw new ArgumentException("Native Blender candidates require the unchanged original matrix-channel context.", nameof(curve));

        var samples = SceneGranny2AnimationSampling.Prepare(clip, track, () => Duration(curve, clip, cancellationToken),
            additionalOutputTimes, retainedBytes + DestinationReservation, chargeWork, cancellationToken);
        chargeWork?.Invoke(samples.Times.Count);
        cancellationToken.ThrowIfCancellationRequested();
        var destination = BlendMatrixDestinationCertificate.Prepare(samples.Times, samples.Values,
            SceneInterpolation.Linear, null, cancellationToken, samples.PlaybackDurationSeconds);
        cancellationToken.ThrowIfCancellationRequested();
        return new BlendGranny2AnimationCandidate(samples, destination);
    }

    /// <summary>Retains Blender's playback policy and rejects a stale or out-of-range view before allocating sample keys.</summary>
    /// <param name="curve">The exact enumerated playback context.</param><param name="clip">Original source owner.</param>
    /// <param name="token">Cancels shared window derivation.</param><returns>The exact admitted Float32 endpoint.</returns>
    private static float Duration(BlendAnimationCurve curve, SceneAnimation clip, CancellationToken token)
    {
        if (clip.DurationSeconds is null && BlendAnimationClockCurves.HasClock(clip) &&
            SceneClockConversion.PlaybackWindowFailure(SceneClockConversion.PlaybackWindow(clip, token)) is { } failure)
            throw new NotSupportedException(failure);
        var duration = BlendAnimationAdmission.Duration(clip, token);
        if (!float.IsFinite(duration) || BitConverter.SingleToInt32Bits(duration) < 0 ||
            duration > BlendAnimationAdmission.MaximumDurationSeconds)
            throw new NotSupportedException("Native Blender candidate playback exceeds its finite scene timeline.");
        if (BitConverter.SingleToInt32Bits(duration) != BitConverter.SingleToInt32Bits(curve.PlaybackDurationSeconds))
            throw new ArgumentException("The native Blender curve has a stale playback extent.", nameof(curve));
        return duration;
    }
}
