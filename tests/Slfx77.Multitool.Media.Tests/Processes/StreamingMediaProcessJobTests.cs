using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks Windows descendant retirement before releasing inputs after an already-exited decoder parent.</summary>
public sealed class StreamingMediaProcessJobTests
{
    /// <summary>Lifetime cancellation drains the child retaining stdout before releasing the prepared input.</summary>
    [Fact]
    public async Task LifetimeCancellationDrainsExitedParentsChildBeforeInputRelease()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object descendant ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease(fixture.AssertExitedWithoutWaiting);
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(exitParent: true),
            inputOwner: lease, cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        fixture.Release();
        fixture.AssertOnlyChildAlive();

        await cancellation.CancelAsync();
        await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        fixture.AssertExitedWithoutWaiting();
        Assert.Equal(1, lease.Disposals);
        await owner.DisposeAsync();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A timed-out read retires the orphaned pipe holder before its input-release callback can run.</summary>
    [Fact]
    public async Task ActiveReadTimeoutDrainsExitedParentsChildBeforeInputRelease()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object descendant ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var lease = new StreamingMediaProcessTestLease(fixture.AssertExitedWithoutWaiting);
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(exitParent: true),
            new StreamingMediaProcessOptions(readTimeout: TimeSpan.FromMilliseconds(100)), lease,
            cancellationToken: cancellation.Token);
        await fixture.WaitReadyAsync();
        fixture.Release();
        fixture.AssertOnlyChildAlive();

        await Assert.ThrowsAsync<TimeoutException>(() =>
            owner.StandardOutput.ReadAsync(new byte[1], cancellation.Token).AsTask());
        fixture.AssertExitedWithoutWaiting();
        Assert.Equal(1, lease.Disposals);
    }

    /// <summary>A diagnostic parser failure preserves its identity while draining descendants before input release.</summary>
    [Fact]
    public async Task DiagnosticFailureDrainsExitedParentsChildBeforeInputRelease()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows job object descendant ownership.");
            return;
        }

        using var fixture = new MediaProcessFixture();
        using var cancellation = Watchdog();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new InvalidDataException("Invalid decoder trailer.");
        var lease = new StreamingMediaProcessTestLease(fixture.AssertExitedWithoutWaiting);
        await using var owner = await StreamingMediaProcess.StartAsync(fixture.Tree(exitParent: true),
            inputOwner: lease, completeStandardError: async token =>
            {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
                throw expected;
            }, cancellationToken: cancellation.Token);
        try
        {
            await fixture.WaitReadyAsync();
            fixture.Release();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(8), cancellation.Token);
            fixture.AssertOnlyChildAlive();
            release.TrySetResult();

            await lease.Released.WaitAsync(TimeSpan.FromSeconds(8), TestContext.Current.CancellationToken);
            var failure = await Assert.ThrowsAsync<InvalidDataException>(() =>
                owner.StandardOutput.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask());
            Assert.Same(expected, failure);
            fixture.AssertExitedWithoutWaiting();
            Assert.Equal(1, lease.Disposals);
        }
        finally
        {
            release.TrySetResult();
        }
    }

    /// <summary>Separates cold-shell readiness allowance from demand-driven process retirement deadlines.</summary>
    /// <returns>A caller-owned cancellation source linked to the test runner.</returns>
    private static CancellationTokenSource Watchdog()
    {
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(45));
        return cancellation;
    }
}
