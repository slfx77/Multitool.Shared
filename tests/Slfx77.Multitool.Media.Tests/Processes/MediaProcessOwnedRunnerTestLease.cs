namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Separates attempted input retirement from successful release for owned-runner assertions.</summary>
internal sealed class MediaProcessOwnedRunnerTestLease : IAsyncDisposable
{
    private readonly Action? _beforeRelease;
    private int _attempts;
    private int _completedReleases;

    /// <summary>Creates a counted input whose release can assert ordering or fail before completion.</summary>
    /// <param name="beforeRelease">An optional callback executed after counting the attempt and before release.</param>
    internal MediaProcessOwnedRunnerTestLease(Action? beforeRelease = null)
    {
        _beforeRelease = beforeRelease;
    }

    /// <summary>The number of retirement attempts, including attempts that failed before releasing input.</summary>
    internal int Attempts => Volatile.Read(ref _attempts);

    /// <summary>The number of completed releases, without making duplicate disposal calls appear idempotent.</summary>
    internal int CompletedReleases => Volatile.Read(ref _completedReleases);

    /// <summary>Records an attempt, checks the release prerequisite, then records a completed input release.</summary>
    /// <returns>A completed operation after the callback succeeds.</returns>
    /// <exception cref="Exception">The test callback fails; this attempt does not release input.</exception>
    public ValueTask DisposeAsync()
    {
        Interlocked.Increment(ref _attempts);
        _beforeRelease?.Invoke();
        Interlocked.Increment(ref _completedReleases);
        return ValueTask.CompletedTask;
    }
}
