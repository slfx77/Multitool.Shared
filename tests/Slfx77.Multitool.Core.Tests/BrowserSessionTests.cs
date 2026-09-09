using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks publication, cancellation, and exactly-once disposal across retained browser leases.</summary>
public sealed class BrowserSessionTests
{
    /// <summary>Verifies that replacing a source cancels its work immediately but waits for the final lease before disposal.</summary>
    [Fact]
    public async Task ReplacingSourceCancelsOldWorkButRetainsLeasedResources()
    {
        await using var session = new BrowserSession();
        var oldSource = new TestAssetSource("old");
        var newSource = new TestAssetSource("new");
        await session.ReplaceAsync(oldSource, TestContext.Current.CancellationToken);
        var snapshot = session.Current!;
        var lease = snapshot.AcquireLease();
        await session.ReplaceAsync(newSource, TestContext.Current.CancellationToken);

        Assert.True(snapshot.CancellationToken.IsCancellationRequested);
        Assert.False(session.IsCurrent(snapshot));
        Assert.Equal(0, oldSource.DisposeCount);
        Assert.Throws<InvalidOperationException>(() => snapshot.AcquireLease());
        await lease.DisposeAsync();
        await lease.DisposeAsync();
        Assert.Equal(1, oldSource.DisposeCount);
        Assert.Equal(0, newSource.DisposeCount);
    }

    /// <summary>Verifies that closing the session retires its snapshot while an existing lease keeps the source alive.</summary>
    [Fact]
    public async Task ClosingWindowCancelsButDoesNotDisposeActiveStreams()
    {
        var session = new BrowserSession();
        var source = new TestAssetSource("source");
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var lease = session.AcquireCurrent()!;
        await session.DisposeAsync();
        await session.DisposeAsync();
        Assert.Null(session.Current);
        Assert.True(lease.Snapshot.CancellationToken.IsCancellationRequested);
        Assert.Equal(0, source.DisposeCount);
        await lease.DisposeAsync();
        Assert.Equal(1, source.DisposeCount);
    }

    /// <summary>Verifies that cancellation before publication leaves source disposal with the caller.</summary>
    [Fact]
    public async Task CanceledPublicationDoesNotTransferOwnership()
    {
        await using var session = new BrowserSession();
        var source = new TestAssetSource("source");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await session.ReplaceAsync(source, new CancellationToken(true)));
        Assert.Null(session.Current);
        Assert.Equal(0, source.DisposeCount);
        await source.DisposeAsync();
    }

    /// <summary>
    ///     Verifies that a failing retirement callback still disposes the old source and leaves the replacement
    ///     published.
    /// </summary>
    [Fact]
    public async Task CancellationCallbackFailureStillReleasesThePreviousSource()
    {
        await using var session = new BrowserSession();
        var old = new TestAssetSource("old");
        await session.ReplaceAsync(old, TestContext.Current.CancellationToken);
        using var registration =
            session.Current!.CancellationToken.Register(() => throw new InvalidOperationException("callback"));
        var next = new TestAssetSource("next");
        await Assert.ThrowsAsync<AggregateException>(async () =>
            await session.ReplaceAsync(next, TestContext.Current.CancellationToken));
        Assert.Equal(1, old.DisposeCount);
        Assert.Same(next, session.Current!.Source);
    }

    /// <summary>Verifies that simultaneous release of all retained leases disposes a retired source exactly once.</summary>
    [Fact]
    public async Task ConcurrentLeaseReleasesDisposeExactlyOnce()
    {
        var session = new BrowserSession();
        var source = new TestAssetSource("source");
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var leases = Enumerable.Range(0, 32).Select(_ => session.AcquireCurrent()!).ToArray();
        await session.DisposeAsync();
        await Task.WhenAll(leases.Select(lease =>
            Task.Run(async () => await lease.DisposeAsync(), TestContext.Current.CancellationToken)));
        Assert.Equal(1, source.DisposeCount);
    }
}
