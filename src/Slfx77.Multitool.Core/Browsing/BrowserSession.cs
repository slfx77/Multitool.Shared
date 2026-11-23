using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Owns the source shared by one window's browsing panes.</summary>
public sealed class BrowserSession : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly HashSet<BrowserSnapshot> _pendingRetirements = [];
    private BrowserSnapshot? _current;
    private Task? _disposal;
    private bool _disposed;
    private long _generation;

    /// <summary>The currently published snapshot, or null before opening a source.</summary>
    public BrowserSnapshot? Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>Retires the window's source while allowing outstanding leases to finish.</summary>
    /// <returns>The shared cancellation and cleanup attempt; failed cleanup can be retried by disposing again.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource? start = null;
        Task attempt;
        lock (_gate)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_current is not null)
                {
                    _pendingRetirements.Add(_current);
                    _current = null;
                }
            }

            if (_disposal is null || _disposal.IsFaulted || _disposal.IsCanceled)
            {
                start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _disposal = start.Task;
            }

            attempt = _disposal;
        }

        if (start is not null)
        {
            _ = CompleteDisposalAsync(start);
        }

        return new ValueTask(attempt);
    }

    /// <summary>Publishes an already opened source and retires the previous source.</summary>
    /// <param name="source">A newly owned source; ownership transfers on publication.</param>
    /// <param name="cancellationToken">Cancels before publication.</param>
    /// <returns>Completion of cancellation and any immediately available cleanup.</returns>
    public async ValueTask ReplaceAsync(IAssetSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();
            if (ReferenceEquals(_current?.Source, source)
                || _pendingRetirements.Any(snapshot => ReferenceEquals(snapshot.Source, source)))
            {
                throw new ArgumentException("A published source cannot be transferred twice.", nameof(source));
            }

            var previous = _current;
            _current = new BrowserSnapshot(checked(++_generation), source);
            if (previous is not null)
            {
                _pendingRetirements.Add(previous);
            }
        }

        await RetirePendingAsync().ConfigureAwait(false);
    }

    /// <summary>Completes the already published session-disposal attempt after visiting every retained source.</summary>
    /// <param name="completion">The marker joined by overlapping disposal calls.</param>
    /// <returns>Completion after reporting success or a retryable failure to all callers.</returns>
    private async Task CompleteDisposalAsync(TaskCompletionSource completion)
    {
        try
        {
            await RetirePendingAsync().ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Starts cancellation for every pending generation before awaiting any source's cleanup.</summary>
    /// <returns>Completion after all captured attempts settle; failed snapshots remain owned for the next retry.</returns>
    private async Task RetirePendingAsync()
    {
        BrowserSnapshot[] pending;
        lock (_gate)
        {
            pending = [.. _pendingRetirements];
        }

        var failures = await Task.WhenAll(pending.Select(RetireOneAsync)).ConfigureAwait(false);
        var errors = failures.OfType<Exception>().ToArray();
        if (errors.Length == 1)
        {
            ExceptionDispatchInfo.Throw(errors[0]);
        }

        if (errors.Length > 1)
        {
            throw new AggregateException("Browser session retirement failed.", errors);
        }
    }

    /// <summary>Retires one original generation without losing its cleanup handle when a callback or source fails.</summary>
    /// <param name="snapshot">A previously published source owned by the pending-retirement set.</param>
    /// <returns>Null after successful retirement, or the original error while retaining ownership.</returns>
    private async Task<Exception?> RetireOneAsync(BrowserSnapshot snapshot)
    {
        try
        {
            await snapshot.RetireAsync().ConfigureAwait(false);
            lock (_gate)
            {
                _pendingRetirements.Remove(snapshot);
            }

            return null;
        }
        catch (Exception error)
        {
            return error;
        }
    }

    /// <summary>Atomically retains the current source.</summary>
    /// <returns>A current-source lease, or null when no source is open.</returns>
    public BrowserLease? AcquireCurrent()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _current?.AcquireLease();
        }
    }

    /// <summary>Tests whether a result still belongs to the published source.</summary>
    /// <param name="snapshot">The snapshot used to compute the result.</param>
    /// <returns>Whether the snapshot is still current.</returns>
    public bool IsCurrent(BrowserSnapshot snapshot)
    {
        lock (_gate)
        {
            return !_disposed && ReferenceEquals(_current, snapshot);
        }
    }
}
