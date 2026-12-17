namespace Slfx77.Multitool.Core.Browsing;

/// <summary>
///     Runs bounded background work newest first, or in a caller's rank order, and drains active work before disposal.
/// </summary>
/// <typeparam name="T">A request whose result will be published by the caller.</typeparam>
/// <remarks>
///     Without a rank, the newest waiting request is served next and a full queue discards its oldest request. With a
///     rank, the lowest-ranked waiting request is served next, the newest among equal ranks, and a full queue discards
///     its worst-ranked request, the oldest among equals. Every eighth turn of a ranked worker serves the request that
///     has waited longest instead, once it has waited more than 64 turns, so no request waits forever behind
///     better-ranked work.
/// </remarks>
public sealed class NewestFirstWorker<T> : IDisposable, IAsyncDisposable
{
    /// <summary>On turns that are a multiple of this, a ranked worker may serve its longest-waiting request.</summary>
    internal const int AgingInterval = 8;

    /// <summary>The number of turns a request must wait before an aging turn serves it ahead of its rank.</summary>
    internal const int AgingPatience = 64;

    private static readonly AsyncLocal<WorkerScope?> CurrentWorker = new();

    private readonly CancellationTokenSource _cancellation = new();
    private readonly int _capacity;
    private readonly Action<T>? _discard;
    private readonly Lock _gate = new();
    private readonly LinkedList<(T Request, long Arrival)> _pending = new();
    private readonly Func<T, CancellationToken, ValueTask> _process;
    private readonly Func<T, long>? _rank;
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _worker;
    private int _cancellationThreadId;
    private int _disposed;
    private long _failures;
    private int _inFlight;
    private string? _lastError;
    private int _pendingCount;
    private long _processed;
    private int _stopping;
    private long _turns;
    private int _workerThreadId;

    /// <summary>Starts a dedicated worker whose callbacks never wait on the UI dispatcher.</summary>
    /// <param name="process">Processes a dequeued request and observes cancellation.</param>
    /// <param name="capacity">
    ///     Maximum number of waiting requests. When full, the oldest waiting request is discarded; with a rank, the
    ///     worst-ranked of the waiting requests and the newcomer is discarded, the oldest among equals.
    /// </param>
    /// <param name="discard">Resets caller state for requests discarded before processing.</param>
    /// <param name="rank">
    ///     Optional service order: a lower rank is served sooner and equal ranks newest first. Every waiting request's
    ///     rank is read again on each turn, so a request's place may change while it waits. The callback runs inside
    ///     the queue lock on the enqueuing and worker threads; it must be fast and must not block or call this worker.
    ///     Null keeps plain newest-first order.
    /// </param>
    public NewestFirstWorker(Action<T, CancellationToken> process, int capacity = 256, Action<T>? discard = null,
        Func<T, long>? rank = null)
        : this(WrapSynchronous(process), capacity, discard, rank, dedicatedThread: true)
    {
    }

    /// <summary>Starts a worker that retains its processing slot until each asynchronous callback finishes.</summary>
    /// <param name="process">Processes a dequeued request and observes cancellation.</param>
    /// <param name="capacity">Maximum number of waiting requests.</param>
    /// <param name="discard">Resets caller state for discarded requests.</param>
    /// <param name="rank">Optional priority with the same ordering as the synchronous constructor.</param>
    /// <returns>The running worker.</returns>
    public static NewestFirstWorker<T> CreateAsync(Func<T, CancellationToken, ValueTask> process, int capacity = 256,
        Action<T>? discard = null, Func<T, long>? rank = null)
    {
        ArgumentNullException.ThrowIfNull(process);
        return new NewestFirstWorker<T>(process, capacity, discard, rank, dedicatedThread: false);
    }

    private NewestFirstWorker(Func<T, CancellationToken, ValueTask> process, int capacity, Action<T>? discard,
        Func<T, long>? rank, bool dedicatedThread)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _process = process;
        _capacity = capacity;
        _discard = discard;
        _rank = rank;
        CancellationToken = _cancellation.Token;
        _worker = dedicatedThread
            ? Task.Factory.StartNew(() => RunAsync(dedicatedThread: true), CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap()
            : Task.Run(() => RunAsync(dedicatedThread: false));
    }

    private static Func<T, CancellationToken, ValueTask> WrapSynchronous(Action<T, CancellationToken> process)
    {
        ArgumentNullException.ThrowIfNull(process);
        return (request, token) =>
        {
            process(request, token);
            return ValueTask.CompletedTask;
        };
    }

    /// <summary>The retained token remains readable after shutdown.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>The current number of waiting requests.</summary>
    public int PendingCount => Volatile.Read(ref _pendingCount);

    /// <summary>One while a request callback is running, otherwise zero.</summary>
    public int InFlight => Volatile.Read(ref _inFlight);

    /// <summary>The number of request callbacks completed successfully.</summary>
    public long Processed => Interlocked.Read(ref _processed);

    /// <summary>The number of callback failures, including discard, cancellation and rank callbacks.</summary>
    public long Failures => Interlocked.Read(ref _failures);

    /// <summary>The most recent callback error without retaining its exception object graph.</summary>
    public string? LastError => Volatile.Read(ref _lastError);

    /// <summary>Cancels waiting work and asynchronously drains the active callback.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        ThrowIfSelfDisposal();
        Stop();
        await _stopped.Task.ConfigureAwait(false);
        await _worker.ConfigureAwait(false);
        ReleaseResources();
    }

    /// <summary>Cancels waiting work and blocks until the active callback releases its source.</summary>
    public void Dispose()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        ThrowIfSelfDisposal();
        Stop();
        _stopped.Task.GetAwaiter().GetResult();
        _worker.GetAwaiter().GetResult();
        ReleaseResources();
    }

    /// <summary>Queues a request; a full queue discards its oldest or, with a rank, its worst-ranked request.</summary>
    /// <param name="request">The newly visible request.</param>
    /// <returns>
    ///     False after shutdown; the caller retains responsibility for rejected requests. True when the request was
    ///     queued, and also when a full ranked queue discarded the request itself because it ranks below every waiting
    ///     request; the discard callback then resets it as it resets an evicted request.
    /// </returns>
    public bool Enqueue(T request)
    {
        T? evicted = default;
        var hasEvicted = false;
        lock (_gate)
        {
            if (_stopping != 0)
            {
                return false;
            }

            var admitted = true;
            if (_pending.Count == _capacity)
            {
                hasEvicted = true;
                if (SelectEviction(request) is { } victim)
                {
                    evicted = victim.Value.Request;
                    _pending.Remove(victim);
                }
                else
                {
                    evicted = request;
                    admitted = false;
                }
            }

            if (admitted)
            {
                _pending.AddFirst((request, _turns));
                Volatile.Write(ref _pendingCount, _pending.Count);
                if (_signal.CurrentCount == 0)
                {
                    _signal.Release();
                }
            }
        }

        if (hasEvicted)
        {
            Discard(evicted!);
        }

        return true;
    }

    /// <summary>Stops accepting requests and signals cancellation without waiting for the active callback.</summary>
    /// <remarks>The owner must still dispose the worker before releasing its source.</remarks>
    public void Cancel()
    {
        Stop();
    }

    /// <summary>Publishes shutdown before invoking cancellation callbacks outside the queue lock.</summary>
    private void Stop()
    {
        lock (_gate)
        {
            if (_stopping != 0)
            {
                return;
            }

            _stopping = 1;
        }

        Volatile.Write(ref _cancellationThreadId, Environment.CurrentManagedThreadId);
        try
        {
            _cancellation.Cancel();
        }
        catch (AggregateException exception)
        {
            RecordFailure(exception);
        }
        finally
        {
            Volatile.Write(ref _cancellationThreadId, 0);
            _stopped.TrySetResult();
        }
    }

    /// <summary>Rejects callback self-disposal instead of waiting for the calling callback to finish itself.</summary>
    private void ThrowIfSelfDisposal()
    {
        var caller = Environment.CurrentManagedThreadId;
        if (caller == Volatile.Read(ref _workerThreadId) || caller == Volatile.Read(ref _cancellationThreadId) ||
            CurrentWorker.Value?.Owns(this) == true)
        {
            throw new InvalidOperationException("A worker or cancellation callback cannot dispose its own worker.");
        }
    }

    /// <summary>Releases synchronization objects exactly once after all source access has stopped.</summary>
    private void ReleaseResources()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _signal.Dispose();
        _cancellation.Dispose();
    }

    /// <summary>Processes the next request of each turn and reports faults without abandoning later requests.</summary>
    private async Task RunAsync(bool dedicatedThread)
    {
        WorkerScope? scope = null;
        if (dedicatedThread)
        {
            Volatile.Write(ref _workerThreadId, Environment.CurrentManagedThreadId);
        }
        else
        {
            scope = new WorkerScope(this);
            CurrentWorker.Value = scope;
        }

        try
        {
            while (!CancellationToken.IsCancellationRequested)
            {
                T request;
                bool found;
                lock (_gate)
                {
                    found = TryTakeNext(out request);
                }

                if (!found)
                {
                    if (dedicatedThread)
                    {
                        _signal.Wait(CancellationToken);
                    }
                    else
                    {
                        await _signal.WaitAsync(CancellationToken).ConfigureAwait(false);
                    }

                    continue;
                }

                Volatile.Write(ref _inFlight, 1);
                try
                {
                    CancellationToken.ThrowIfCancellationRequested();
                    await _process(request, CancellationToken).ConfigureAwait(false);
                    Interlocked.Increment(ref _processed);
                }
                catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
                {
                    Discard(request);
                }
                catch (Exception exception)
                {
                    RecordFailure(exception);
                    Discard(request);
                }
                finally
                {
                    Volatile.Write(ref _inFlight, 0);
                }
            }
        }
        catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            T[] discarded;
            lock (_gate)
            {
                discarded = _pending.Select(static waiting => waiting.Request).ToArray();
                _pending.Clear();
                Volatile.Write(ref _pendingCount, 0);
            }

            foreach (var request in discarded)
            {
                Discard(request);
            }

            scope?.Finish();
            Volatile.Write(ref _workerThreadId, 0);
        }
    }

    // Keep callback self-disposal detectable across awaits without retaining the worker in child tasks after exit.
    private sealed class WorkerScope(NewestFirstWorker<T> owner)
    {
        private NewestFirstWorker<T>? _owner = owner;

        public bool Owns(NewestFirstWorker<T> worker) => ReferenceEquals(Volatile.Read(ref _owner), worker);

        public void Finish() => Volatile.Write(ref _owner, null);
    }

    /// <summary>Removes the request this turn serves, or reports that none is waiting.</summary>
    /// <param name="request">The request to process, or the default value when none is waiting.</param>
    /// <returns>Whether a request was waiting.</returns>
    /// <remarks>Called inside the queue lock. A ranked turn reads every waiting request's rank once.</remarks>
    private bool TryTakeNext(out T request)
    {
        if (_pending.First is not { } newest)
        {
            request = default!;
            return false;
        }

        var turn = ++_turns;
        var next = _rank is null ? newest : SelectRanked(newest, turn);
        request = next.Value.Request;
        _pending.Remove(next);
        Volatile.Write(ref _pendingCount, _pending.Count);
        return true;
    }

    /// <summary>Chooses the best-ranked request, the newest among equals, or on an aging turn the oldest.</summary>
    /// <param name="newest">The newest waiting request, where the scan starts.</param>
    /// <param name="turn">The number of this turn, counted from one.</param>
    /// <returns>The waiting request this turn serves.</returns>
    /// <remarks>
    ///     An aging turn serves the oldest request only when it arrived more than <see cref="AgingPatience" /> turns
    ///     ago, so work in a fresh view is served strictly by rank first.
    /// </remarks>
    private LinkedListNode<(T Request, long Arrival)> SelectRanked(LinkedListNode<(T Request, long Arrival)> newest,
        long turn)
    {
        var oldest = _pending.Last!;
        if (turn % AgingInterval == 0 && turn - oldest.Value.Arrival > AgingPatience)
        {
            return oldest;
        }

        var best = newest;
        var bestRank = Rank(newest.Value.Request);
        for (var node = newest.Next; node is not null; node = node.Next)
        {
            var rank = Rank(node.Value.Request);
            if (rank < bestRank)
            {
                bestRank = rank;
                best = node;
            }
        }

        return best;
    }

    /// <summary>Chooses the request a full queue discards, or null when the newcomer itself ranks worst.</summary>
    /// <param name="incoming">The request being queued.</param>
    /// <returns>
    ///     The oldest waiting request without a rank; with a rank the worst-ranked waiting request, the oldest among
    ///     equals, or null when the newcomer ranks below every waiting request.
    /// </returns>
    /// <remarks>Called inside the queue lock with a full queue, so at least one request is waiting.</remarks>
    private LinkedListNode<(T Request, long Arrival)>? SelectEviction(T incoming)
    {
        var victim = _pending.Last!;
        if (_rank is null)
        {
            return victim;
        }

        var worst = Rank(victim.Value.Request);
        for (var node = victim.Previous; node is not null; node = node.Previous)
        {
            var rank = Rank(node.Value.Request);
            if (rank > worst)
            {
                worst = rank;
                victim = node;
            }
        }

        return Rank(incoming) > worst ? null : victim;
    }

    /// <summary>Reads a request's rank without letting a faulty rank callback stop the queue.</summary>
    /// <param name="request">A waiting or incoming request.</param>
    /// <returns>The callback's rank, or the worst rank after a recorded failure.</returns>
    private long Rank(T request)
    {
        try
        {
            return _rank!(request);
        }
        catch (Exception exception)
        {
            RecordFailure(exception);
            return long.MaxValue;
        }
    }

    /// <summary>Invokes the optional reset callback without letting one faulty reset end the worker.</summary>
    private void Discard(T request)
    {
        try
        {
            _discard?.Invoke(request);
        }
        catch (Exception exception)
        {
            RecordFailure(exception);
        }
    }

    /// <summary>Records an isolated callback failure for the application's diagnostics adapter.</summary>
    private void RecordFailure(Exception exception)
    {
        Interlocked.Increment(ref _failures);
        Volatile.Write(ref _lastError, exception.Message);
    }
}
