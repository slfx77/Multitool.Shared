// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Maps;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Exercises actual cache ownership before admission, after admission and during failed release callbacks.</summary>
public sealed class MapTileCacheOwnershipTests
{
    /// <summary>A failing replacement release consumes the incoming handle without caching or double-releasing it.</summary>
    [Fact]
    public void ReplacementFailureReleasesRejectedIncomingHandleOnce()
    {
        var failure = new InvalidOperationException("Old release failed.");
        var old = new Handle(failure);
        var incoming = new Handle();
        var cache = Create();
        cache.AddOwned(0, old, 4, false);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => cache.AddOwned(0, incoming, 4, false)));

        Assert.Equal(1, old.ReleaseCalls);
        Assert.Equal(1, incoming.ReleaseCalls);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.Bytes);
        cache.Clear();
        Assert.Equal(1, old.ReleaseCalls);
        Assert.Equal(1, incoming.ReleaseCalls);
    }

    /// <summary>A later eviction failure leaves the newly admitted handle cached until its normal release.</summary>
    [Fact]
    public void EvictionFailureRetainsAcceptedIncomingHandle()
    {
        var failure = new InvalidOperationException("Eviction release failed.");
        var old = new Handle(failure);
        var incoming = new Handle();
        var cache = Create(4);
        cache.AddOwned(0, old, 4, false);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => cache.AddOwned(1, incoming, 4, false)));

        Assert.Equal(1, old.ReleaseCalls);
        Assert.Equal(0, incoming.ReleaseCalls);
        Assert.True(cache.TryGet(1, out var retained));
        Assert.Same(incoming, retained);
        Assert.Equal(1, cache.Count);
        Assert.Equal(4, cache.Bytes);
        cache.Clear();
        cache.Clear();
        Assert.Equal(1, incoming.ReleaseCalls);
    }

    /// <summary>Both failed releases remain visible when replacement fails before the incoming handle is admitted.</summary>
    [Fact]
    public void ReplacementAndRejectedHandleReleaseFailuresAreBothReported()
    {
        var oldFailure = new InvalidOperationException("Old release failed.");
        var incomingFailure = new InvalidOperationException("Incoming release failed.");
        var old = new Handle(oldFailure);
        var incoming = new Handle(incomingFailure);
        var cache = Create();
        cache.AddOwned(0, old, 4, false);

        var failure = Assert.Throws<AggregateException>(() => cache.AddOwned(0, incoming, 4, false));

        Assert.Collection(failure.InnerExceptions,
            exception => Assert.Same(oldFailure, exception),
            exception => Assert.Same(incomingFailure, exception));
        Assert.Equal(0, cache.Count);
        cache.Clear();
        Assert.Equal(1, old.ReleaseCalls);
        Assert.Equal(1, incoming.ReleaseCalls);
    }

    /// <summary>An invalid byte count also consumes the transferred handle and preserves the argument exception.</summary>
    [Fact]
    public void InvalidAdmissionReleasesTransferredHandle()
    {
        var incoming = new Handle();
        var cache = Create();

        var failure = Assert.Throws<ArgumentOutOfRangeException>(() => cache.AddOwned(0, incoming, -1, false));

        Assert.Equal("bytes", failure.ParamName);
        Assert.Equal(1, incoming.ReleaseCalls);
        Assert.Equal(0, cache.Count);
        cache.Clear();
        Assert.Equal(1, incoming.ReleaseCalls);
    }

    /// <summary>One failing release does not skip later pinned or unpinned handles, and retains its exception identity.</summary>
    [Fact]
    public void ClearAttemptsEveryHandleBeforeRethrowingSingleFailure()
    {
        var failure = new InvalidOperationException("First release failed.");
        var first = new Handle(failure);
        var second = new Handle();
        var pinned = new Handle();
        var cache = Create();
        cache.AddOwned(0, first, 4, false);
        cache.AddOwned(1, second, 4, false);
        cache.AddOwned(2, pinned, 4, true);
        cache.AddOwned(3, null, 0, false);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(cache.Clear));

        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.Bytes);
        Assert.Equal(0, cache.PinnedBytes);
        cache.Clear();
        Assert.Equal(1, first.ReleaseCalls);
        Assert.Equal(1, second.ReleaseCalls);
        Assert.Equal(1, pinned.ReleaseCalls);
    }

    /// <summary>Several failing releases are reported together only after every detached handle has been attempted.</summary>
    [Fact]
    public void ClearReportsAllReleaseFailuresWithoutRetryingHandles()
    {
        var firstFailure = new InvalidOperationException("First release failed.");
        var secondFailure = new InvalidOperationException("Second release failed.");
        var first = new Handle(firstFailure);
        var second = new Handle(secondFailure);
        var last = new Handle();
        var cache = Create();
        cache.AddOwned(0, first, 4, false);
        cache.AddOwned(1, second, 4, false);
        cache.AddOwned(2, last, 4, false);

        var failure = Assert.Throws<AggregateException>(cache.Clear);

        Assert.Collection(failure.InnerExceptions,
            exception => Assert.Same(firstFailure, exception),
            exception => Assert.Same(secondFailure, exception));
        Assert.Equal(0, cache.Count);
        cache.Clear();
        Assert.Equal(1, first.ReleaseCalls);
        Assert.Equal(1, second.ReleaseCalls);
        Assert.Equal(1, last.ReleaseCalls);
    }

    /// <summary>Creates the production cache with an observable, optionally throwing release callback.</summary>
    /// <param name="capacity">The byte capacity; the default keeps every test handle until explicitly removed.</param>
    /// <returns>A new cache owning every handle passed to its AddOwned method.</returns>
    private static MapTileCache<int, Handle> Create(long capacity = 100)
    {
        return new MapTileCache<int, Handle>(capacity, 100, static handle => handle.Release());
    }

    /// <summary>A handle whose release attempts remain observable even when its callback throws.</summary>
    /// <param name="failure">The optional exception thrown after recording an attempt.</param>
    private sealed class Handle(Exception? failure = null)
    {
        /// <summary>Gets the number of release attempts.</summary>
        internal int ReleaseCalls { get; private set; }

        /// <summary>Records one attempt and then propagates the configured release failure.</summary>
        internal void Release()
        {
            ReleaseCalls++;
            if (failure is not null)
            {
                throw failure;
            }
        }
    }
}
