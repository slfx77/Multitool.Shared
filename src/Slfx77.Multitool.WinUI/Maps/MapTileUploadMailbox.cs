// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Atomic request retirement, completion ownership and bounded worker/dispatch reservations.</summary>
/// <remarks>Dispatcher closures capture only a Request identity, never its completion or pixels.</remarks>
internal sealed class MapTileUploadMailbox<TKey, TArrival> where TKey : notnull where TArrival : class, IDisposable
{
    private readonly Dictionary<Request, State> _entries = [];
    private readonly object _gate = new();
    private long _cancellationFailures;
    private long _releaseFailures;
    private int _workers;

    /// <summary>Gets scheduled/running workers, across retired epochs.</summary>
    internal int Workers
    {
        get
        {
            lock (_gate)
            {
                return _workers;
            }
        }
    }

    /// <summary>Gets reservations, including completed but undelivered arrivals.</summary>
    internal int Reservations
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    /// <summary>Gets pending owned completion count.</summary>
    internal int Pending
    {
        get
        {
            lock (_gate)
            {
                return _entries.Values.Count(s => s.Completion is not null);
            }
        }
    }

    /// <summary>Gets persistent failed external owner-release attempts.</summary>
    internal long ReleaseFailures
    {
        get
        {
            lock (_gate)
            {
                return _releaseFailures;
            }
        }
    }

    /// <summary>Gets persistent failed external cancellation callbacks.</summary>
    internal long CancellationFailures
    {
        get
        {
            lock (_gate)
            {
                return _cancellationFailures;
            }
        }
    }

    /// <summary>Reserves both actual work and completion admission before dispatch.</summary>
    internal bool TryStart(object context, TKey key, long ticket, int maximum, out Request? request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        lock (_gate)
        {
            if (_workers >= maximum || _entries.Count >= maximum || _entries.Any(pair =>
                    !pair.Value.Retired && ReferenceEquals(pair.Key.Context, context) &&
                    EqualityComparer<TKey>.Default.Equals(pair.Key.Key, key)))
            {
                request = null;
                return false;
            }

            request = new Request(context, key, ticket);
            _entries.Add(request, new State());
            _workers++;
            return true;
        }
    }

    /// <summary>Transfers completion ownership only when the exact ticket has not retired.</summary>
    /// <returns>False leaves any arrival owned by the caller.</returns>
    internal bool Register(Request request, TArrival? arrival, Exception? error, bool canceled)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(request, out var state) || state.Retired || state.Terminal ||
                state.Registered)
            {
                return false;
            }

            state.Completion = new Completion(arrival, error, canceled);
            state.Registered = true;
            return true;
        }
    }

    /// <summary>Claims one completion on the UI thread; Complete must follow after handoff or release.</summary>
    internal bool TryClaim(Request request, out Completion? completion)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(request, out var state) || state.Retired || state.Terminal ||
                state.Completion is null)
            {
                completion = null;
                return false;
            }

            completion = state.Completion;
            state.Completion = null;
            state.Claimed = true;
            return true;
        }
    }

    /// <summary>Ends UI ownership after a completed handoff or terminal release.</summary>
    internal void Complete(Request request)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(request, out var state))
            {
                return;
            }

            state.Terminal = true;
            Settle(request, state);
        }
    }

    /// <summary>Ends actual work only after the worker has released all local owners and allocator capability.</summary>
    internal void WorkerFinished(Request request)
    {
        bool dispose;
        lock (_gate)
        {
            if (!_entries.TryGetValue(request, out var state) || !state.WorkerActive)
            {
                return;
            }

            state.WorkerActive = false;
            _workers--;
            dispose = TakeCancellationForDisposal(state);
            Settle(request, state);
        }

        if (dispose)
        {
            request.Cancellation.Dispose();
        }
    }

    /// <summary>Rejects late registration atomically; releases a detached completion outside locks.</summary>
    internal void Retire(Request request)
    {
        RetireRequests([request]);
    }

    /// <summary>Retires the supplied tickets before releasing their unclaimed completions and requesting cancellation.</summary>
    /// <param name="requests">Borrowed request identities; absent or already-retired tickets are ignored.</param>
    /// <remarks>
    ///     All payloads are detached under the lock before external release or cancellation callbacks run outside it.
    ///     Claimed arrivals remain with their claiming callbacks. Cancellation failures are counted, and running workers
    ///     retain
    ///     their reservations until cleanup finishes; this method does not wait for them.
    /// </remarks>
    private void RetireRequests(Request[] requests)
    {
        var detached = new List<(Request Request, TArrival? Arrival, bool Complete, bool Cancel)>(requests.Length);
        lock (_gate)
        {
            foreach (var request in requests)
            {
                if (!_entries.TryGetValue(request, out var state) || state.Retired)
                {
                    continue;
                }

                state.Retired = true;
                state.Canceling = state.WorkerActive;
                detached.Add((request, state.Completion?.Arrival, !state.Claimed, state.Canceling));
                state.Completion = null;
            }
        }

        // Every ticket is retired and every payload detached before any callback can reenter.
        foreach (var item in detached)
        {
            Release(item.Arrival);
            if (item.Cancel)
            {
                try
                {
                    item.Request.Cancellation.Cancel();
                }
                catch (Exception)
                {
                    lock (_gate)
                    {
                        _cancellationFailures++;
                    }
                }
                finally
                {
                    bool dispose;
                    lock (_gate)
                    {
                        var state = _entries[item.Request]; // Canceling retains R and this state.
                        state.Canceling = false;
                        dispose = TakeCancellationForDisposal(state);
                        Settle(item.Request, state);
                    }

                    if (dispose)
                    {
                        item.Request.Cancellation.Dispose();
                    }
                }
            }

            if (item.Complete)
            {
                Complete(item.Request);
            }
        }
    }

    /// <summary>Retires every outstanding ticket; running producers keep both permits until final cleanup.</summary>
    internal void RetireAll()
    {
        Request[] requests;
        lock (_gate)
        {
            requests = [.. _entries.Keys];
        }

        RetireRequests(requests);
    }

    /// <summary>Releases outside locks; a failed release remains visible after queues empty.</summary>
    internal void Release(TArrival? arrival)
    {
        try
        {
            arrival?.Dispose();
        }
        catch (Exception)
        {
            lock (_gate)
            {
                _releaseFailures++;
            }
        }
    }

    /// <summary>Removes a reservation only after UI ownership, worker execution and cancellation callbacks have ended.</summary>
    /// <param name="request">The exact reservation identity to remove when fully settled.</param>
    /// <param name="state">Its state, inspected while the caller holds the mailbox lock.</param>
    /// <remarks>Does not release an arrival or dispose the request's cancellation source.</remarks>
    private void Settle(Request request, State state)
    {
        // Both sides must finish. In particular an early UI callback cannot release R while W is still held.
        if (state.Terminal && !state.WorkerActive && !state.Canceling)
        {
            _entries.Remove(request);
        }
    }

    /// <summary>Claims the single cancellation-source disposal after its worker and cancellation callbacks have finished.</summary>
    /// <param name="state">The request state; the caller must hold the mailbox lock.</param>
    /// <returns>True when the caller must dispose the source outside the lock; false while active or already claimed.</returns>
    private static bool TakeCancellationForDisposal(State state)
    {
        if (state.WorkerActive || state.Canceling || state.CancellationDisposed)
        {
            return false;
        }

        state.CancellationDisposed = true;
        return true;
    }

    /// <summary>A completion's non-owning identity, safe to capture in a dispatcher callback.</summary>
    internal sealed class Request
    {
        /// <summary>Records a request identity with a cancellation source whose retirement is managed by the mailbox.</summary>
        /// <param name="context">The borrowed context identity compared by reference; the request does not dispose it.</param>
        /// <param name="key">The tile key within that context.</param>
        /// <param name="ticket">The issuing request table's ticket.</param>
        internal Request(object context, TKey key, long ticket)
        {
            Context = context;
            Key = key;
            Ticket = ticket;
        }

        internal object Context { get; }
        internal TKey Key { get; }
        internal long Ticket { get; }
        internal CancellationTokenSource Cancellation { get; } = new();

        /// <summary>Gets the worker's cancellation token while the mailbox-owned source remains undisposed.</summary>
        /// <exception cref="ObjectDisposedException">The request's cancellation source has already been disposed.</exception>
        internal CancellationToken Token => Cancellation.Token;
    }

    /// <summary>Owned by mailbox until claim, then by the claiming callback until handoff or release.</summary>
    internal sealed record Completion(TArrival? Arrival, Exception? Error, bool Canceled);

    private sealed class State
    {
        internal bool WorkerActive { get; set; } = true;
        internal bool Retired { get; set; }
        internal bool Registered { get; set; }
        internal bool Claimed { get; set; }
        internal bool Terminal { get; set; }
        internal bool Canceling { get; set; }
        internal bool CancellationDisposed { get; set; }
        internal Completion? Completion { get; set; }
    }
}
