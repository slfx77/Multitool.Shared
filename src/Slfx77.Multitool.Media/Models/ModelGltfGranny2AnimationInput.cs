// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Prepares native Granny 2 samples as candidate matrix chords for the existing affine factorizer.</summary>
/// <remarks>Exact nested clocks and native flag dispatch determine the stored keys. Sampling does not establish
/// source interpolation error, complete interior arithmetic definedness, or native parent-composition equivalence.
/// Final synchronized source-world and written-geometry comparison remains required before publication.</remarks>
internal static class ModelGltfGranny2AnimationInput
{
    private const int MaximumWindowChannels = 1_048_576;

    /// <summary>Seeds every native selector-window endpoint and adds caller-requested output-time refinement keys.</summary>
    /// <param name="clip">The unchanged original clip containing the exact track reference.</param>
    /// <param name="track">A raw Granny 2 matrix track; original controls and clock remain unchanged.</param>
    /// <param name="additionalOutputTimes">Optional unordered refinement times; duplicates are coalesced without shifting keys.</param>
    /// <param name="token">Cancels preflight, clock partitioning, each insertion and sample, and final publication.</param>
    /// <returns>Privately owned LINEAR candidate chords without any source-conversion error claim.</returns>
    /// <exception cref="ArgumentNullException">The clip or track is null.</exception>
    /// <exception cref="ArgumentException">The track is not the exact raw source retained by the clip.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A refinement time is nonfinite, sign-bit-set, or outside the full output window.</exception>
    /// <exception cref="NotSupportedException">The complete window, reached source domain, or bounded work/storage is unsupported.</exception>
    /// <exception cref="ArithmeticException">An actually sampled native frame or matrix is not finite.</exception>
    /// <exception cref="OperationCanceledException">No candidate is returned after cancellation.</exception>
    /// <remarks>The existing authored-duration/clock-window policy is retained. Both sides of adjacent Float32
    /// selector changes are kept; no source hold or shorter clip is invented. At most 65,536 partition windows,
    /// refinement visits and unique keys are admitted within the existing 128 MiB allowance. For C clip channels,
    /// W windows, K keys and N source controls, work is O(C + W log N + K log K + K log N), including the partition's
    /// fixed Float32 boundary searches; owned scratch is O(C + W + K). Caller collections must remain stable during the call.</remarks>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        IReadOnlyList<float>? additionalOutputTimes, CancellationToken token)
        => Prepare(clip, track, additionalOutputTimes, token, 0, null);

    /// <summary>Prepares candidate samples beside existing plan buffers and charges actual visits to persistent caller accounting.</summary>
    /// <param name="clip">Original clip owner.</param><param name="track">Exact original raw source track.</param>
    /// <param name="additionalOutputTimes">Optional requested output keys.</param><param name="token">Cancels all stages.</param>
    /// <param name="retainedBytes">Other live plan buffers counted against the same working allowance.</param>
    /// <param name="chargeWork">Optional persistent accounting for channel blocks, source cells, key insertions and samples.</param>
    /// <returns>Owned native candidate chords; charges survive failed or canceled preparation.</returns>
    internal static ModelGltfAnimatedAffineInput Prepare(SceneAnimation clip, SceneMatrixTrack track,
        IReadOnlyList<float>? additionalOutputTimes, CancellationToken token, long retainedBytes, Action<int>? chargeWork)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        var source = track.Granny2Srt;
        if (source is null || track.Interpolation != SceneMatrixInterpolation.Granny2Srt || track.NodeIndex < 0)
            throw new ArgumentException("Candidate sampling requires a raw Granny 2 matrix track.", nameof(track));
        Preflight(clip, track, additionalOutputTimes?.Count ?? 0, retainedBytes, chargeWork, token);
        var stop = (float)ModelGltfGrannySrtInput.Window(clip, token).Seconds;
        if (!float.IsFinite(stop) || BitConverter.SingleToInt32Bits(stop) < 0)
            throw new NotSupportedException("The complete Granny 2 output window is not a nonnegative Float32 interval.");
        var keys = new SortedSet<float>();
        if (additionalOutputTimes is not null)
        {
            for (var index = 0; index < additionalOutputTimes.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                var seconds = additionalOutputTimes[index];
                if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 || seconds > stop)
                    throw new ArgumentOutOfRangeException(nameof(additionalOutputTimes),
                        "Refinement keys must lie inside the complete nonnegative output window.");
                Add(keys, seconds, chargeWork, token);
            }
        }

        IReadOnlyList<SceneGranny2SourceWindow> windows;
        var workRejected = false;
        Action<int>? partitionCharge = chargeWork is null ? null : count =>
        {
            try { chargeWork(count); }
            catch (ArgumentOutOfRangeException) { workRejected = true; throw; }
        };
        try
        {
            windows = SceneGranny2SourceWindows.Partition(source, clip.Clock, track.Clock, 0, stop,
                ModelGltfAnimatedAffineConversion.MaximumKeys, partitionCharge, token);
        }
        catch (ArgumentOutOfRangeException error) when (!workRejected)
        {
            throw new NotSupportedException("The complete output window reaches outside a native Granny 2 source domain; candidate sampling cannot shorten or hold the clip.", error);
        }
        foreach (var window in windows)
        {
            Add(keys, window.OutputStartSeconds, chargeWork, token);
            Add(keys, window.OutputStopSeconds, chargeWork, token);
        }

        var times = new float[keys.Count];
        var values = new float[checked(keys.Count * 16)];
        var key = 0;
        foreach (var seconds in keys)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            var mapped = SceneClockSampling.Map(clip.Clock, track.Clock, seconds);
            var matrix = source.SampleFrame(mapped, token).ComposeWorld(Matrix4x4.Identity, token);
            times[key] = seconds;
            for (var lane = 0; lane < 16; lane++) values[key * 16 + lane] = matrix[lane / 4, lane % 4];
            key++;
        }
        token.ThrowIfCancellationRequested();
        return new ModelGltfAnimatedAffineInput(track, times, values, token);
    }

    /// <summary>Checks all visit and conservative live-storage budgets before traversing clip channels or allocating seeds.</summary>
    /// <param name="clip">The original clip supplying the shared playback window.</param>
    /// <param name="track">The exact retained raw source track.</param>
    /// <param name="refinements">Number of caller key visits, including duplicates.</param>
    /// <param name="retainedBytes">Other live plan buffers retained throughout sampling.</param>
    /// <param name="chargeWork">Persistent accounting before proportional channel work.</param>
    /// <param name="token">Cancels each bounded track-identity check.</param>
    private static void Preflight(SceneAnimation clip, SceneMatrixTrack track, int refinements, long retainedBytes,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        if (retainedBytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
            throw new NotSupportedException("Retained animation buffers exceed the candidate working allowance.");
        var channels = (long)clip.TransformTracks.Count + clip.EulerRotationTracks.Count + clip.MorphTracks.Count +
            clip.MorphTargetTracks.Count + clip.PropertyTracks.Count + clip.MatrixTracks.Count;
        if (channels > MaximumWindowChannels || refinements > ModelGltfAnimatedAffineConversion.MaximumKeys)
            throw new NotSupportedException("Granny 2 candidate sampling exceeds its channel or refinement visit budget.");
        var source = track.Granny2Srt!;
        var bytes = checked(retainedBytes + 64 * 1024L + channels * 32 + Bytes(source.Translation) + Bytes(source.Rotation));
        foreach (var row in source.ScaleRows) bytes = checked(bytes + Bytes(row));
        // Reserve full partition capacity, sorted-set nodes, sampled buffers and constructor-owned copies/segments.
        bytes = checked(bytes + ModelGltfAnimatedAffineConversion.MaximumKeys * 640L);
        if (bytes > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
            throw new NotSupportedException("Granny 2 candidate sampling exceeds the existing 128 MiB working allowance.");
        chargeWork?.Invoke(checked((int)channels));
        token.ThrowIfCancellationRequested();
        foreach (var candidate in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ReferenceEquals(candidate, track)) return;
        }
        throw new ArgumentException("The clip must retain the exact candidate source track.", nameof(track));
    }

    /// <summary>Charges complete immutable source controls, including knots outside the output window.</summary>
    /// <param name="curve">An original channel or null for an absent component.</param>
    /// <returns>Conservative retained scalar and fixed curve-owner storage.</returns>
    private static long Bytes(SceneGrannyCurve? curve) => curve is null ? 0 :
        checked(256L + sizeof(float) * ((long)curve.Times.Count + curve.ControlPoints.Count));

    /// <summary>Adds an exact output instant without permitting a partially truncated candidate key domain.</summary>
    /// <param name="keys">The privately owned ordered union.</param>
    /// <param name="seconds">A validated stored Float32 output instant.</param>
    /// <param name="chargeWork">Persistent accounting for each attempted insertion, including duplicate visits.</param>
    /// <param name="token">Cancels before each bounded insertion.</param>
    private static void Add(SortedSet<float> keys, float seconds, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (keys.Count == ModelGltfAnimatedAffineConversion.MaximumKeys && !keys.Contains(seconds))
            throw new NotSupportedException("Granny 2 candidate sampling exceeds 65,536 distinct output keys.");
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        keys.Add(seconds);
    }
}
