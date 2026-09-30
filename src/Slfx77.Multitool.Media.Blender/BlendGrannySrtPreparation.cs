// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reuses successful immutable SRT preparation within one export plan and its package requests.</summary>
/// <remarks>
/// Retention is bounded by both bytes and entry count, with oldest-first eviction. Oversized results remain
/// usable without retention. Misses compute outside the lock; concurrent misses may compute independently,
/// but only one completed result is retained. Exceptions and canceled work never become cache entries.
/// </remarks>
internal sealed class BlendGrannySrtPreparation
{
    private readonly object _gate = new();
    private readonly Queue<BlendGrannySrtPreparationEntry> _entries = new();
    private readonly long _maximumBytes;
    private readonly int _maximumEntries;
    private long _retainedBytes;

    /// <summary>Sets finite retention limits without changing the converter's separate working-memory limits.</summary>
    /// <param name="maximumBytes">Retained buffer and metadata allowance; zero disables retention.</param>
    /// <param name="maximumEntries">Maximum retained source contexts; zero disables retention.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either limit is negative.</exception>
    internal BlendGrannySrtPreparation(long maximumBytes = 16L * 1024 * 1024, int maximumEntries = 64)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumEntries);
        _maximumBytes = maximumBytes;
        _maximumEntries = maximumEntries;
    }

    /// <summary>The conservatively charged retained bytes, excluding borrowed document buffers.</summary>
    internal long RetainedBytes
    {
        get { lock (_gate) return _retainedBytes; }
    }

    /// <summary>The number of completed source contexts retained by this owner.</summary>
    internal int Count
    {
        get { lock (_gate) return _entries.Count; }
    }

    /// <summary>Returns the exact source/window/clock result, preparing it only when not retained.</summary>
    /// <param name="curve">The immutable typed SRT track and exact playback context.</param>
    /// <param name="token">Cancels misses, cache hits and publication after conversion.</param>
    /// <returns>Completed immutable source and destination buffers with their unchanged certificates.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested.</exception>
    /// <exception cref="NotSupportedException">The original converter cannot certify the source.</exception>
    internal BlendGrannySrtDestinationResult Get(BlendAnimationCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (Find(curve) is { } existing) return existing;
        }

        var result = BlendGrannySrtDestinationCertificate.Analyze(curve, token);
        var bytes = RetainedSize(result);
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (Find(curve) is { } existing) return existing;
            if (_maximumEntries == 0 || bytes > _maximumBytes) return result;
            while (_entries.Count >= _maximumEntries || bytes > _maximumBytes - _retainedBytes)
                _retainedBytes -= _entries.Dequeue().Bytes;
            _entries.Enqueue(new BlendGrannySrtPreparationEntry(curve, result, bytes));
            _retainedBytes += bytes;
            return result;
        }
    }

    /// <summary>Charges both source and destination arrays, certificates, enclosures and owner bookkeeping.</summary>
    /// <param name="result">A completed conversion whose private arrays remain retained together.</param>
    /// <returns>A conservative byte charge; borrowed raw source controls are not copied or charged again.</returns>
    internal static long RetainedSize(BlendGrannySrtDestinationResult result) => checked(
        4096L + ((long)result.Source.Times.Count + result.Source.Values.Count + result.Times.Count + result.Values.Count) * sizeof(float)
        + (long)result.Source.Segments.Count * Unsafe.SizeOf<SceneGranny1SrtComponentSegment>()
        + (long)result.SegmentInterpolations.Count * sizeof(int));

    /// <summary>Scans the bounded collection under the owner's lock using identity rather than clip display names.</summary>
    /// <param name="curve">The complete source and playback context being requested.</param>
    /// <returns>The retained result, or null on a miss.</returns>
    private BlendGrannySrtDestinationResult? Find(BlendAnimationCurve curve)
    {
        foreach (var entry in _entries)
            if (entry.Matches(curve)) return entry.Result;
        return null;
    }
}
