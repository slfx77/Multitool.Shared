// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>The request state of every tile a view has asked for and not yet cached, with the queue of loaded tiles.</summary>
/// <typeparam name="TKey">The tile key.</typeparam>
/// <typeparam name="TArrival">A loaded tile waiting for upload.</typeparam>
/// <remarks>
///     <para>
///         A key is pending (requested, waiting for a worker), loading (a worker holds it under a ticket), queued (its
///         tile arrived and waits for an upload tick) or failed; a key with no entry is either cached by the view or not
///         wanted. <see cref="Request" /> coalesces: a key with any entry is not requested again, so a failed key is not
///         retried until <see cref="SetGeneration" /> moves to another content generation. <see cref="Retain" /> keeps
///         only the keys a frame still wants: pending keys leave, loading keys leave and are reported so their loads can
///         be canceled, queued arrivals are dropped, and failures stay; the pending keys then follow the order the frame
///         wants them in. A load's result is accepted only under its own ticket while its key is still loading, so a
///         result that arrives after its key was canceled, retired or requested again is dropped.
///     </para>
///     <para>
///         A load that throws is a failure (<see cref="IsFailure" />) unless it threw
///         <see cref="OperationCanceledException" /> after its own request was canceled; an
///         <see cref="ObjectDisposedException" />, or a cancellation the request did not ask for, is a failure. A failure
///         is recorded once. <see cref="CancelAll" /> is deactivation: no pending or loading entry and no queued arrival
///         remain, and every later result of the canceled loads is dropped; failures stay. Use from one thread. This file
///         names no Win2D, XAML or map type, so the portable WinUI tests link it.
///     </para>
/// </remarks>
internal sealed class MapTileRequestTable<TKey, TArrival> where TKey : notnull
{
    private readonly Dictionary<TKey, Entry> _entries = [];
    private readonly Queue<TKey> _pending = new();
    private readonly List<KeyValuePair<TKey, TArrival>> _queued = [];
    private readonly Action<TArrival>? _release;
    private readonly List<TKey> _removals = [];
    private readonly HashSet<TKey> _wanted = [];
    private long _lastTicket;

    /// <summary>Creates a table, optionally owning every successfully accepted arrival until dequeue.</summary>
    internal MapTileRequestTable(Action<TArrival>? release = null)
    {
        _release = release;
    }

    /// <summary>Gets release failures, retained even after queues and generations are cleared.</summary>
    internal long ReleaseFailures { get; private set; }

    /// <summary>Gets the content generation the entries belong to.</summary>
    internal long Generation { get; private set; }

    /// <summary>Gets the number of pending keys.</summary>
    internal int PendingCount => _pending.Count;

    /// <summary>Gets the number of loading keys.</summary>
    internal int LoadingCount { get; private set; }

    /// <summary>Gets the number of queued arrivals.</summary>
    internal int QueuedCount => _queued.Count;

    /// <summary>Gets the number of failed keys of the current generation.</summary>
    internal int FailedCount { get; private set; }

    /// <summary>Gets the queued arrivals, oldest first.</summary>
    internal IReadOnlyList<KeyValuePair<TKey, TArrival>> Queued => _queued;

    /// <summary>Classifies an exception a load threw.</summary>
    /// <param name="exception">The exception.</param>
    /// <param name="requestCanceled">Whether the load's own request had been canceled when it threw.</param>
    /// <returns>False only for a cancellation the request asked for.</returns>
    internal static bool IsFailure(Exception exception, bool requestCanceled)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return !(requestCanceled && exception is OperationCanceledException);
    }

    /// <summary>Gets a key's request state.</summary>
    /// <param name="key">The key.</param>
    /// <param name="state">The state when the key has an entry.</param>
    /// <returns>False when the key has no entry.</returns>
    internal bool TryGetState(TKey key, out RequestState state)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            state = entry.State;
            return true;
        }

        state = default;
        return false;
    }

    /// <summary>Requests a key at the end of the pending order unless it already has an entry.</summary>
    /// <param name="key">The key.</param>
    /// <returns>True when a new pending entry was made; false when the request coalesced or the key failed.</returns>
    internal bool Request(TKey key)
    {
        if (!_entries.TryAdd(key, new Entry { State = RequestState.Pending }))
        {
            return false;
        }

        _pending.Enqueue(key);
        return true;
    }

    /// <summary>Keeps only the keys a frame wants, and orders the pending keys as it wants them.</summary>
    /// <param name="wanted">The wanted keys, most wanted first.</param>
    /// <param name="canceled">Receives every loading key that left, whose load the caller cancels.</param>
    internal void Retain(IReadOnlyList<TKey> wanted, ICollection<TKey> canceled)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(canceled);
        _wanted.Clear();
        foreach (var key in wanted)
        {
            _wanted.Add(key);
        }

        _removals.Clear();
        foreach (var (key, entry) in _entries)
        {
            if (entry.State != RequestState.Failed && !_wanted.Contains(key))
            {
                _removals.Add(key);
            }
        }

        foreach (var key in _removals)
        {
            if (_entries.Remove(key, out var entry) && entry.State == RequestState.Loading)
            {
                LoadingCount--;
                canceled.Add(key);
            }
        }

        var dropped = DetachWhere(arrival => !_entries.ContainsKey(arrival.Key));
        _pending.Clear();
        foreach (var key in wanted)
        {
            if (_entries.TryGetValue(key, out var entry) && entry.State == RequestState.Pending)
            {
                _pending.Enqueue(key);
            }
        }

        Release(dropped);
    }

    /// <summary>Hands the next pending key to a worker under a new ticket.</summary>
    /// <param name="key">The key, when one was pending.</param>
    /// <param name="ticket">The load's ticket, which its result must carry.</param>
    /// <returns>False when nothing is pending.</returns>
    internal bool TryStart([MaybeNullWhen(false)] out TKey key, out long ticket)
    {
        while (_pending.TryDequeue(out var next))
        {
            if (!_entries.TryGetValue(next, out var entry) || entry.State != RequestState.Pending)
            {
                continue;
            }

            entry.State = RequestState.Loading;
            entry.Ticket = ++_lastTicket;
            LoadingCount++;
            key = next;
            ticket = entry.Ticket;
            return true;
        }

        key = default;
        ticket = 0;
        return false;
    }

    /// <summary>Accepts a loaded tile into the upload queue while its load is current.</summary>
    /// <param name="key">The key.</param>
    /// <param name="ticket">The load's ticket.</param>
    /// <param name="arrival">The loaded tile.</param>
    /// <returns>False when the load is no longer current, so the tile is dropped.</returns>
    internal bool Arrive(TKey key, long ticket, TArrival arrival)
    {
        if (!IsCurrent(key, ticket, out var entry))
        {
            return false;
        }

        _queued.EnsureCapacity(checked(_queued.Count + 1));
        entry.State = RequestState.Queued;
        LoadingCount--;
        _queued.Add(new KeyValuePair<TKey, TArrival>(key, arrival));
        return true;
    }

    /// <summary>Records a load that threw.</summary>
    /// <param name="key">The key.</param>
    /// <param name="ticket">The load's ticket.</param>
    /// <param name="exception">What it threw.</param>
    /// <param name="requestCanceled">Whether its own request had been canceled when it threw.</param>
    /// <returns>What became of the load.</returns>
    internal LoadOutcome End(TKey key, long ticket, Exception exception, bool requestCanceled)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (!IsCurrent(key, ticket, out var entry))
        {
            return LoadOutcome.Dropped;
        }

        LoadingCount--;
        if (!IsFailure(exception, requestCanceled))
        {
            _entries.Remove(key);
            return LoadOutcome.Canceled;
        }

        entry.State = RequestState.Failed;
        FailedCount++;
        return LoadOutcome.Failed;
    }

    /// <summary>Records a failure outside a load, such as an upload the device refused, whatever the key's state.</summary>
    /// <param name="key">The key.</param>
    /// <returns>False when the key had already failed.</returns>
    internal bool MarkFailed(TKey key)
    {
        List<TArrival>? dropped = null;
        if (_entries.TryGetValue(key, out var entry))
        {
            if (entry.State == RequestState.Failed)
            {
                return false;
            }

            if (entry.State == RequestState.Loading)
            {
                LoadingCount--;
            }
            else if (entry.State == RequestState.Queued)
            {
                dropped = DetachWhere(arrival => EqualityComparer<TKey>.Default.Equals(arrival.Key, key));
            }

            // A pending key stays in the pending order; TryStart skips every key that is no longer pending.
            entry.State = RequestState.Failed;
        }
        else
        {
            _entries.Add(key, new Entry { State = RequestState.Failed });
        }

        FailedCount++;
        Release(dropped);
        return true;
    }

    /// <summary>Takes the oldest queued arrivals for upload; their keys leave the table.</summary>
    /// <param name="count">The non-negative most arrivals to take.</param>
    /// <param name="destination">Receives the arrivals, oldest first.</param>
    /// <returns>The number taken.</returns>
    internal int Dequeue(int count, List<KeyValuePair<TKey, TArrival>> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentNullException.ThrowIfNull(destination);
        if (ReferenceEquals(destination, _queued))
        {
            throw new ArgumentException("The destination aliases the queue.", nameof(destination));
        }

        var taken = Math.Min(count, _queued.Count);
        // Concrete List.Add cannot invoke a user callback; reserve before any ownership transfer.
        destination.EnsureCapacity(checked(destination.Count + taken));
        for (var index = 0; index < taken; index++)
        {
            var item = _queued[0];
            destination.Add(item);
            _entries.Remove(item.Key);
            _queued.RemoveAt(0);
        }

        return taken;
    }

    /// <summary>Deactivates: every pending and loading entry and every queued arrival leaves; failures stay.</summary>
    /// <param name="canceled">Receives every loading key, whose load the caller cancels.</param>
    internal void CancelAll(ICollection<TKey> canceled)
    {
        Release(CancelAllCore(canceled, false));
    }

    /// <summary>Clears pending, loading and queued state, returning detached arrivals for later release.</summary>
    /// <param name="canceled">Receives loading keys whose actual worker cancellation remains the caller's responsibility.</param>
    /// <param name="clearFailures">True to clear failed entries and their count; false preserves them.</param>
    /// <returns>
    ///     Detached arrivals requiring the registered release callback, or null when there are none or no callback is
    ///     registered.
    /// </returns>
    /// <exception cref="ArgumentNullException">The canceled-key destination is null.</exception>
    /// <remarks>
    ///     No cancellation or release callbacks are invoked here; callers release the returned arrivals after committing
    ///     state.
    /// </remarks>
    private List<TArrival>? CancelAllCore(ICollection<TKey> canceled, bool clearFailures)
    {
        ArgumentNullException.ThrowIfNull(canceled);
        _removals.Clear();
        foreach (var (key, entry) in _entries)
        {
            if (entry.State != RequestState.Failed)
            {
                _removals.Add(key);
            }

            if (entry.State == RequestState.Loading)
            {
                canceled.Add(key);
            }
        }

        foreach (var key in _removals)
        {
            _entries.Remove(key);
        }

        _pending.Clear();
        var dropped = DetachWhere(static _ => true);
        LoadingCount = 0;
        if (clearFailures)
        {
            _entries.Clear();
            FailedCount = 0;
        }

        return dropped;
    }

    /// <summary>Moves to a content generation: when it differs, everything leaves, failures included.</summary>
    /// <param name="generation">The source's current generation.</param>
    /// <param name="canceled">Receives every loading key, whose load the caller cancels.</param>
    /// <returns>True when the generation changed.</returns>
    internal bool SetGeneration(long generation, ICollection<TKey> canceled)
    {
        if (generation == Generation)
        {
            return false;
        }

        var dropped = CancelAllCore(canceled, true);
        Generation = generation;
        Release(dropped);
        return true;
    }

    /// <summary>Removes matching queued arrivals without invoking their release callback or changing request entries.</summary>
    /// <param name="match">The predicate evaluated from the newest queued arrival to the oldest.</param>
    /// <returns>Detached arrivals in reverse queue order when a release callback exists; otherwise null.</returns>
    /// <remarks>The caller receives responsibility for releasing returned arrivals after its remaining state changes.</remarks>
    private List<TArrival>? DetachWhere(Predicate<KeyValuePair<TKey, TArrival>> match)
    {
        List<TArrival>? dropped = null;
        for (var index = _queued.Count - 1; index >= 0; index--)
        {
            var item = _queued[index];
            if (!match(item))
            {
                continue;
            }

            if (_release is not null)
            {
                (dropped ??= []).Add(item.Value);
            }

            _queued.RemoveAt(index);
        }

        return dropped;
    }

    /// <summary>Attempts the registered release callback for each detached arrival, counting failures and continuing.</summary>
    /// <param name="dropped">The borrowed list of arrivals to release, or null for no work.</param>
    /// <remarks>Call only after state changes and detachments are committed, because external callbacks may reenter the table.</remarks>
    private void Release(List<TArrival>? dropped)
    {
        if (dropped is null)
        {
            return;
        }

        // State and all removals are committed before any fallible/reentrant external callback.
        foreach (var arrival in dropped)
        {
            try
            {
                _release!(arrival);
            }
            catch (Exception)
            {
                ReleaseFailures++;
            }
        }
    }

    /// <summary>Finds a loading entry under a ticket.</summary>
    /// <param name="key">The key.</param>
    /// <param name="ticket">The ticket.</param>
    /// <param name="entry">The entry when current.</param>
    /// <returns>True when the key is loading under that ticket.</returns>
    private bool IsCurrent(TKey key, long ticket, [MaybeNullWhen(false)] out Entry entry)
    {
        return _entries.TryGetValue(key, out entry) && entry.State == RequestState.Loading && entry.Ticket == ticket;
    }

    /// <summary>The request state of a key with an entry.</summary>
    internal enum RequestState
    {
        /// <summary>Requested and waiting for a worker.</summary>
        Pending,

        /// <summary>Held by a worker under a ticket.</summary>
        Loading,

        /// <summary>Loaded and waiting for an upload tick.</summary>
        Queued,

        /// <summary>Failed; not requested again until the generation changes.</summary>
        Failed
    }

    /// <summary>What became of a load that threw.</summary>
    internal enum LoadOutcome
    {
        /// <summary>The load was no longer current (canceled, retired or superseded); nothing changed.</summary>
        Dropped,

        /// <summary>The load observed its own cancellation; the key left the table and may be requested again.</summary>
        Canceled,

        /// <summary>The load failed; the key is recorded as failed.</summary>
        Failed
    }

    /// <summary>One key's request.</summary>
    private sealed class Entry
    {
        /// <summary>Gets or sets the request state.</summary>
        internal RequestState State { get; set; }

        /// <summary>Gets or sets the ticket of the load holding the key, while loading.</summary>
        internal long Ticket { get; set; }
    }
}
