using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>One immutable source generation with reference-counted resource ownership.</summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification =
        "The session and leases release ownership through RetireAsync/ReleaseAsync; public disposal would invalidate active readers.")]
public sealed class BrowserSnapshot
{
    private readonly CancellationTokenSource _cancellation = new();
    private readonly object _gate = new();
    private Task? _cleanup;
    private int _leaseCount;
    private bool _retired;
    private Task? _retirement;
    private bool _rootReleased;
    private bool _rootRetiresSource;

    /// <summary>Creates the session's initial ownership reference.</summary>
    internal BrowserSnapshot(long generation, IAssetSource source)
    {
        Generation = generation;
        Source = source;
        CancellationToken = _cancellation.Token;
    }

    /// <summary>The monotonically increasing session generation.</summary>
    public long Generation { get; }

    /// <summary>The source owned by this snapshot.</summary>
    public IAssetSource Source { get; }

    /// <summary>Cancels browsing work when the source is replaced or the window closes.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Retains this source for work that may outlive the current pane.</summary>
    /// <returns>A lease whose disposal releases ownership.</returns>
    /// <exception cref="InvalidOperationException">The snapshot has already been replaced.</exception>
    public BrowserLease AcquireLease()
    {
        lock (_gate)
        {
            if (_retired)
            {
                throw new InvalidOperationException("Cannot acquire a retired source snapshot.");
            }

            var lease = new BrowserLease(this);
            _leaseCount = checked(_leaseCount + 1);
            return lease;
        }
    }

    /// <summary>Closes admission, drains cancellation, and releases the session reference exactly once.</summary>
    /// <returns>The shared retirement attempt; a failed root-owned cleanup remains retryable.</returns>
    internal ValueTask RetireAsync()
    {
        TaskCompletionSource? start = null;
        Task attempt;
        lock (_gate)
        {
            _retired = true;
            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
            {
                start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _retirement = start.Task;
            }

            attempt = _retirement;
        }

        if (start is not null)
        {
            _ = CompleteRetirementAsync(start);
        }

        return new ValueTask(attempt);
    }

    /// <summary>Runs cancellation once before choosing the reference responsible for final cleanup.</summary>
    /// <param name="completion">The attempt published before cancellation callbacks can reenter.</param>
    /// <returns>Completion after reporting all cancellation and immediately available cleanup failures.</returns>
    private async Task CompleteRetirementAsync(TaskCompletionSource completion)
    {
        try
        {
            List<Exception> failures = [];
            bool releaseRoot;
            lock (_gate)
            {
                releaseRoot = !_rootReleased;
            }

            if (releaseRoot)
            {
                try
                {
                    await _cancellation.CancelAsync().ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    failures.Add(error);
                }

                lock (_gate)
                {
                    _rootReleased = true;
                    _rootRetiresSource = _leaseCount == 0;
                }
            }

            bool retireSource;
            lock (_gate)
            {
                retireSource = _rootRetiresSource;
            }

            if (retireSource)
            {
                try
                {
                    await RetireSourceAsync().ConfigureAwait(false);
                }
                catch (Exception error)
                {
                    failures.Add(error);
                }
            }

            if (failures.Count == 0)
            {
                completion.TrySetResult();
            }
            else if (failures.Count == 1)
            {
                completion.TrySetException(failures[0]);
            }
            else
            {
                completion.TrySetException(new AggregateException("Browser source retirement failed.", failures));
            }
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>Releases a lease once and assigns cleanup only to the final reference after cancellation has drained.</summary>
    /// <param name="lease">The exact lease whose flags are guarded by this snapshot.</param>
    /// <returns>Completion of the final lease's shared/retried cleanup, or immediate completion for other leases.</returns>
    internal ValueTask ReleaseAsync(BrowserLease lease)
    {
        bool retireSource;
        lock (_gate)
        {
            if (!lease.ReferenceReleased)
            {
                lease.ReferenceReleased = true;
                _leaseCount--;
                lease.RetiresSource = _rootReleased && _leaseCount == 0;
            }

            retireSource = lease.RetiresSource;
        }

        return retireSource ? RetireSourceAsync() : ValueTask.CompletedTask;
    }

    /// <summary>Publishes one cleanup attempt before invoking the source and retries only unsuccessful attempts.</summary>
    /// <returns>The active, successful, or newly retried cleanup task.</returns>
    private ValueTask RetireSourceAsync()
    {
        TaskCompletionSource? start = null;
        Task attempt;
        lock (_gate)
        {
            if (_cleanup is null || _cleanup.IsFaulted || _cleanup.IsCanceled)
            {
                start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _cleanup = start.Task;
            }

            attempt = _cleanup;
        }

        if (start is not null)
        {
            _ = CompleteCleanupAsync(start);
        }

        return new ValueTask(attempt);
    }

    /// <summary>Retains the source and cancellation owner until source cleanup succeeds.</summary>
    /// <param name="completion">The attempt shared by concurrent calls from the final reference.</param>
    /// <returns>Completion after publishing success or a retryable failure without releasing another reference.</returns>
    private async Task CompleteCleanupAsync(TaskCompletionSource completion)
    {
        try
        {
            await Source.DisposeAsync().ConfigureAwait(false);
            _cancellation.Dispose();
            completion.TrySetResult();
        }
        catch (OperationCanceledException error)
        {
            completion.TrySetCanceled(error.CancellationToken);
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }
}
