// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Bounds exact resource ownership across candidate preparation, replacement and deferred retirement.</summary>
/// <typeparam name="TKey">Immutable full source, occurrence, interpretation and appearance identity.</typeparam>
/// <typeparam name="TResource">Owned resource with retryable disposal after caller-proven retirement.</typeparam>
/// <remarks>
///     One instance is one cache domain on one creating thread. Reservations include pending and retiring
///     resources; eviction never creates byte headroom until release succeeds. This is not an LRU, queue, fence,
///     decoder or source owner. The caller supplies measured charges and decides demand, eviction and retirement.
///     Shared physical allocations must be charged once separately from per-entry attribution.
///     With well-distributed hashes, dictionary operations take expected amortized O(1) time, excluding caller
///     hashing/comparison costs; collisions or table growth can take linear time in retained capacity H.
///     Prepared publication, submission notification and pin operations take O(1). Under the same hash assumption,
///     disposal takes O(H + the sum of attempted resource-disposal costs) time and O(N) temporary storage for N live
///     entries. H includes retained hash-table storage after removals, not only currently live entries.
///     Retained metadata is O(peak live entries), limited by MaximumEntries with table-capacity overhead, plus
///     externally owned pins.
///     If bookkeeping fails after native release succeeds, the entry conservatively keeps its full charge until
///     retry finishes; its resource reference is already cleared so native release is not repeated.
/// </remarks>
public sealed class ResourceResidencyCache<TKey, TResource> : IDisposable
    where TKey : notnull where TResource : class, IDisposable
{
    private readonly HashSet<ResourceResidencyEntry<TKey, TResource>>
        _entries = new(ReferenceEqualityComparer.Instance);

    private readonly long _maximumBytes;
    private readonly int _maximumEntries;
    private readonly HashSet<TResource> _resources = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<TKey, ResourceResidencySlot<TKey, TResource>> _slots;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private bool _closed;
    private long _generation;
    private bool _mutating;
    private long _pinnedBytes;
    private long _reservedBytes;
    private long _residentBytes;
    private long _retiringBytes;
    private long _totalBytes;

    /// <summary>Creates fixed byte and live-entry limits without allocating native resources.</summary>
    /// <param name="maximumBytes">Positive budget including reserved, resident and retiring entries.</param>
    /// <param name="maximumEntries">Positive maximum live entries, including zero-byte and retiring entries.</param>
    /// <param name="comparer">Optional key comparer; never invoked from submission notifications.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either limit is not positive.</exception>
    public ResourceResidencyCache(long maximumBytes, int maximumEntries, IEqualityComparer<TKey>? comparer = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEntries);
        _maximumBytes = maximumBytes;
        _maximumEntries = maximumEntries;
        _slots = new Dictionary<TKey, ResourceResidencySlot<TKey, TResource>>(comparer);
    }

    /// <summary>Gets the fixed byte budget on the creating thread.</summary>
    public long MaximumBytes
    {
        get
        {
            VerifyAccess();
            return _maximumBytes;
        }
    }

    /// <summary>Gets the fixed live-entry budget on the creating thread.</summary>
    public int MaximumEntries
    {
        get
        {
            VerifyAccess();
            return _maximumEntries;
        }
    }

    /// <summary>Gets live entries including reservations and resources awaiting retirement.</summary>
    public int EntryCount
    {
        get
        {
            VerifyAccess();
            return _entries.Count;
        }
    }

    /// <summary>Gets all Reserved and Prepared charges, whether or not a resource is attached.</summary>
    public long ReservedBytes
    {
        get
        {
            VerifyAccess();
            return _reservedBytes;
        }
    }

    /// <summary>Gets current published resource charges.</summary>
    public long ResidentBytes
    {
        get
        {
            VerifyAccess();
            return _residentBytes;
        }
    }

    /// <summary>Gets displaced, abandoned or closing charges still awaiting successful release.</summary>
    public long RetiringBytes
    {
        get
        {
            VerifyAccess();
            return _retiringBytes;
        }
    }

    /// <summary>Gets each pinned entry's charge once, including pins on retiring entries.</summary>
    public long PinnedBytes
    {
        get
        {
            VerifyAccess();
            return _pinnedBytes;
        }
    }

    /// <summary>Gets the sum of reserved, resident and retiring charges; pins are not counted twice.</summary>
    public long TotalBytes
    {
        get
        {
            VerifyAccess();
            return _totalBytes;
        }
    }

    /// <summary>Closes admission and attempts every caller-retired entry independently, retaining failures for retry.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread or ownership mutation is already active.</exception>
    /// <exception cref="AggregateException">Pins or failed resource disposals retain entries and their complete charges.</exception>
    /// <remarks>
    ///     The caller must first prove every submitted user retired. Closing alone establishes no such proof.
    ///     Existing pins remain usable and can be returned before retrying; no candidate can republish once closed.
    /// </remarks>
    public void Dispose()
    {
        BeginMutation(false);
        try
        {
            var entries = _entries.ToArray();
            _closed = true;
            foreach (var slot in _slots.Values)
            {
                slot.IsCurrent = false;
            }

            _slots.Clear();
            foreach (var entry in entries)
            {
                Retire(entry);
            }

            List<Exception>? failures = null;
            foreach (var entry in entries)
            {
                try
                {
                    ReleaseCore(entry);
                }
                catch (Exception error)
                {
                    (failures ??= []).Add(error);
                }
            }

            if (failures is not null)
            {
                throw new AggregateException("Resource residency entries remain owned for retirement retry.", failures);
            }
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Reserves the complete cost before allocation and supersedes a pending candidate only after admission.</summary>
    /// <param name="key">Immutable full resource identity within this exact cache instance.</param>
    /// <param name="bytes">Nonnegative charge; zero-byte entries remain bounded by the entry limit.</param>
    /// <returns>A new ownership token; rejected requests change no current candidate, resident or charge.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The byte charge is negative.</exception>
    /// <exception cref="InvalidOperationException">A limit is exhausted, a callback is active or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The cache is closed.</exception>
    public ResourceResidencyEntry<TKey, TResource> Reserve(TKey key, long bytes)
    {
        BeginMutation(true);
        try
        {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentOutOfRangeException.ThrowIfNegative(bytes);
            if (bytes > _maximumBytes - _totalBytes || _entries.Count >= _maximumEntries)
            {
                throw new InvalidOperationException("The resource residency budget cannot admit this reservation.");
            }

            if (_generation == long.MaxValue)
            {
                throw new InvalidOperationException("Resource residency generations are exhausted.");
            }

            var exists = _slots.TryGetValue(key, out var slot);
            slot ??= new ResourceResidencySlot<TKey, TResource>(key);
            var entry = new ResourceResidencyEntry<TKey, TResource>(this, slot, key, _generation + 1, bytes);
            _entries.EnsureCapacity(checked(_entries.Count + 1));
            if (!exists)
            {
                _slots.EnsureCapacity(checked(_slots.Count + 1));
                _slots.Add(key, slot);
            }

            _entries.Add(entry);
            if (slot.Pending is { } previous)
            {
                Retire(previous);
            }

            slot.Pending = entry;
            _generation++;
            _reservedBytes += bytes;
            _totalBytes += bytes;
            return entry;
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Acquires the current resident without making pending or retiring resources newly visible.</summary>
    /// <param name="key">Complete current resource identity.</param>
    /// <param name="pin">A scoped borrow on success; null when no resident exists.</param>
    /// <returns>Whether this key has a current resident resource.</returns>
    /// <exception cref="ObjectDisposedException">The cache is closed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     A callback is active, pin counts are exhausted or access is on another
    ///     thread.
    /// </exception>
    public bool TryAcquire(TKey key, [NotNullWhen(true)] out ResourceResidencyPin<TResource>? pin)
    {
        BeginMutation(true);
        try
        {
            ArgumentNullException.ThrowIfNull(key);
            pin = null;
            if (!_slots.TryGetValue(key, out var slot) || slot.Resident is not { } entry)
            {
                return false;
            }

            pin = CreatePin(entry);
            return true;
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Pins an exact prepared candidate without exposing it through resident key lookup.</summary>
    /// <param name="entry">Still-current attached candidate whose initialization completed.</param>
    /// <returns>A borrow that remains valid until returned, even after publication or retirement.</returns>
    internal ResourceResidencyPin<TResource> AcquirePreparedPin(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(true);
        try
        {
            RequirePreparedCandidate(entry);
            return CreatePin(entry);
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Creates a pin before charging its entry once, regardless of that entry's existing pin count.</summary>
    /// <param name="entry">
    ///     Attached candidate, resident or already-pinned retired entry validated by the active ownership
    ///     mutation.
    /// </param>
    /// <returns>A creating-thread borrow whose return does not establish resource retirement.</returns>
    private ResourceResidencyPin<TResource> CreatePin(ResourceResidencyEntry<TKey, TResource> entry)
    {
        if (entry.PinCount == int.MaxValue)
        {
            throw new InvalidOperationException("Resource pin counts are exhausted.");
        }

        var callbacks = entry.CachedPinCallbacks ??= CreatePinCallbacks(entry);
        var pin = new ResourceResidencyPin<TResource>(entry.AttachedResource!, callbacks.VerifyAccess,
            callbacks.Release, callbacks.Retain);
        if (entry.PinCount++ == 0)
        {
            _pinnedBytes += entry.AllocationBytes;
        }

        return pin;
    }

    /// <summary>Creates exact-entry callbacks only for the first pin, before any pin count changes.</summary>
    /// <param name="entry">Immutable entry identity retained by every callback in this bundle.</param>
    /// <returns>Callbacks shared by independent pins on this exact entry.</returns>
    private PinCallbacks CreatePinCallbacks(ResourceResidencyEntry<TKey, TResource> entry)
    {
        // Keep captures in this cold helper: a lambda in CreatePin would allocate its closure on
        // every call even when the entry already has callbacks. Each pin still has its own disposal state.
        return new PinCallbacks(VerifyAccess, () => ReturnPin(entry), () => RetainPin(entry));
    }

    /// <summary>Duplicates an existing exact-entry borrow without requiring current visibility or an open cache.</summary>
    /// <param name="entry">Owner retained by a live source pin on the creating thread.</param>
    /// <returns>A separate pin on the same resource, with its entry's byte charge still counted once.</returns>
    private ResourceResidencyPin<TResource> RetainPin(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(false);
        try
        {
            if (entry.PinCount <= 0 || entry.AttachedResource is null)
            {
                throw new InvalidOperationException("The resource has no live pin to retain.");
            }

            return CreatePin(entry);
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Invalidates a key's exact current slot and retires both candidates and residents without freeing bytes.</summary>
    /// <param name="key">Complete resource key to detach.</param>
    /// <returns>Whether a current slot was removed.</returns>
    /// <exception cref="ObjectDisposedException">The cache is closed.</exception>
    /// <exception cref="InvalidOperationException">A callback is active or access is on another thread.</exception>
    public bool Remove(TKey key)
    {
        BeginMutation(true);
        try
        {
            ArgumentNullException.ThrowIfNull(key);
            if (!_slots.Remove(key, out var slot))
            {
                return false;
            }

            slot.IsCurrent = false;
            if (slot.Pending is { } pending)
            {
                Retire(pending);
            }

            if (slot.Resident is { } resident)
            {
                Retire(resident);
            }

            return true;
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Transfers an exact resource reference after validating its still-current unattached reservation.</summary>
    /// <param name="entry">Candidate whose reservation retains the resource's complete cost.</param>
    /// <param name="resource">Caller-owned resource, left untouched when attachment is rejected.</param>
    internal void Attach(ResourceResidencyEntry<TKey, TResource> entry, TResource resource)
    {
        BeginMutation(true);
        try
        {
            ArgumentNullException.ThrowIfNull(resource);
            RequireCandidate(entry);
            if (entry.AttachedResource is not null)
            {
                throw new InvalidOperationException("The reservation already owns a resource.");
            }

            if (!_resources.Add(resource))
            {
                throw new InvalidOperationException("The resource is already owned by this cache.");
            }

            entry.AttachedResource = resource;
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Publishes preparation readiness only for an attached, exact current reservation.</summary>
    /// <param name="entry">Candidate whose fallible initialization completed successfully.</param>
    internal void MarkPrepared(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(true);
        try
        {
            RequireCandidate(entry);
            if (entry.AttachedResource is null)
            {
                throw new InvalidOperationException("The reservation has no attached resource.");
            }

            entry.CurrentState = ResourceResidencyState.Prepared;
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Checks exact candidate identity without key comparison or resource operations.</summary>
    /// <param name="entry">Token created by this cache's Reserve method.</param>
    private static void RequireCandidate(ResourceResidencyEntry<TKey, TResource> entry)
    {
        ObjectDisposedException.ThrowIf(entry.CurrentState == ResourceResidencyState.Released, entry);
        if (entry.CurrentState != ResourceResidencyState.Reserved || !entry.Slot.IsCurrent ||
            !ReferenceEquals(entry.Slot.Pending, entry))
        {
            throw new InvalidOperationException("The reservation is no longer the current unprepared candidate.");
        }
    }

    /// <summary>Requires an exact current prepared candidate without invoking key comparison or resource callbacks.</summary>
    /// <param name="entry">Token whose attachment and initialization must have completed without publication.</param>
    private static void RequirePreparedCandidate(ResourceResidencyEntry<TKey, TResource> entry)
    {
        ObjectDisposedException.ThrowIf(entry.CurrentState == ResourceResidencyState.Released, entry);
        if (entry.CurrentState != ResourceResidencyState.Prepared || entry.PublicationResolved ||
            entry.AttachedResource is null || !entry.Slot.IsCurrent || !ReferenceEquals(entry.Slot.Pending, entry))
        {
            throw new InvalidOperationException("The reservation is no longer the current prepared candidate.");
        }
    }

    /// <summary>Publishes a synchronously initialized candidate without reporting a command submission.</summary>
    /// <param name="entry">Exact prepared candidate whose readiness requires no pending submission.</param>
    internal void PublishPrepared(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(true);
        try
        {
            RequirePreparedCandidate(entry);
            entry.PublicationResolved = true;
            PublishPreparedCore(entry);
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Makes a validated candidate resident without callbacks, allocations or retirement inference.</summary>
    /// <param name="entry">Prepared current candidate whose one publication decision has been recorded.</param>
    private void PublishPreparedCore(ResourceResidencyEntry<TKey, TResource> entry)
    {
        var slot = entry.Slot;
        if (slot.Resident is { } previous)
        {
            Retire(previous);
        }

        slot.Pending = null;
        slot.Resident = entry;
        entry.CurrentState = ResourceResidencyState.Resident;
        _reservedBytes -= entry.AllocationBytes;
        _residentBytes += entry.AllocationBytes;
    }

    /// <summary>Applies a submission outcome using only exact preallocated slot and entry references.</summary>
    /// <param name="entry">Candidate whose single submission outcome is being reported.</param>
    /// <param name="outcome">Actual execution acceptance or abandonment classification.</param>
    internal void Report(ResourceResidencyEntry<TKey, TResource> entry, SubmissionOutcome outcome)
    {
        BeginMutation(false);
        try
        {
            if (outcome is not (SubmissionOutcome.Submitted or SubmissionOutcome.DefinitelyAbandoned
                or SubmissionOutcome.SubmissionUncertain))
            {
                throw new ArgumentOutOfRangeException(nameof(outcome));
            }

            ObjectDisposedException.ThrowIf(entry.CurrentState == ResourceResidencyState.Released, entry);
            if (entry.PublicationResolved)
            {
                throw new InvalidOperationException("A publication decision was already recorded for this entry.");
            }

            entry.PublicationResolved = true;
            var slot = entry.Slot;
            if (!_closed && outcome == SubmissionOutcome.Submitted &&
                entry.CurrentState == ResourceResidencyState.Prepared &&
                slot.IsCurrent && ReferenceEquals(slot.Pending, entry))
            {
                PublishPreparedCore(entry);
            }
            else
            {
                Retire(entry);
            }
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Returns a bare borrow only while an attached entry still permits new use.</summary>
    /// <param name="entry">Exact current candidate or resident owner.</param>
    /// <returns>The attached resource; ownership remains with the entry.</returns>
    internal TResource Borrow(ResourceResidencyEntry<TKey, TResource> entry)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(
            entry.CurrentState is ResourceResidencyState.Retiring or ResourceResidencyState.Released, entry);
        return entry.AttachedResource ??
               throw new InvalidOperationException("The reservation has no attached resource.");
    }

    /// <summary>Returns one active pin without inferring retirement or invoking a resource disposer.</summary>
    /// <param name="entry">Owner whose unique pinned-byte charge remains until its last pin returns.</param>
    private void ReturnPin(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(false);
        try
        {
            if (entry.PinCount <= 0)
            {
                throw new InvalidOperationException("The resource has no active pin to return.");
            }

            if (--entry.PinCount == 0)
            {
                _pinnedBytes -= entry.AllocationBytes;
            }
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Moves a live entry to deferred retirement without changing its total or pinned charge.</summary>
    /// <param name="entry">Exact candidate or resident to make unavailable to new borrowers.</param>
    private void Retire(ResourceResidencyEntry<TKey, TResource> entry)
    {
        if (entry.CurrentState is ResourceResidencyState.Retiring or ResourceResidencyState.Released)
        {
            return;
        }

        if (entry.CurrentState == ResourceResidencyState.Resident)
        {
            _residentBytes -= entry.AllocationBytes;
        }
        else
        {
            _reservedBytes -= entry.AllocationBytes;
        }

        _retiringBytes += entry.AllocationBytes;
        entry.CurrentState = ResourceResidencyState.Retiring;
        if (ReferenceEquals(entry.Slot.Pending, entry))
        {
            entry.Slot.Pending = null;
        }

        if (ReferenceEquals(entry.Slot.Resident, entry))
        {
            entry.Slot.Resident = null;
        }
    }

    /// <summary>Runs a caller-proven retirement release while excluding disposer reentry.</summary>
    /// <param name="entry">Exact token to release; repeated successful release is harmless.</param>
    internal void Release(ResourceResidencyEntry<TKey, TResource> entry)
    {
        BeginMutation(false);
        try
        {
            ReleaseCore(entry);
        }
        finally
        {
            _mutating = false;
        }
    }

    /// <summary>Releases one unpinned owner, preserving its charge and retry state on any failure.</summary>
    /// <param name="entry">Exact owner whose submitted uses the caller has already retired.</param>
    private void ReleaseCore(ResourceResidencyEntry<TKey, TResource> entry)
    {
        if (entry.CurrentState == ResourceResidencyState.Released)
        {
            return;
        }

        if (entry.PinCount != 0)
        {
            throw new InvalidOperationException("The resource still has active pins.");
        }

        Retire(entry);
        if (entry.AttachedResource is { } resource)
        {
            resource.Dispose();
            entry.AttachedResource = null;
            _resources.Remove(resource);
        }

        var slot = entry.Slot;
        if (slot.IsCurrent && slot.Pending is null && slot.Resident is null)
        {
            _slots.Remove(slot.Key);
            slot.IsCurrent = false;
        }

        _entries.Remove(entry);
        _retiringBytes -= entry.AllocationBytes;
        _totalBytes -= entry.AllocationBytes;
        entry.CurrentState = ResourceResidencyState.Released;
    }

    /// <summary>Rejects creating-thread ownership changes during comparer or disposer callbacks.</summary>
    /// <param name="requireOpen">Whether closed caches must reject this operation.</param>
    private void BeginMutation(bool requireOpen)
    {
        VerifyAccess();
        if (_mutating)
        {
            throw new InvalidOperationException("Resource residency ownership cannot change during a callback.");
        }

        if (requireOpen)
        {
            ObjectDisposedException.ThrowIf(_closed, this);
        }

        _mutating = true;
    }

    /// <summary>Enforces exact creating-thread access, including after resource or cache release.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    internal void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Resource residency belongs to its creating thread.");
        }
    }

    /// <summary>Retains invariant ownership callbacks without retaining an individual pin or resource value.</summary>
    internal sealed class PinCallbacks
    {
        /// <summary>Creates a complete bundle before the entry publishes it or changes its pin accounting.</summary>
        /// <param name="verifyAccess">Checks the cache's creating thread.</param>
        /// <param name="release">Returns one pin to this exact entry.</param>
        /// <param name="retain">Acquires a separate pin on this exact entry.</param>
        internal PinCallbacks(Action verifyAccess, Action release, Func<ResourceResidencyPin<TResource>> retain)
        {
            VerifyAccess = verifyAccess;
            Release = release;
            Retain = retain;
        }

        /// <summary>Gets the creating-thread check shared by this entry's pins.</summary>
        internal Action VerifyAccess { get; }

        /// <summary>Gets the callback returning one independent borrow.</summary>
        internal Action Release { get; }

        /// <summary>Gets the callback acquiring one independent borrow.</summary>
        internal Func<ResourceResidencyPin<TResource>> Retain { get; }
    }
}
