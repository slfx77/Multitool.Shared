namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes actual writer or cleanup admission and releases it without relying on scheduling delays.</summary>
internal sealed class OperationJobTestGate
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Signals that the controlled operation has started, then waits for the test's explicit release.</summary>
    /// <param name="cancellationToken">
    ///     The test lifetime; callers intentionally omit the job token when modeling an
    ///     uncancelable writer.
    /// </param>
    /// <returns>A task that completes after release and retains cancellation or timeout failures.</returns>
    internal async Task HoldAsync(CancellationToken cancellationToken)
    {
        _entered.TrySetResult();
        await _release.Task.WaitAsync(Deadline, cancellationToken);
    }

    /// <summary>Waits until production has reached the controlled boundary.</summary>
    /// <param name="cancellationToken">The test lifetime, independent of the job being canceled.</param>
    /// <returns>A bounded wait for actual admission, rather than elapsed-time evidence.</returns>
    internal Task WaitUntilEnteredAsync(CancellationToken cancellationToken)
    {
        return _entered.Task.WaitAsync(Deadline, cancellationToken);
    }

    /// <summary>Allows every admitted waiter to finish, including cleanup after an assertion fails.</summary>
    internal void Release()
    {
        _release.TrySetResult();
    }
}
