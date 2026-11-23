namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records disposal calls and optionally pauses or fails asynchronous cleanup.</summary>
internal sealed class TestOwnedResource(Func<Task>? dispose = null) : IAsyncDisposable
{
    /// <summary>The number of requested ownership releases, including accidental repeated requests.</summary>
    public int DisposeCount { get; private set; }

    /// <summary>Records the release before executing the test's cleanup behavior.</summary>
    public async ValueTask DisposeAsync()
    {
        DisposeCount++;
        if (dispose is not null)
        {
            await dispose();
        }
    }
}
