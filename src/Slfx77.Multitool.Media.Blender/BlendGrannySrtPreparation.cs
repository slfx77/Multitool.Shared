// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reuses immutable native SRT preparation within one export plan and its package requests.</summary>
/// <remarks>
/// Retention is bounded by both bytes and entry count, with oldest-first eviction. Oversized results remain
/// usable without retention. Misses compute outside the lock; concurrent misses may compute independently,
/// but only one completed result is retained. Exceptions and canceled work never become cache entries.
/// </remarks>
internal sealed class BlendGrannySrtPreparation
{
    private readonly object _gate = new();
    private readonly Queue<BlendAnimationPreparationEntry> _entries = new();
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
            Retain(new BlendGrannySrtPreparationEntry(curve, result, bytes));
            return result;
        }
    }

    /// <summary>Reuses a raw native candidate's exact buffers without treating destination bounds as source fidelity.</summary>
    /// <param name="curve">The original Granny 2 clip and matrix-track context.</param>
    /// <param name="token">Cancels hits, preparation and final retention.</param>
    /// <param name="retainedBytes">Other live phase buffers charged independently of this cache.</param>
    /// <param name="chargeWork">Optional persistent sampling charge, including retained sample visits on a hit.</param>
    /// <returns>An immutable candidate shared by comparison and package mapping.</returns>
    /// <exception cref="OperationCanceledException">Cancellation prevents a hit or publication.</exception>
    /// <exception cref="NotSupportedException">Preparation cannot admit the source or remaining memory allowance.</exception>
    internal BlendGranny2AnimationCandidate GetGranny2(BlendAnimationCurve curve, CancellationToken token,
        long retainedBytes = 0, Action<int>? chargeWork = null)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        long retained;
        BlendGranny2AnimationCandidate? existing;
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            existing = FindGranny2(curve);
            retained = _retainedBytes;
        }
        if (retainedBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes - retained)
            throw new NotSupportedException("Native Blender phase and cache buffers exceed the working-memory allowance.");
        if (existing is not null)
        {
            chargeWork?.Invoke(existing.Samples.Times.Count);
            token.ThrowIfCancellationRequested();
            return existing;
        }

        var result = BlendGranny2AnimationPreparation.Prepare(curve, retainedBytes: retained + retainedBytes,
            chargeWork: chargeWork, cancellationToken: token);
        var bytes = RetainedSize(result);
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (FindGranny2(curve) is { } completed) return completed;
            Retain(new BlendGranny2PreparationEntry(curve, result, bytes));
            return result;
        }
    }

    /// <summary>Charges raw samples, copied destination controls, segment policies, ranges and owner bookkeeping.</summary>
    /// <param name="result">The completed immutable candidate; original source controls remain borrowed.</param>
    /// <returns>A conservative charge for all retained conversion buffers.</returns>
    internal static long RetainedSize(BlendGranny2AnimationCandidate result) => checked(
        4096L + ((long)result.Samples.Times.Count + result.Samples.Values.Count +
        result.Destination.Times.Count + result.Destination.Values.Count) * sizeof(float) +
        (long)result.Destination.SegmentInterpolations.Count * sizeof(int) +
        (long)result.Destination.NativeErrors.Count * sizeof(double));

    /// <summary>Charges both source and destination arrays, certificates, enclosures and owner bookkeeping.</summary>
    /// <param name="result">A completed conversion whose private arrays remain retained together.</param>
    /// <returns>A conservative byte charge; borrowed raw source controls are not copied or charged again.</returns>
    internal static long RetainedSize(BlendGrannySrtDestinationResult result) => checked(
        4096L + ((long)result.Source.Times.Count + result.Source.Values.Count + result.Times.Count + result.Values.Count) * sizeof(float)
        + (long)result.Source.Segments.Count * Unsafe.SizeOf<SceneGranny1SrtComponentSegment>()
        + (long)result.SegmentInterpolations.Count * sizeof(int));

    /// <summary>Retains one successful entry under the owner's lock, sharing limits across both native families.</summary>
    /// <param name="entry">A fully prepared result; oversized entries remain usable without changing retention.</param>
    private void Retain(BlendAnimationPreparationEntry entry)
    {
        if (_maximumEntries == 0 || entry.Bytes > _maximumBytes) return;
        while (_entries.Count >= _maximumEntries || entry.Bytes > _maximumBytes - _retainedBytes)
            _retainedBytes -= _entries.Dequeue().Bytes;
        _entries.Enqueue(entry);
        _retainedBytes += entry.Bytes;
    }

    /// <summary>Scans the bounded collection under the owner's lock using identity rather than clip display names.</summary>
    /// <param name="curve">The complete source and playback context being requested.</param>
    /// <returns>The retained result, or null on a miss.</returns>
    private BlendGrannySrtDestinationResult? Find(BlendAnimationCurve curve) =>
        _entries.OfType<BlendGrannySrtPreparationEntry>().FirstOrDefault(entry => entry.Matches(curve))?.Result;

    /// <summary>Finds only raw native entries, preserving their stronger original-clip identity contract.</summary>
    /// <param name="curve">The original source and playback context.</param>
    /// <returns>A complete retained candidate, or null.</returns>
    private BlendGranny2AnimationCandidate? FindGranny2(BlendAnimationCurve curve) =>
        _entries.OfType<BlendGranny2PreparationEntry>().FirstOrDefault(entry => entry.Matches(curve))?.Result;
}
