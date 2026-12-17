// SPDX-License-Identifier: 0BSD

using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reuses immutable native SRT preparation within one export plan and its package requests.</summary>
/// <remarks>
///     Retention is bounded by both bytes and entry count, with oldest-first eviction of ordinary candidates.
///     Successful refinements remain protected so later package mapping cannot regenerate initial keys. Ordinary
///     misses may compute concurrently; refinement requires exclusive preparation ownership. Exceptions and
///     canceled work never replace completed candidates, and previously delivered work charges remain spent.
/// </remarks>
internal sealed class BlendGrannySrtPreparation
{
    private readonly List<BlendAnimationPreparationEntry> _entries = new();
    private readonly object _gate = new();
    private readonly long _maximumBytes;
    private readonly int _maximumEntries;
    private readonly HashSet<BlendAnimationPreparationEntry> _protected = new(ReferenceEqualityComparer.Instance);
    private int _activePreparations;
    private long _nativeRevision;
    private bool _publishingNative;
    private bool _refining;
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
        get
        {
            lock (_gate)
            {
                return _retainedBytes;
            }
        }
    }

    /// <summary>The number of completed source contexts retained by this owner.</summary>
    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Changes only after successful publication of a native candidate with additional source sample keys.</summary>
    internal long NativeRevision
    {
        get
        {
            lock (_gate)
            {
                return _nativeRevision;
            }
        }
    }

    /// <summary>
    ///     Checks candidate freshness and performs one synchronous publication without permitting refinement between
    ///     them.
    /// </summary>
    /// <param name="revision">The exact revision retained by completed hierarchy evidence.</param>
    /// <param name="publication">A synchronous publication action; asynchronous work must finish before this call.</param>
    /// <exception cref="ArgumentNullException">The publication action is null.</exception>
    /// <exception cref="InvalidOperationException">Refinement is active or has replaced the certified candidate keys.</exception>
    internal void ExecuteAtNativeRevision(long revision, Action publication)
    {
        ArgumentNullException.ThrowIfNull(publication);
        lock (_gate)
        {
            if (_refining || _publishingNative || _nativeRevision != revision)
            {
                throw new InvalidOperationException(
                    "Native candidates are changing or differ from completed hierarchy evidence.");
            }

            _publishingNative = true;
            try
            {
                publication();
            }
            finally
            {
                _publishingNative = false;
            }
        }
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
            if (Find(curve) is { } existing)
            {
                return existing;
            }

            BeginPreparation();
        }

        try
        {
            var result = BlendGrannySrtDestinationCertificate.Analyze(curve, token);
            var bytes = RetainedSize(result);
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                if (Find(curve) is { } existing)
                {
                    return existing;
                }

                Retain(new BlendGrannySrtPreparationEntry(curve, result, bytes));
                return result;
            }
        }
        finally
        {
            lock (_gate)
            {
                _activePreparations--;
            }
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
            if (retainedBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes - retained)
            {
                throw new NotSupportedException(
                    "Native Blender phase and cache buffers exceed the working-memory allowance.");
            }

            if (existing is null)
            {
                BeginPreparation();
            }
        }

        if (existing is not null)
        {
            chargeWork?.Invoke(existing.Samples.Times.Count);
            token.ThrowIfCancellationRequested();
            return existing;
        }

        try
        {
            var result = BlendGranny2AnimationPreparation.Prepare(curve, retainedBytes: retained + retainedBytes,
                chargeWork: chargeWork, cancellationToken: token);
            var bytes = RetainedSize(result);
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                if (FindGranny2(curve) is { } completed)
                {
                    return completed;
                }

                Retain(new BlendGranny2PreparationEntry(curve, result, bytes));
                return result;
            }
        }
        finally
        {
            lock (_gate)
            {
                _activePreparations--;
            }
        }
    }

    /// <summary>Samples new original instants while retaining every previously admitted source frame unchanged.</summary>
    /// <param name="curve">The exact original channel, clip, clocks and complete playback context.</param>
    /// <param name="additionalOutputTimes">Requested stored output keys; duplicates retain their visit charges.</param>
    /// <param name="token">Cancels preparation and publication without replacing previous evidence.</param>
    /// <param name="retainedBytes">Other live scene buffers, separate from this cache and its previous candidate.</param>
    /// <param name="chargeWork">
    ///     Persistent accounting for key visits, copying and new native sampling, including failed
    ///     attempts.
    /// </param>
    /// <returns>The same candidate if no key is new; otherwise the atomically retained protected replacement.</returns>
    /// <exception cref="InvalidOperationException">Another preparation or refinement is active on this owner.</exception>
    /// <exception cref="NotSupportedException">Working memory, keys or protected retention cannot admit the complete result.</exception>
    /// <exception cref="ArgumentException">The original channel context or a requested key is invalid.</exception>
    internal BlendGranny2AnimationCandidate RefineGranny2(BlendAnimationCurve curve,
        IReadOnlyList<float> additionalOutputTimes, CancellationToken token, long retainedBytes = 0,
        Action<int>? chargeWork = null)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ArgumentNullException.ThrowIfNull(additionalOutputTimes);
        ArgumentOutOfRangeException.ThrowIfNegative(retainedBytes);
        BlendGranny2PreparationEntry? previous;
        long retained;
        lock (_gate)
        {
            token.ThrowIfCancellationRequested();
            if (_refining || _publishingNative || _activePreparations != 0)
            {
                throw new InvalidOperationException("Native refinement requires exclusive preparation ownership.");
            }

            previous = FindGranny2Entry(curve);
            retained = RefinementMemory(retainedBytes, _retainedBytes);
            _refining = true;
        }

        try
        {
            if (additionalOutputTimes.Count > SceneGranny2AnimationSampling.MaximumKeys)
            {
                throw SceneBoundResourceFailure.Create(
                    "Native Blender refinement exceeds 65,536 requested key visits.");
            }

            var current = previous?.Result ?? BlendGranny2AnimationPreparation.Prepare(curve,
                retainedBytes: retained, chargeWork: chargeWork, cancellationToken: token);
            if (!HasNewKeys(current, additionalOutputTimes, chargeWork, token))
            {
                lock (_gate)
                {
                    token.ThrowIfCancellationRequested();
                    if (previous is null)
                    {
                        Retain(new BlendGranny2PreparationEntry(curve, current, RetainedSize(current)));
                    }

                    return current;
                }
            }

            if (previous is null)
            {
                retained = RefinementMemory(retained, RetainedSize(current));
            }

            // Core also reserves its previous sample buffers. Keeping the complete cache reservation here
            // conservatively counts those buffers twice and retains every destination and peer candidate.
            var result = BlendGranny2AnimationPreparation.Refine(curve, current, additionalOutputTimes,
                retained, chargeWork, token);
            var entry = new BlendGranny2PreparationEntry(curve, result, RetainedSize(result));
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                RetainRefinement(entry, previous);
                return result;
            }
        }
        finally
        {
            lock (_gate)
            {
                _refining = false;
            }
        }
    }

    /// <summary>Validates every requested key before deciding that a candidate can be returned without allocation.</summary>
    private static bool HasNewKeys(BlendGranny2AnimationCandidate current, IReadOnlyList<float> additional,
        Action<int>? chargeWork, CancellationToken token)
    {
        var changed = false;
        foreach (var time in additional)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!float.IsFinite(time) || BitConverter.SingleToInt32Bits(time) < 0 ||
                time > current.Samples.PlaybackDurationSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(additional),
                    "Refinement keys must remain inside the original complete playback window.");
            }

            var first = 0;
            var last = current.Samples.Times.Count - 1;
            while (first <= last)
            {
                var middle = first + (last - first) / 2;
                var existing = current.Samples.Times[middle];
#pragma warning disable S1244 // Refinement preserves exact stored Float32 keys; nearby keys are distinct samples.
                if (existing.Equals(time))
                {
                    break;
                }
#pragma warning restore S1244
                if (existing < time)
                {
                    first = middle + 1;
                }
                else
                {
                    last = middle - 1;
                }
            }

            changed |= first > last;
        }

        return changed;
    }

    /// <summary>Reserves old candidates and caller storage before allocating a union or replacement.</summary>
    private static long RefinementMemory(long retained, long additional)
    {
        if (additional > SceneGranny2AnimationSampling.MaximumWorkingBytes ||
            retained > SceneGranny2AnimationSampling.MaximumWorkingBytes - additional)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender refinement exceeds its combined working-memory allowance.");
        }

        return retained + additional;
    }

    /// <summary>Charges raw samples, copied destination controls, segment policies, ranges and owner bookkeeping.</summary>
    /// <param name="result">The completed immutable candidate; original source controls remain borrowed.</param>
    /// <returns>A conservative charge for all retained conversion buffers.</returns>
    internal static long RetainedSize(BlendGranny2AnimationCandidate result)
    {
        return checked(
            4096L + ((long)result.Samples.Times.Count + result.Samples.Values.Count +
                     result.Destination.Times.Count + result.Destination.Values.Count) * sizeof(float) +
            (long)result.Destination.SegmentInterpolations.Count * sizeof(int) +
            (long)result.Destination.NativeErrors.Count * sizeof(double));
    }

    /// <summary>Charges both source and destination arrays, certificates, enclosures and owner bookkeeping.</summary>
    /// <param name="result">A completed conversion whose private arrays remain retained together.</param>
    /// <returns>A conservative byte charge; borrowed raw source controls are not copied or charged again.</returns>
    internal static long RetainedSize(BlendGrannySrtDestinationResult result)
    {
        return checked(
            4096L + ((long)result.Source.Times.Count + result.Source.Values.Count + result.Times.Count +
                     result.Values.Count) * sizeof(float)
                  + (long)result.Source.Segments.Count * Unsafe.SizeOf<SceneGranny1SrtComponentSegment>()
                  + (long)result.SegmentInterpolations.Count * sizeof(int));
    }

    /// <summary>Retains one successful entry under the owner's lock, sharing limits across both native families.</summary>
    /// <param name="entry">A fully prepared result; oversized entries remain usable without changing retention.</param>
    private void Retain(BlendAnimationPreparationEntry entry)
    {
        if (!CanRetain(entry, null))
        {
            return;
        }

        while (_entries.Count >= _maximumEntries || entry.Bytes > _maximumBytes - _retainedBytes)
        {
            RemoveOldestUnprotected();
        }

        _entries.Add(entry);
        _retainedBytes += entry.Bytes;
    }

    /// <summary>Checks protected capacity before evicting or replacing any previously completed candidate.</summary>
    private bool CanRetain(BlendAnimationPreparationEntry entry, BlendAnimationPreparationEntry? replacing)
    {
        long protectedBytes = 0;
        var protectedCount = 0;
        foreach (var retained in _protected)
        {
            if (ReferenceEquals(retained, replacing))
            {
                continue;
            }

            protectedBytes += retained.Bytes;
            protectedCount++;
        }

        return protectedCount < _maximumEntries && entry.Bytes <= _maximumBytes - protectedBytes;
    }

    /// <summary>Atomically publishes protected candidates only after every retention and revision check succeeds.</summary>
    private void RetainRefinement(BlendGranny2PreparationEntry entry, BlendGranny2PreparationEntry? previous)
    {
        if (!CanRetain(entry, previous) || _nativeRevision == long.MaxValue)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender refinement exhausted protected candidate retention or revision capacity.");
        }

        if (previous is not null)
        {
            _entries.Remove(previous);
            _protected.Remove(previous);
            _retainedBytes -= previous.Bytes;
        }

        while (_entries.Count >= _maximumEntries || entry.Bytes > _maximumBytes - _retainedBytes)
        {
            RemoveOldestUnprotected();
        }

        _entries.Add(entry);
        _protected.Add(entry);
        _retainedBytes += entry.Bytes;
        _nativeRevision++;
    }

    /// <summary>Preserves insertion order among ordinary entries while never selecting a refined candidate.</summary>
    private void RemoveOldestUnprotected()
    {
        var index = _entries.FindIndex(entry => !_protected.Contains(entry));
        _retainedBytes -= _entries[index].Bytes;
        _entries.RemoveAt(index);
    }

    /// <summary>Allows the existing concurrent miss policy only outside exclusive native refinement.</summary>
    private void BeginPreparation()
    {
        if (_refining)
        {
            throw new InvalidOperationException("Native refinement does not permit a concurrent preparation miss.");
        }

        _activePreparations++;
    }

    /// <summary>Scans the bounded collection under the owner's lock using identity rather than clip display names.</summary>
    /// <param name="curve">The complete source and playback context being requested.</param>
    /// <returns>The retained result, or null on a miss.</returns>
    private BlendGrannySrtDestinationResult? Find(BlendAnimationCurve curve)
    {
        return _entries.OfType<BlendGrannySrtPreparationEntry>().FirstOrDefault(entry => entry.Matches(curve))?.Result;
    }

    /// <summary>Finds only raw native entries, preserving their stronger original-clip identity contract.</summary>
    /// <param name="curve">The original source and playback context.</param>
    /// <returns>A complete retained candidate, or null.</returns>
    private BlendGranny2AnimationCandidate? FindGranny2(BlendAnimationCurve curve)
    {
        return FindGranny2Entry(curve)?.Result;
    }

    /// <summary>Finds the exact native entry so replacement can retain its identity and protected status atomically.</summary>
    private BlendGranny2PreparationEntry? FindGranny2Entry(BlendAnimationCurve curve)
    {
        return _entries.OfType<BlendGranny2PreparationEntry>().FirstOrDefault(entry => entry.Matches(curve));
    }
}
