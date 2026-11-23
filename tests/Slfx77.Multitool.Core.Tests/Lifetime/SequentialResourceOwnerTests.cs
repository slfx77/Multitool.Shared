// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks serialized resource reuse, ordered replacement and retained final retirement.</summary>
public sealed class SequentialResourceOwnerTests
{
    /// <summary>Only the caller's chosen comparer determines whether differently spelled keys reuse one resource.</summary>
    /// <param name="ignoreCase">Whether this owner receives an explicit case-insensitive comparer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EqualKeysReuseTheBorrowedResource(bool ignoreCase)
    {
        List<string> events = [];
        using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(
            key => new SequentialResourceOwnerTestResource(key, events),
            ignoreCase ? StringComparer.OrdinalIgnoreCase : null);
        var first = owner.GetOrOpen("source");
        Assert.Same(first, owner.GetOrOpen("source"));
        var second = owner.GetOrOpen("SOURCE");
        if (ignoreCase)
        {
            Assert.Same(first, second);
        }
        else
        {
            Assert.NotSame(first, second);
        }

        Assert.Equal(ignoreCase ? 0 : 1, first.DisposeCalls);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>
    ///     A switch retires the previous resource before opening its replacement and drains only the final resource
    ///     asynchronously.
    /// </summary>
    [Fact]
    public async Task SwitchingRetiresBeforeTheFactoryRuns()
    {
        List<string> events = [];
        await using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(key =>
        {
            events.Add("open:" + key);
            return new SequentialResourceOwnerTestResource(key, events);
        });
        var first = owner.GetOrOpen("first");
        var second = owner.GetOrOpen("second");
        Assert.Equal(["open:first", "dispose:first", "open:second"], events);
        await owner.DisposeAsync();
        Assert.Equal(["open:first", "dispose:first", "open:second", "dispose-async:second"], events);
        Assert.Equal(0, first.DisposeAsyncCalls);
        Assert.Equal(1, second.DisposeAsyncCalls);
    }

    /// <summary>
    ///     A failed replacement leaves no reusable old source or poisoned new key and the next factory attempt may
    ///     succeed.
    /// </summary>
    [Fact]
    public void FailedOpenLeavesTheOwnerEmptyForRetry()
    {
        List<string> events = [];
        var failure = new IOException("open failed");
        var failed = false;
        using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(key =>
        {
            events.Add("open:" + key);
            if (key == "next" && !failed)
            {
                failed = true;
                throw failure;
            }

            return new SequentialResourceOwnerTestResource(key, events);
        });
        var original = owner.GetOrOpen("original");
        Assert.Same(failure, Assert.Throws<IOException>(() => owner.GetOrOpen("next")));
        var reopened = owner.GetOrOpen("original");
        Assert.NotSame(original, reopened);
        var next = owner.GetOrOpen("next");
        Assert.Same(next, owner.GetOrOpen("next"));
        Assert.Equal(
            ["open:original", "dispose:original", "open:next", "open:original", "dispose:original", "open:next"],
            events);
        Assert.Equal(1, original.DisposeCalls);
    }

    /// <summary>A failed switch release prevents another factory and makes the previous key unavailable for borrowed reuse.</summary>
    [Fact]
    public void FailedSwitchDisposalRetainsTheResourceUntilRetry()
    {
        List<string> events = [];
        var failure = new IOException("switch failed");
        var attempts = 0;
        var original = new SequentialResourceOwnerTestResource("original", events,
            () =>
            {
                if (++attempts == 1)
                {
                    throw failure;
                }
            });
        var opens = 0;
        using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(_ =>
            ++opens == 1 ? original : new SequentialResourceOwnerTestResource("replacement", events));
        Assert.Same(original, owner.GetOrOpen("original"));
        Assert.Same(failure, Assert.Throws<IOException>(() => owner.GetOrOpen("next")));
        Assert.Equal(1, opens);
        Assert.NotSame(original, owner.GetOrOpen("original"));
        Assert.Equal(2, original.DisposeCalls);
        Assert.Equal(2, opens);
    }

    /// <summary>Real admitted source cursors remain readable while the same final retirement waits for their release.</summary>
    /// <param name="disposeSynchronouslyFirst">Whether final retirement starts through IDisposable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinalRetirementWaitsForAdmittedCursors(bool disposeSynchronouslyFirst)
    {
        await using var owner =
            new SequentialResourceOwner<string, RetainedReadOnlySource>(_ => new RetainedReadOnlySource([11, 22, 33]));
        var source = owner.GetOrOpen("source");
        using var cursor = source.OpenRead(0, 3, TestContext.Current.CancellationToken);
        if (disposeSynchronouslyFirst)
        {
            owner.Dispose();
        }

        var retirement = owner.DisposeAsync().AsTask();
        owner.Dispose();
        Assert.True(owner.IsDisposed);
        Assert.False(retirement.IsCompleted);
        Assert.Same(retirement, owner.DisposeAsync().AsTask());
        Assert.Throws<ObjectDisposedException>(() => owner.GetOrOpen("source"));
        Assert.Throws<ObjectDisposedException>(() => source.OpenRead(0, 1, TestContext.Current.CancellationToken));
        Assert.Equal(11, cursor.ReadByte());
        cursor.Dispose();
        await retirement.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Same(retirement, owner.DisposeAsync().AsTask());
    }

    /// <summary>
    ///     Synchronous final-release initiation fails immediately but later calls observe its cached failure without
    ///     another release.
    /// </summary>
    /// <param name="disposeSynchronouslyFirst">Whether the failing initial call uses IDisposable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinalRetirementInitiationFailureIsCached(bool disposeSynchronouslyFirst)
    {
        var failure = new IOException("retirement initiation failed");
        var resource = new SequentialResourceOwnerTestResource("source", [], disposeAsync: () => throw failure);
        var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(_ => resource);
        owner.GetOrOpen("source");
        var observed = disposeSynchronouslyFirst
            ? Assert.Throws<IOException>(owner.Dispose)
            : Assert.Throws<IOException>(() => { _ = owner.DisposeAsync().AsTask(); });
        Assert.Same(failure, observed);
        Assert.True(owner.IsDisposed);
        var retirement = owner.DisposeAsync().AsTask();
        Assert.Same(retirement, owner.DisposeAsync().AsTask());
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => retirement));
        owner.Dispose();
        Assert.Equal(1, resource.DisposeAsyncCalls);
        Assert.Throws<ObjectDisposedException>(() => owner.GetOrOpen("source"));
    }

    /// <summary>A returned asynchronous fault remains on one cached retirement without another resource-release attempt.</summary>
    [Fact]
    public async Task ReturnedRetirementFailureIsPreserved()
    {
        var failure = new IOException("retirement failed");
        var resource = new SequentialResourceOwnerTestResource("source", [],
            disposeAsync: () => ValueTask.FromException(failure));
        using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(_ => resource);
        owner.GetOrOpen("source");
        owner.Dispose();
        var retirement = owner.DisposeAsync().AsTask();
        Assert.Same(retirement, owner.DisposeAsync().AsTask());
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => retirement));
        Assert.Equal(1, resource.DisposeAsyncCalls);
    }

    /// <summary>Invalid factories and keys fail explicitly, and a null factory result is never cached as an opened resource.</summary>
    [Fact]
    public async Task InvalidInputsAndNullFactoryResultsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(null!));
        var opens = 0;
        await using var owner = new SequentialResourceOwner<string, SequentialResourceOwnerTestResource>(_ =>
        {
            opens++;
            return null!;
        });
        Assert.Throws<ArgumentNullException>(() => owner.GetOrOpen(null!));
        Assert.Equal(0, opens);
        Assert.Throws<InvalidOperationException>(() => owner.GetOrOpen("source"));
        Assert.Throws<InvalidOperationException>(() => owner.GetOrOpen("source"));
        Assert.Equal(2, opens);
        await owner.DisposeAsync();
        Assert.True(owner.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => owner.GetOrOpen("source"));
    }
}
