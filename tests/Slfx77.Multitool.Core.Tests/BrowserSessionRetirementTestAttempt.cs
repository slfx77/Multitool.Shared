namespace Slfx77.Multitool.Core.Tests;

/// <summary>Controls one real source-disposal attempt without timing-dependent sleeps.</summary>
internal sealed class BrowserSessionRetirementTestAttempt
{
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the source enters this particular cleanup attempt.</summary>
    internal Task Entered => _entered.Task;

    /// <summary>Allows this cleanup attempt to succeed.</summary>
    internal void Complete()
    {
        _completion.TrySetResult();
    }

    /// <summary>Fails this cleanup attempt with the supplied original exception.</summary>
    /// <param name="failure">The cleanup error observed by every caller joining this attempt.</param>
    internal void Fail(Exception failure)
    {
        _completion.TrySetException(failure);
    }

    /// <summary>Cancels this cleanup attempt without completing the source's cleanup.</summary>
    /// <param name="cancellationToken">The canceled token that identifies the cleanup cancellation.</param>
    internal void Cancel(CancellationToken cancellationToken)
    {
        _completion.TrySetCanceled(cancellationToken);
    }

    /// <summary>Announces cleanup entry and waits a bounded time for the test-controlled outcome.</summary>
    /// <returns>Completion, failure, or cancellation of this cleanup attempt.</returns>
    internal async ValueTask RunAsync()
    {
        _entered.TrySetResult();
        await _completion.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
