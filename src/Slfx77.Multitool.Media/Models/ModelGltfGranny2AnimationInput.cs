// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares native Granny 2 samples as candidate matrix chords for the existing affine factorizer.</summary>
/// <remarks>
///     Exact nested clocks and native flag dispatch determine the stored keys. Sampling does not establish
///     source interpolation error, complete interior arithmetic definedness, or native parent-composition equivalence.
///     Final synchronized source-world and written-geometry comparison remains required before publication.
/// </remarks>
internal static class ModelGltfGranny2AnimationInput
{
    /// <summary>Seeds every native selector-window endpoint and adds caller-requested output-time refinement keys.</summary>
    /// <param name="clip">The unchanged original clip containing the exact track reference.</param>
    /// <param name="track">A raw Granny 2 matrix track; original controls and clock remain unchanged.</param>
    /// <param name="additionalOutputTimes">
    ///     Optional unordered refinement times; duplicates are coalesced without shifting
    ///     keys.
    /// </param>
    /// <param name="token">Cancels preflight, clock partitioning, each insertion and sample, and final publication.</param>
    /// <returns>Privately owned LINEAR candidate chords without any source-conversion error claim.</returns>
    /// <exception cref="ArgumentNullException">The clip or track is null.</exception>
    /// <exception cref="ArgumentException">The track is not the exact raw source retained by the clip.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A refinement time is nonfinite, sign-bit-set, or outside the full output
    ///     window.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The complete window, reached source domain, or bounded work/storage is
    ///     unsupported.
    /// </exception>
    /// <exception cref="ArithmeticException">An actually sampled native frame or matrix is not finite.</exception>
    /// <exception cref="OperationCanceledException">No candidate is returned after cancellation.</exception>
    /// <remarks>
    ///     The existing authored-duration/clock-window policy is retained. Both sides of adjacent Float32
    ///     selector changes are kept; no source hold or shorter clip is invented. At most 65,536 partition windows,
    ///     refinement visits and unique keys are admitted within the existing 128 MiB allowance. For C clip channels,
    ///     W windows, K keys and N source controls, work is O(C + W log N + K log K + K log N), including the partition's
    ///     fixed Float32 boundary searches; owned scratch is O(C + W + K). Caller collections must remain stable during the
    ///     call.
    /// </remarks>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        IReadOnlyList<float>? additionalOutputTimes, CancellationToken token)
    {
        return Prepare(clip, track, additionalOutputTimes, 0, null, token);
    }

    /// <summary>
    ///     Prepares candidate samples beside existing plan buffers and charges actual visits to persistent caller
    ///     accounting.
    /// </summary>
    /// <param name="clip">Original clip owner.</param>
    /// <param name="track">Exact original raw source track.</param>
    /// <param name="additionalOutputTimes">Optional requested output keys.</param>
    /// <param name="token">Cancels all stages.</param>
    /// <param name="retainedBytes">Other live plan buffers counted against the same working allowance.</param>
    /// <param name="chargeWork">Optional persistent accounting for channel blocks, source cells, key insertions and samples.</param>
    /// <returns>Owned native candidate chords; charges survive failed or canceled preparation.</returns>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        IReadOnlyList<float>? additionalOutputTimes, long retainedBytes, Action<int>? chargeWork,
        CancellationToken token)
    {
        var samples = SceneGranny2AnimationSampling.Prepare(clip, track,
            () => (float)ModelGltfGrannySrtInput.Window(clip, token).Seconds,
            additionalOutputTimes, retainedBytes, chargeWork, token);
        return new ModelGltfAnimatedAffineInput(samples, token);
    }

    /// <summary>Uses samples from the same original clip to rebuild chords when refinement adds output times.</summary>
    /// <param name="clip">Original clip whose clock supplied the key times.</param>
    /// <param name="track">Original track owning the native controls and inner clock.</param>
    /// <param name="prior">Input of the preceding factorization.</param>
    /// <param name="mergedKeys">Owned sorted union from the refinement key collector, compacted in place.</param>
    /// <param name="retainedBytes">All live factor and key storage, including the preceding input.</param>
    /// <param name="chargeWork">Charges actual key visits and source sampling for this export.</param>
    /// <param name="token">Cancels scanning and sampling.</param>
    internal static ModelGltfAnimatedAffineInput Refine(SceneAnimation clip, SceneMatrixTrack track,
        ModelGltfAnimatedAffineInput prior, float[] mergedKeys, long retainedBytes, Action<int>? chargeWork,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (prior.NativeSamples is not { } samples || !ReferenceEquals(samples.Clip, clip) ||
            !ReferenceEquals(samples.Track, track))
        {
            return Prepare(clip, track, mergedKeys, retainedBytes, chargeWork, token);
        }

        var added = 0;
        var original = 0;
        foreach (var seconds in mergedKeys)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            if (original < samples.Times.Count && seconds.Equals(samples.Times[original]))
            {
                original++;
                continue;
            }

            mergedKeys[added++] = seconds;
        }

        // FactorBytes already includes this owner's buffers. Core reserves them again during refinement.
        var refined = SceneGranny2AnimationSampling.Refine(samples, new ArraySegment<float>(mergedKeys, 0, added),
            checked(retainedBytes - samples.RetainedBytes), chargeWork, token);
        return ReferenceEquals(refined, samples) ? prior : new ModelGltfAnimatedAffineInput(refined, token);
    }
}
