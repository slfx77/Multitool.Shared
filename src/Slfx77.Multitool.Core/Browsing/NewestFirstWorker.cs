namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Runs bounded background work in newest-first order and drains active work before disposal.</summary>
/// <typeparam name="T">A request whose result will be published by the caller.</typeparam>
public sealed class NewestFirstWorker<T> : IDisposable, IAsyncDisposable
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly int _capacity;
    private readonly Action<T>? _discard;
    private readonly Lock _gate = new();
    private readonly LinkedList<T> _pending = new();
    private readonly Action<T, CancellationToken> _process;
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
    private int _workerThreadId;

    /// <summary>Starts a dedicated worker whose callbacks never wait on the UI dispatcher.</summary>
    /// <param name="process">Processes a dequeued request and observes cancellation.</param>
    /// <param name="capacity">Maximum number of waiting requests; the oldest waiting request is discarded when full.</param>
    /// <param name="discard">Resets caller state for requests discarded before processing.</param>
    public NewestFirstWorker(Action<T, CancellationToken> process, int capacity = 256, Action<T>? discard = null)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _process = process;
        _capacity = capacity;
        _discard = discard;
        CancellationToken = _cancellation.Token;
        _worker = Task.Factory.StartNew(Run, CancellationToken.None, TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }

    /// <summary>The retained token remains readable after shutdown.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>The current number of waiting requests.</summary>
    public int PendingCount => Volatile.Read(ref _pendingCount);

    /// <summary>One while a request callback is running, otherwise zero.</summary>
    public int InFlight => Volatile.Read(ref _inFlight);

    /// <summary>The number of request callbacks completed successfully.</summary>
    public long Processed => Interlocked.Read(ref _processed);

    /// <summary>The number of callback failures, including discard and cancellation callbacks.</summary>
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

    /// <summary>Queues a request, evicting the oldest waiting request when capacity is reached.</summary>
    /// <param name="request">The newly visible request.</param>
    /// <returns>False after shutdown; the caller retains responsibility for rejected requests.</returns>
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

            if (_pending.Count == _capacity)
            {
                evicted = _pending.Last!.Value;
                _pending.RemoveLast();
                hasEvicted = true;
            }

            _pending.AddFirst(request);
            Volatile.Write(ref _pendingCount, _pending.Count);
            if (_signal.CurrentCount == 0)
            {
                _signal.Release();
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
        if (caller == Volatile.Read(ref _workerThreadId) || caller == Volatile.Read(ref _cancellationThreadId))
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

    /// <summary>Processes newest requests and reports faults without abandoning later requests.</summary>
    private void Run()
    {
        Volatile.Write(ref _workerThreadId, Environment.CurrentManagedThreadId);
        try
        {
            while (!CancellationToken.IsCancellationRequested)
            {
                T? request = default;
                var found = false;
                lock (_gate)
                {
                    if (_pending.First is { } next)
                    {
                        request = next.Value;
                        _pending.RemoveFirst();
                        Volatile.Write(ref _pendingCount, _pending.Count);
                        found = true;
                    }
                }

                if (!found)
                {
                    _signal.Wait(CancellationToken);
                    continue;
                }

                Volatile.Write(ref _inFlight, 1);
                try
                {
                    CancellationToken.ThrowIfCancellationRequested();
                    _process(request!, CancellationToken);
                    Interlocked.Increment(ref _processed);
                }
                catch (OperationCanceledException) when (CancellationToken.IsCancellationRequested)
                {
                    Discard(request!);
                }
                catch (Exception exception)
                {
                    RecordFailure(exception);
                    Discard(request!);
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
                discarded = _pending.ToArray();
                _pending.Clear();
                Volatile.Write(ref _pendingCount, 0);
            }

            foreach (var request in discarded)
            {
                Discard(request);
            }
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
