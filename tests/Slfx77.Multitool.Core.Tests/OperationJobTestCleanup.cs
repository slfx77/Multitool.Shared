namespace Slfx77.Multitool.Core.Tests;

/// <summary>Drains admitted job and shutdown tasks after their controlled test gates have been released.</summary>
internal static class OperationJobTestCleanup
{
    /// <summary>Retains failure and timeout evidence while allowing retirement to finish after test cancellation.</summary>
    /// <param name="tasks">Only admitted work; null entries represent requests the test did not reach.</param>
    /// <returns>A bounded cleanup task that observes all admitted jobs and never uses a canceled test token.</returns>
    internal static Task DrainAsync(params Task?[] tasks)
    {
        return Task.WhenAll(tasks.OfType<Task>())
            .WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
    }
}
