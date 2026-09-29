namespace Slfx77.Multitool.Core.Tests;

/// <summary>Runs one cache call on a dedicated thread so tests can observe actual blocking before canceling it.</summary>
/// <typeparam name="T">The operation's result.</typeparam>
internal sealed class ThumbnailCacheInitializationAttempt<T> : IAsyncDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly TaskCompletionSource<T> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Thread _thread;

    /// <summary>Starts one operation with its own cancellation source linked to the test's lifetime.</summary>
    /// <param name="operation">The cache call, which performs no other waits before entering production code.</param>
    /// <param name="testCancellation">The test framework's cancellation token.</param>
    public ThumbnailCacheInitializationAttempt(Func<CancellationToken, T> operation, CancellationToken testCancellation)
    {
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
        _thread = new Thread(() => Run(operation)) { IsBackground = true };
        _thread.Start();
    }

    /// <summary>Gets the observed production result or original exception.</summary>
    public Task<T> Completion => _completion.Task;

    /// <summary>Gets the operation token for exact cancellation-identity assertions.</summary>
    public CancellationToken Token => _cancellation.Token;

    /// <summary>Cancels and observes the operation before the test removes its private cache directory.</summary>
    /// <returns>Completion after the dedicated thread terminates; assertions inspect operation failures separately.</returns>
    public async ValueTask DisposeAsync()
    {
        _cancellation.Cancel();
        try
        {
            await _completion.Task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            /* The test inspects the original outcome through Completion. */
        }

        _thread.Join();
        _cancellation.Dispose();
    }

    /// <summary>Observes the production call entering a wait instead of assuming a scheduled task has reached its gate.</summary>
    /// <returns>True when the dedicated thread blocks before completing, within a one-second observation bound.</returns>
    public bool WaitUntilBlocked()
    {
        SpinWait.SpinUntil(() => _completion.Task.IsCompleted ||
                                 (_thread.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(1));
        return !_completion.Task.IsCompleted && (_thread.ThreadState & ThreadState.WaitSleepJoin) != 0;
    }

    /// <summary>Cancels only this operation, leaving other callers and the shared owner active.</summary>
    public void Cancel()
    {
        _cancellation.Cancel();
    }

    /// <summary>Records the exact operation result without allowing a test worker exception to escape its thread.</summary>
    /// <param name="operation">The single production call exercised by this attempt.</param>
    private void Run(Func<CancellationToken, T> operation)
    {
        try
        {
            _completion.TrySetResult(operation(_cancellation.Token));
        }
        catch (Exception exception)
        {
            _completion.TrySetException(exception);
        }
    }
}
