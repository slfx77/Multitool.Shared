// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Prepares bounded native Granny 2 matrix samples without claiming source interpolation or output fidelity.</summary>
/// <remarks>
///     Exact nested clocks and native component dispatch determine stored keys. Sampling does not establish
///     interpolation error, complete interior arithmetic definedness or equivalence under native parent composition.
///     The writer chooses its complete playback extent and must independently qualify any emitted approximation.
/// </remarks>
public static class SceneGranny2AnimationSampling
{
    /// <summary>The maximum partition windows, requested refinement visits and distinct stored keys in one preparation.</summary>
    public const int MaximumKeys = 65_536;

    /// <summary>The maximum combined retained source, caller reservation and candidate working storage.</summary>
    public const long MaximumWorkingBytes = 128L * 1024 * 1024;

    /// <summary>The maximum clip channel visits admitted before shared playback preparation.</summary>
    public const int MaximumWindowChannels = 1_048_576;

    /// <summary>Seeds native selector endpoints and caller refinement instants inside an explicit complete playback window.</summary>
    /// <param name="clip">The unchanged original clip, whose clock is applied before the track clock.</param>
    /// <param name="track">The exact raw Granny 2 matrix track retained by the clip.</param>
    /// <param name="playbackDurationSeconds">The writer-selected finite nonnegative output end; negative zero is not admitted.</param>
    /// <param name="additionalOutputTimes">
    ///     Optional unordered additional output seconds; duplicate visits are charged and
    ///     coalesced.
    /// </param>
    /// <param name="retainedBytes">Other live caller buffers sharing the working allowance throughout sampling.</param>
    /// <param name="chargeWork">
    ///     Optional persistent accounting for admitted channel blocks, native cells, insertions and
    ///     samples.
    /// </param>
    /// <param name="cancellationToken">Cancels validation, partitioning, sampling and atomic result publication.</param>
    /// <returns>Owned row-major samples retaining the exact original clip, track and explicit playback duration.</returns>
    /// <exception cref="ArgumentNullException">The clip or track is null.</exception>
    /// <exception cref="ArgumentException">The track is not the exact valid raw source retained by the clip.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The retained reservation is negative or a requested refinement is
    ///     invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The output extent, reached native domain or bounded work/storage is
    ///     unsupported.
    /// </exception>
    /// <exception cref="ArithmeticException">An actually sampled native frame or matrix cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">No partial samples are returned after cancellation.</exception>
    /// <remarks>
    ///     This operation does not infer duration, shorten the requested window or add source holds. Both sides
    ///     of adjacent Float32 selector changes are kept. For C channels, W native cells, K keys and N source controls,
    ///     work is O(C + W log N + K log K + K log N), with fixed Float32 boundary searches; owned scratch is O(C + W + K).
    ///     Caller collections must remain stable during the call. Callback exceptions propagate and delivered work charges
    ///     survive failure.
    /// </remarks>
    public static SceneGranny2AnimationSamples Prepare(SceneAnimation clip, SceneMatrixTrack track,
        float playbackDurationSeconds, IReadOnlyList<float>? additionalOutputTimes = null, long retainedBytes = 0,
        Action<int>? chargeWork = null, CancellationToken cancellationToken = default)
    {
        return Prepare(clip, track, () => playbackDurationSeconds, additionalOutputTimes, retainedBytes, chargeWork,
            cancellationToken);
    }

    /// <summary>Defers writer extent selection until bounded input admission, preserving charges if writer selection fails.</summary>
    /// <param name="clip">The unchanged original clip.</param>
    /// <param name="track">Its exact raw Granny 2 matrix track.</param>
    /// <param name="playbackDurationSeconds">
    ///     Writer callback returning the complete output end; invoked once after admission
    ///     and cancellation checks.
    /// </param>
    /// <param name="additionalOutputTimes">Optional requested output keys, all checked against the chosen complete extent.</param>
    /// <param name="retainedBytes">Other live caller buffers charged against the same working allowance.</param>
    /// <param name="chargeWork">Optional persistent accounting; delivered charges are not rolled back on failure.</param>
    /// <param name="cancellationToken">Cancels validation, writer callback admission, native sampling and result publication.</param>
    /// <returns>Complete privately owned samples without a source approximation claim.</returns>
    /// <exception cref="ArgumentNullException">The clip, track or duration callback is null.</exception>
    /// <exception cref="ArgumentException">The track is not the exact valid raw source retained by the clip.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The retained reservation is negative or a requested refinement is
    ///     invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The chosen extent, reached native domain or bounded work/storage is
    ///     unsupported.
    /// </exception>
    /// <exception cref="ArithmeticException">An actually sampled native frame or matrix cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">No partial samples are returned after cancellation.</exception>
    /// <remarks>
    ///     The duration callback is never invoked when input preflight fails or detects cancellation, is not retained, and its
    ///     exceptions
    ///     propagate unchanged. It selects writer policy only; Core applies the original clocks within that explicit extent.
    /// </remarks>
    public static SceneGranny2AnimationSamples Prepare(SceneAnimation clip, SceneMatrixTrack track,
        Func<float> playbackDurationSeconds, IReadOnlyList<float>? additionalOutputTimes = null, long retainedBytes = 0,
        Action<int>? chargeWork = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentNullException.ThrowIfNull(playbackDurationSeconds);
        var source = track.Granny2Srt;
        if (source is null || track.Interpolation != SceneMatrixInterpolation.Granny2Srt || track.NodeIndex < 0)
        {
            throw new ArgumentException("Candidate sampling requires a raw Granny 2 matrix track.", nameof(track));
        }

        var fixedBytes = Preflight(clip, track, additionalOutputTimes?.Count ?? 0, retainedBytes, chargeWork, false,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var stop = playbackDurationSeconds();
        if (!float.IsFinite(stop) || BitConverter.SingleToInt32Bits(stop) < 0)
        {
            throw new NotSupportedException(
                "The complete Granny 2 output window is not a nonnegative Float32 interval.");
        }

        var keys = new SortedSet<float>();
        if (additionalOutputTimes is not null)
        {
            for (var index = 0; index < additionalOutputTimes.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var seconds = additionalOutputTimes[index];
                if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 || seconds > stop)
                {
                    throw new ArgumentOutOfRangeException(nameof(additionalOutputTimes),
                        "Refinement keys must lie inside the complete nonnegative output window.");
                }

                Add(keys, seconds, fixedBytes, 0, chargeWork, cancellationToken);
            }
        }

        IReadOnlyList<SceneGranny2SourceWindow> windows;
        var workRejected = false;
        var windowCount = 0;
        Action<int> partitionCharge = count =>
        {
            CheckBudget(fixedBytes, checked(windowCount + count), keys.Count);
            try
            {
                chargeWork?.Invoke(count);
            }
            catch (ArgumentOutOfRangeException)
            {
                workRejected = true;
                throw;
            }

            cancellationToken.ThrowIfCancellationRequested();
            windowCount = checked(windowCount + count);
        };
        try
        {
            windows = SceneGranny2SourceWindows.Partition(source, clip.Clock, track.Clock, 0, stop,
                MaximumKeys, partitionCharge, cancellationToken);
        }
        catch (ArgumentOutOfRangeException error) when (!workRejected)
        {
            throw new NotSupportedException(
                "The complete output window reaches outside a native Granny 2 source domain; candidate sampling cannot shorten or hold the clip.",
                error);
        }

        foreach (var window in windows)
        {
            Add(keys, window.OutputStartSeconds, fixedBytes, windows.Count, chargeWork, cancellationToken);
            Add(keys, window.OutputStopSeconds, fixedBytes, windows.Count, chargeWork, cancellationToken);
        }

        var times = new float[keys.Count];
        var values = new float[checked(keys.Count * 16)];
        var key = 0;
        foreach (var seconds in keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            cancellationToken.ThrowIfCancellationRequested();
            var mapped = SceneClockSampling.Map(clip.Clock, track.Clock, seconds);
            var matrix = source.SampleFrame(mapped, cancellationToken)
                .ComposeWorld(Matrix4x4.Identity, cancellationToken);
            times[key] = seconds;
            for (var lane = 0; lane < 16; lane++)
            {
                values[key * 16 + lane] = matrix[lane / 4, lane % 4];
            }

            key++;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneGranny2AnimationSamples(clip, track, stop, times, values);
    }

    /// <summary>Adds native sample instants to an already admitted complete source window without resampling retained keys.</summary>
    /// <param name="previous">The immutable successful sample owner, including exact original clip, track, clocks and extent.</param>
    /// <param name="additionalOutputTimes">
    ///     Unordered requested output seconds; every request is validated and charged,
    ///     including duplicates.
    /// </param>
    /// <param name="retainedBytes">
    ///     Other live caller buffers; this method separately reserves the previous sample owner's
    ///     storage.
    /// </param>
    /// <param name="chargeWork">Persistent accounting for source admission, requested-key searches, copies and new samples.</param>
    /// <param name="cancellationToken">Cancels validation, copying, native evaluation and atomic result publication.</param>
    /// <returns>The previous owner when no key is new, or immutable samples retaining every original time and matrix bit.</returns>
    /// <remarks>
    ///     The successful previous owner already admits the unchanged complete native selector domain. Refinement
    ///     reuses that domain admission, not a source-fidelity claim. New instants execute the original nested clocks and
    ///     native sampler; complete unsampled source, hierarchy and geometry qualification remains the caller's obligation.
    ///     Caller collections must remain stable during the call. Failed or canceled work never mutates the previous owner.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The previous owner or requested collection is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Retained storage or a requested output instant is invalid.</exception>
    /// <exception cref="NotSupportedException">The unchanged key or working-storage allowance is exhausted.</exception>
    /// <exception cref="ArithmeticException">A newly sampled native frame or matrix cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">No replacement samples are published after cancellation.</exception>
    public static SceneGranny2AnimationSamples Refine(SceneGranny2AnimationSamples previous,
        IReadOnlyList<float> additionalOutputTimes, long retainedBytes = 0, Action<int>? chargeWork = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(additionalOutputTimes);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        var previousBytes = previous.RetainedBytes;
        if (retainedBytes > MaximumWorkingBytes - previousBytes)
        {
            throw SceneBoundResourceFailure.Create("Retained samples exceed the candidate working-memory allowance.");
        }

        var fixedBytes = Preflight(previous.Clip, previous.Track, additionalOutputTimes.Count,
            retainedBytes + previousBytes, chargeWork, true, cancellationToken);
        var additions = RefinementKeys(previous, additionalOutputTimes, fixedBytes, chargeWork, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return additions.Count == 0
            ? previous
            : MergeRefinement(previous, additions, fixedBytes, chargeWork, cancellationToken);
    }

    /// <summary>Validates all requests and retains only new exact stored instants within the unchanged complete extent.</summary>
    /// <param name="previous">The immutable admitted original sample domain.</param>
    /// <param name="additionalOutputTimes">Every requested key visit.</param>
    /// <param name="fixedBytes">Other caller, source and previous sample storage.</param>
    /// <param name="chargeWork">Persistent work callback.</param>
    /// <param name="token">Cancels each admission and membership query.</param>
    /// <returns>The privately owned sorted new keys.</returns>
    private static SortedSet<float> RefinementKeys(SceneGranny2AnimationSamples previous,
        IReadOnlyList<float> additionalOutputTimes, long fixedBytes, Action<int>? chargeWork, CancellationToken token)
    {
        var additions = new SortedSet<float>();
        foreach (var seconds in additionalOutputTimes)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 ||
                seconds > previous.PlaybackDurationSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(additionalOutputTimes),
                    "Refinement keys must lie inside the complete nonnegative output window.");
            }

            if (ContainsSample(previous.Times, seconds, chargeWork, token) || additions.Contains(seconds))
            {
                continue;
            }

            var count = checked(previous.Times.Count + additions.Count + 1);
            if (count > MaximumKeys)
            {
                throw SceneBoundResourceFailure.Create(
                    "Granny 2 candidate sampling exceeds 65,536 distinct output keys.");
            }

            CheckBudget(fixedBytes, 0, count, true);
            additions.Add(seconds);
        }

        return additions;
    }

    /// <summary>Charges each comparison while matching exact admitted nonnegative Float32 sample keys.</summary>
    /// <param name="times">Sorted immutable prior times.</param>
    /// <param name="seconds">One validated requested key.</param>
    /// <param name="chargeWork">Persistent work callback.</param>
    /// <param name="token">Cancels each search comparison.</param>
    /// <returns>True only when the exact stored key already exists.</returns>
    private static bool ContainsSample(IReadOnlyList<float> times, float seconds, Action<int>? chargeWork,
        CancellationToken token)
    {
        var first = 0;
        var last = times.Count - 1;
        while (first <= last)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            var middle = first + (last - first) / 2;
#pragma warning disable S1244 // All admitted keys exclude negative zero; exact stored Float32 identity determines reuse.
            if (times[middle].Equals(seconds))
            {
                return true;
            }
#pragma warning restore S1244
            if (times[middle] < seconds)
            {
                first = middle + 1;
            }
            else
            {
                last = middle - 1;
            }
        }

        return false;
    }

    /// <summary>Copies retained native bits and evaluates only new keys into privately owned replacement buffers.</summary>
    /// <param name="previous">The immutable prior original samples.</param>
    /// <param name="additions">Sorted unique previously absent times.</param>
    /// <param name="fixedBytes">Other live buffers, including previous samples.</param>
    /// <param name="chargeWork">Persistent work callback.</param>
    /// <param name="token">Cancels copying, new execution and final publication.</param>
    /// <returns>Complete replacement samples.</returns>
    private static SceneGranny2AnimationSamples MergeRefinement(SceneGranny2AnimationSamples previous,
        SortedSet<float> additions, long fixedBytes, Action<int>? chargeWork, CancellationToken token)
    {
        var count = checked(previous.Times.Count + additions.Count);
        CheckBudget(fixedBytes, 0, count, true);
        token.ThrowIfCancellationRequested();
        var times = new float[count];
        var values = new float[checked(count * 16)];
        using var iterator = additions.GetEnumerator();
        var hasAddition = iterator.MoveNext();
        var oldKey = 0;
        for (var key = 0; key < count; key++)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!hasAddition || (oldKey < previous.Times.Count && previous.Times[oldKey] < iterator.Current))
            {
                times[key] = previous.Times[oldKey];
                for (var lane = 0; lane < 16; lane++)
                {
                    values[key * 16 + lane] = previous.Values[oldKey * 16 + lane];
                }

                oldKey++;
            }
            else
            {
                times[key] = iterator.Current;
                var mapped = SceneClockSampling.Map(previous.Clip.Clock, previous.Track.Clock, iterator.Current);
                var matrix = previous.Track.Granny2Srt!.SampleFrame(mapped, token)
                    .ComposeWorld(Matrix4x4.Identity, token);
                for (var lane = 0; lane < 16; lane++)
                {
                    values[key * 16 + lane] = matrix[lane / 4, lane % 4];
                }

                hasAddition = iterator.MoveNext();
            }
        }

        token.ThrowIfCancellationRequested();
        return new SceneGranny2AnimationSamples(previous.Clip, previous.Track, previous.PlaybackDurationSeconds, times,
            values);
    }

    /// <summary>Admits fixed storage and the minimum result before traversing clip channels or allocating seeds.</summary>
    /// <param name="clip">The original clip supplying the shared playback window.</param>
    /// <param name="track">The exact retained raw source track.</param>
    /// <param name="refinements">Number of caller key visits, including duplicates.</param>
    /// <param name="retainedBytes">Other live plan buffers retained throughout sampling.</param>
    /// <param name="chargeWork">Persistent accounting before proportional channel work.</param>
    /// <param name="markResource">
    ///     Marks resource refusals for incremental callers without changing original preparation
    ///     failures.
    /// </param>
    /// <param name="token">Cancels each bounded track-identity check.</param>
    /// <returns>
    ///     Retained caller/source/channel storage; growing cells and sample keys are admitted separately before
    ///     allocation.
    /// </returns>
    private static long Preflight(SceneAnimation clip, SceneMatrixTrack track, int refinements, long retainedBytes,
        Action<int>? chargeWork, bool markResource, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        if (retainedBytes > MaximumWorkingBytes)
        {
            throw ResourceFailure("Retained animation buffers exceed the candidate working allowance.", markResource);
        }

        var channels = (long)clip.TransformTracks.Count + clip.EulerRotationTracks.Count + clip.MorphTracks.Count +
                       clip.MorphTargetTracks.Count + clip.PropertyTracks.Count + clip.MatrixTracks.Count;
        if (channels > MaximumWindowChannels || refinements > MaximumKeys)
        {
            throw ResourceFailure("Granny 2 candidate sampling exceeds its channel or refinement visit budget.",
                markResource);
        }

        var source = track.Granny2Srt!;
        var bytes = checked(retainedBytes + 64 * 1024L + channels * 32 + Bytes(source.Translation) +
                            Bytes(source.Rotation));
        foreach (var row in source.ScaleRows)
        {
            bytes = checked(bytes + Bytes(row));
        }

        CheckBudget(bytes, 1, 1, markResource);
        chargeWork?.Invoke(checked((int)channels));
        token.ThrowIfCancellationRequested();
        foreach (var candidate in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ReferenceEquals(candidate, track))
            {
                return bytes;
            }
        }

        throw new ArgumentException("The clip must retain the exact candidate source track.", nameof(track));
    }

    /// <summary>Charges complete immutable source controls, including knots outside the output window.</summary>
    /// <param name="curve">An original channel or null for an absent component.</param>
    /// <returns>Conservative retained scalar and fixed curve-owner storage.</returns>
    private static long Bytes(SceneGrannyCurve? curve)
    {
        return curve is null
            ? 0
            : checked(256L + sizeof(float) * ((long)curve.Times.Count + curve.ControlPoints.Count));
    }

    /// <summary>Admits actual live cell and key growth before the associated allocation.</summary>
    /// <param name="fixedBytes">Already admitted retained caller, channel and original source storage.</param>
    /// <param name="windows">
    ///     Cells including the pending append; 128 bytes each covers objects and overlapping list
    ///     capacities.
    /// </param>
    /// <param name="keys">
    ///     Distinct keys including a pending insertion; 512 bytes each covers tree nodes, samples and consumer
    ///     chord copies/segments.
    /// </param>
    /// <param name="markResource">Whether incremental ownership requires an explicit resource-failure marker.</param>
    /// <exception cref="NotSupportedException">Combined storage exceeds the unchanged 128 MiB working allowance.</exception>
    private static void CheckBudget(long fixedBytes, int windows, int keys, bool markResource = false)
    {
        if (checked(fixedBytes + windows * 128L + keys * 512L) > MaximumWorkingBytes)
        {
            throw ResourceFailure("Granny 2 candidate sampling exceeds the existing 128 MiB working allowance.",
                markResource);
        }
    }

    /// <summary>Preserves original preparation exception semantics while explicitly marking incremental resource refusal.</summary>
    /// <param name="message">The existing resource diagnostic.</param>
    /// <param name="markResource">Whether to attach the resource marker.</param>
    /// <returns>The unchanged unsupported-operation type with the requested resource identity.</returns>
    private static NotSupportedException ResourceFailure(string message, bool markResource)
    {
        return markResource ? SceneBoundResourceFailure.Create(message) : new NotSupportedException(message);
    }

    /// <summary>Adds an exact output instant without permitting a partially truncated candidate key domain.</summary>
    /// <param name="keys">The privately owned ordered union.</param>
    /// <param name="seconds">A validated stored Float32 output instant.</param>
    /// <param name="fixedBytes">Admitted original/caller storage retained throughout this preparation.</param>
    /// <param name="windows">Already allocated source partition cells.</param>
    /// <param name="chargeWork">Persistent accounting for each attempted insertion, including duplicate visits.</param>
    /// <param name="token">Cancels before each bounded insertion.</param>
    private static void Add(SortedSet<float> keys, float seconds, long fixedBytes, int windows,
        Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var exists = keys.Contains(seconds);
        if (keys.Count == MaximumKeys && !exists)
        {
            throw new NotSupportedException("Granny 2 candidate sampling exceeds 65,536 distinct output keys.");
        }

        CheckBudget(fixedBytes, windows, checked(keys.Count + (exists ? 0 : 1)));
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
        keys.Add(seconds);
    }
}
