namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Runs optional media analysis independently and drains it before its caller retires source prerequisites.</summary>
/// <remarks>This job owns cancellation and worker lifetime, never a native player, clock, decoder or source.</remarks>
internal sealed class NativeMediaAnalysisJob : IAsyncDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly object _gate = new();
    private readonly Func<Exception?> _retirementFailure;
    private Task? _shutdown;

    /// <summary>Starts the supplied analysis away from native activation, linked to the retained source lifetime.</summary>
    /// <param name="run">Analysis that completes only after its independent resource cleanup.</param>
    /// <param name="retirementFailure">Reports unsafe resource retirement after worker completion.</param>
    /// <param name="sourceLifetime">Cancellation for the source whose prerequisites the caller retains.</param>
    internal NativeMediaAnalysisJob(Func<CancellationToken, Task> run, Func<Exception?> retirementFailure,
        CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(retirementFailure);
        _retirementFailure = retirementFailure;
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(sourceLifetime);
        var token = _cancellation.Token;
        Completion = Task.Run(() => RunAsync(run, token), CancellationToken.None);
    }

    /// <summary>Completes after analysis and its resource cleanup, with optional errors retained separately.</summary>
    internal Task Completion { get; }

    /// <summary>The optional analysis or cleanup failure; cancellation callback failures are also retained during disposal.</summary>
    internal Exception? Failure { get; private set; }

    /// <summary>Cancels pending work once and waits even when the worker ignores cooperative cancellation.</summary>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_shutdown is not null)
            {
                return new ValueTask(_shutdown);
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
        }

        _ = StopAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Captures optional analysis failure without promoting it to a native playback failure.</summary>
    private async Task RunAsync(Func<CancellationToken, Task> run, CancellationToken token)
    {
        try
        {
            await run(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException error) when
            (token.IsCancellationRequested && error.CancellationToken == token)
        {
        }
        catch (Exception error)
        {
            Failure = error;
        }
    }

    /// <summary>Preserves cancellation callback errors while waiting for terminal resource safety before input retirement.</summary>
    private async Task StopAsync(TaskCompletionSource completion)
    {
        Exception? failure = null;
        try
        {
            _cancellation.Cancel();
        }
        catch (Exception error)
        {
            failure = error;
        }

        try
        {
            await Completion.ConfigureAwait(false);
        }
        catch (Exception error)
        {
            Failure = Combine(Failure, error);
        }

        try
        {
            if (_retirementFailure() is { } retirement)
            {
                failure = Combine(failure, retirement);
            }
        }
        catch (Exception error)
        {
            failure = Combine(failure, error);
        }
        finally
        {
            _cancellation.Dispose();
        }

        if (failure is null)
        {
            completion.TrySetResult();
        }
        else
        {
            Failure = Combine(Failure, failure);
            completion.TrySetException(failure);
        }
    }

    /// <summary>Preserves distinct original failures without wrapping the same exception twice.</summary>
    private static Exception Combine(Exception? previous, Exception next)
    {
        return previous is null || ReferenceEquals(previous, next) ? next : new AggregateException(previous, next);
    }
}
