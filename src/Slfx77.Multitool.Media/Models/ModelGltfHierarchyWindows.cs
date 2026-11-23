// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Partitions proof domains without resampling, copying animation keys or changing clocks.</summary>
internal static class ModelGltfHierarchyWindows
{
    /// <summary>Refines a failed closed domain while preserving synchronized Float32 playback times across the full hierarchy.</summary>
    /// <param name="window">The unchanged inclusive playback-time domain whose complete proof failed.</param>
    /// <param name="left">The earlier closed child domain, or the first singleton for adjacent stored times.</param>
    /// <param name="right">The later closed child domain, or the last singleton for adjacent stored times.</param>
    /// <returns>False for invalid or singleton domains; their failed proof remains terminal.</returns>
    /// <remarks>
    ///     Adjacent Float32 endpoints have no other admitted playback time. Their separate complete
    ///     hierarchy and geometry proofs retain endpoint correlation that a local component hull loses.
    ///     The caller must charge and admit both children independently; this does not insert animation keys,
    ///     alter source clocks, or qualify arbitrary real-valued destination playback times.
    ///     The partition decision uses constant time and auxiliary storage.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact Float32 adjacency is the proof premise. A tolerance could skip unproved interior playback times.")]
    internal static bool TryRefine((float First, float Last) window,
        out (float First, float Last) left, out (float First, float Last) right)
    {
        left = right = default;
        if (TrySplit(window, out var middle))
        {
            left = (window.First, middle);
            right = (middle, window.Last);
            return true;
        }

        if (!float.IsFinite(window.First) || !float.IsFinite(window.Last) ||
            !(window.First < window.Last) || !MathF.BitIncrement(window.First).Equals(window.Last))
        {
            return false;
        }

        left = (window.First, window.First);
        right = (window.Last, window.Last);
        return true;
    }

    /// <summary>Finds a finite interior Float32 boundary for two closed, gap-free proof intervals.</summary>
    /// <param name="window">The inclusive playback-time domain to narrow without changing any emitted channel.</param>
    /// <param name="middle">The shared child endpoint when a strict interior stored time exists; otherwise zero.</param>
    /// <returns>False for invalid, singleton or adjacent-Float32 endpoints; adjacent domains require separate point proofs.</returns>
    /// <remarks>
    ///     Binary64 addition avoids overflow for all finite Float32 endpoints. Each successful split
    ///     strictly reduces its stored endpoint interval, so depth-first traversal has bounded auxiliary storage.
    /// </remarks>
    internal static bool TrySplit((float First, float Last) window, out float middle)
    {
        middle = 0;
        if (!float.IsFinite(window.First) || !float.IsFinite(window.Last) || window.First >= window.Last)
        {
            return false;
        }

        var candidate = (float)(((double)window.First + window.Last) / 2);
        if (!(candidate > window.First && candidate < window.Last))
        {
            return false;
        }

        middle = candidate;
        return true;
    }

    /// <summary>Merges ordinary original-key boundaries with retained affine-factor boundaries over one shared clip.</summary>
    /// <remarks>At most 1,048,576 union entries are retained; no animation keys or source controls are changed.</remarks>
    [SuppressMessage("Sonar", "S1244",
        Justification = "Exact matching endpoints are required; an epsilon could omit part of a channel's domain.")]
    internal static IEnumerable<(float First, float Last)> Partition(IReadOnlyList<ModelGltfGrannySrtTrack> tracks,
        ModelGltfHierarchyTrsClip ordinary, CancellationToken token)
    {
        if (!ordinary.HasTracks)
        {
            foreach (var window in Partition(tracks, token))
            {
                yield return window;
            }

            yield break;
        }

        var boundaries = new SortedSet<float>(ordinary.Boundaries);
        foreach (var times in tracks.Select(static track => track.Factors.Times))
        {
            token.ThrowIfCancellationRequested();
            if (!times[0].Equals(ordinary.Boundaries[0]) ||
                !times[^1].Equals(ordinary.Boundaries[^1]))
            {
                throw new NotSupportedException(
                    "Ordinary and matrix hierarchy channels do not share the complete output domain.");
            }

            foreach (var time in times)
            {
                token.ThrowIfCancellationRequested();
                boundaries.Add(time);
                if (boundaries.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
                {
                    throw new NotSupportedException(
                        "The synchronized hierarchy boundary union exceeds its fixed storage budget.");
                }
            }
        }

        float? previous = null;
        foreach (var time in boundaries)
        {
            token.ThrowIfCancellationRequested();
            if (previous is { } first)
            {
                yield return (first, time);
            }

            previous = time;
        }

        if (boundaries.Count == 1)
        {
            yield return (boundaries.Min, boundaries.Min);
        }
    }

    /// <summary>Streams closed adjacent windows covering the common output domain of retained tracks.</summary>
    /// <param name="tracks">Already admitted factor buffers in one original clip.</param>
    /// <param name="token">Cancels initialization and every boundary advance.</param>
    /// <returns>The sorted boundary union, or one point for a zero-duration clip.</returns>
    /// <exception cref="NotSupportedException">Domains differ or a retained key sequence is invalid.</exception>
    /// <remarks>
    ///     For T tracks and K visited keys, work is O(K log T) and auxiliary storage O(T).
    ///     Consumers charge each emitted window before constructing matrix or geometry evidence.
    /// </remarks>
    internal static IEnumerable<(float First, float Last)> Partition(
        IReadOnlyList<ModelGltfGrannySrtTrack> tracks, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (tracks.Count == 0)
        {
            yield break;
        }

        var firstTimes = tracks[0].Factors.Times;
        if (firstTimes.Count == 0)
        {
            throw new NotSupportedException("A hierarchy track has no retained factor keys.");
        }

        var first = firstTimes[0];
        var last = firstTimes[^1];
        if (!float.IsFinite(first) || !float.IsFinite(last) || last < first)
        {
            throw new NotSupportedException("A hierarchy track has no finite ordered output domain.");
        }

        var queue = CreateQueue(tracks, first, last, token);
        if (queue.Count == 0)
        {
            yield return (first, last);
            yield break;
        }

        var previous = first;
        while (queue.TryDequeue(out var cursor, out var boundary))
        {
            token.ThrowIfCancellationRequested();
            if (boundary > previous)
            {
                yield return (previous, boundary);
                previous = boundary;
            }

            var next = cursor.Key + 1;
            if (next < tracks[cursor.Track].Factors.Times.Count)
            {
                Enqueue(queue, tracks, cursor.Track, next);
            }
        }
    }

    /// <summary>Requires matching domains and retains only the next existing boundary from each track.</summary>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Exact stored Float32 endpoints establish a common output-time domain. Epsilon matching would leave an uncertified gap.")]
    private static PriorityQueue<(int Track, int Key), float> CreateQueue(
        IReadOnlyList<ModelGltfGrannySrtTrack> tracks, float first, float last, CancellationToken token)
    {
        var queue = new PriorityQueue<(int Track, int Key), float>(tracks.Count);
        for (var track = 0; track < tracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            var times = tracks[track].Factors.Times;
            if (times.Count == 0 || !times[0].Equals(first) || !times[^1].Equals(last))
            {
                throw new NotSupportedException("Retained hierarchy tracks do not cover the same output-time domain.");
            }

            if (times.Count > 1)
            {
                Enqueue(queue, tracks, track, 1);
            }
        }

        return queue;
    }

    /// <summary>Queues one existing key after checking finite, strictly increasing stored seconds.</summary>
    private static void Enqueue(PriorityQueue<(int Track, int Key), float> queue,
        IReadOnlyList<ModelGltfGrannySrtTrack> tracks, int track, int key)
    {
        var times = tracks[track].Factors.Times;
        if (!float.IsFinite(times[key]) || !(times[key] > times[key - 1]))
        {
            throw new NotSupportedException("Retained hierarchy factor keys must be finite and strictly increasing.");
        }

        queue.Enqueue((track, key), times[key]);
    }
}
