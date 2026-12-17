// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks independent exact-entry borrows without looking up a replacement or reopening cache admission.</summary>
public sealed class ResourceResidencyPinRetainTests
{
    /// <summary>A retained borrow stays on the old resource through replacement and optional key removal.</summary>
    /// <param name="publishFirst">Whether the first pin came from resident lookup instead of prepared admission.</param>
    /// <param name="removeFirst">Whether replacement recreates the key slot.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RetainPreservesExactIdentityAfterReplacement(bool publishFirst, bool removeFirst)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var originalResource = new ResourceResidencyTestResource();
        var original = Prepare(cache, "mesh", 20, originalResource);
        var source = Acquire(cache, original, publishFirst);
        if (removeFirst)
        {
            Assert.True(cache.Remove("mesh"));
        }

        var replacementResource = new ResourceResidencyTestResource();
        var replacement = Prepare(cache, "mesh", 30, replacementResource);
        replacement.PublishPrepared();
        var retained = source.Retain();
        var recording = retained.Retain();
        Assert.NotSame(source, retained);
        Assert.NotSame(retained, recording);
        Assert.Equal(ResourceResidencyState.Retiring, original.State);
        Assert.Same(originalResource, retained.Resource);
        Assert.Same(originalResource, recording.Resource);
        Assert.True(cache.TryAcquire("mesh", out var current));
        Assert.Same(replacementResource, current!.Resource);
        Assert.Equal(50, cache.PinnedBytes);
        current.Dispose();
        source.Dispose();
        retained.Dispose();
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(50, cache.TotalBytes);
        Assert.Throws<InvalidOperationException>(original.ReleaseAfterRetirement);
        Assert.Equal(0, originalResource.Attempts);
        recording.Dispose();
        Assert.Equal(0, cache.PinnedBytes);
        original.ReleaseAfterRetirement();
        Assert.Equal(1, originalResource.SuccessfulReleases);
        Assert.Equal(30, cache.TotalBytes);
    }

    /// <summary>Closing leaves an existing pin eligible for an independent borrow, including a zero-byte entry.</summary>
    /// <param name="bytes">Charge retained once regardless of the number of pins.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(20L)]
    public void RetainAfterClosureKeepsTheExactResourceUntilEveryPinReturns(long bytes)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", bytes, resource);
        var source = entry.AcquirePreparedPin();
        Assert.Throws<AggregateException>(cache.Dispose);
        Assert.Throws<ObjectDisposedException>(() => cache.TryAcquire("mesh", out _));
        var retained = source.Retain();
        source.Dispose();
        Assert.Same(resource, retained.Resource);
        Assert.Equal(ResourceResidencyState.Retiring, entry.State);
        Assert.Equal(bytes, cache.PinnedBytes);
        Assert.Equal(bytes, cache.TotalBytes);
        Assert.Throws<AggregateException>(cache.Dispose);
        var descendant = retained.Retain();
        retained.Dispose();
        Assert.Throws<InvalidOperationException>(entry.ReleaseAfterRetirement);
        Assert.Equal(0, resource.Attempts);
        descendant.Dispose();
        cache.Dispose();
        Assert.Equal(0, cache.TotalBytes);
        Assert.Equal(0, cache.EntryCount);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>Returning a source pin prevents new descendants even while a separate retained pin remains live.</summary>
    [Fact]
    public void DisposedSourceCannotRetainAnotherPinsOwnership()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var entry = Prepare(cache, "mesh", 20, new ResourceResidencyTestResource());
        var source = entry.AcquirePreparedPin();
        var retained = source.Retain();
        source.Dispose();
        Assert.Throws<ObjectDisposedException>(() => source.Retain());
        Assert.Equal(1, entry.PinCount);
        var descendant = retained.Retain();
        Assert.Equal(2, entry.PinCount);
        retained.Dispose();
        descendant.Dispose();
        entry.ReleaseAfterRetirement();
        Assert.Throws<ObjectDisposedException>(() => source.Retain());
        Assert.Throws<ObjectDisposedException>(() => retained.Retain());
    }

    /// <summary>Exact-entry retention does not invoke key hashing, equality, or resource disposal.</summary>
    [Fact]
    public void RetainDoesNotInvokeComparerOrDisposer()
    {
        var rejectComparisons = false;
        var comparer = EqualityComparer<string>.Create((left, right) =>
        {
            Assert.False(rejectComparisons, "Retention called key equality.");
            return StringComparer.Ordinal.Equals(left, right);
        }, value =>
        {
            Assert.False(rejectComparisons, "Retention called key hashing.");
            return StringComparer.Ordinal.GetHashCode(value);
        });
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2, comparer);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 20, resource);
        using var source = entry.AcquirePreparedPin();
        Assert.True(cache.Remove("mesh"));
        rejectComparisons = true;
        try
        {
            using var retained = source.Retain();
            using var descendant = retained.Retain();
            Assert.Same(resource, descendant.Resource);
            Assert.Equal(20, cache.PinnedBytes);
        }
        finally
        {
            rejectComparisons = false;
        }

        Assert.Equal(0, resource.Attempts);
        Assert.Equal(1, entry.PinCount);
    }

    /// <summary>Comparer and disposer callbacks cannot add pins while the cache is mutating ownership.</summary>
    [Fact]
    public void OwnershipCallbacksCannotReenterRetention()
    {
        Action? onHash = null;
        var comparer = EqualityComparer<string>.Create(StringComparer.Ordinal.Equals, value =>
        {
            onHash?.Invoke();
            return StringComparer.Ordinal.GetHashCode(value);
        });
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3, comparer);
        var sourceEntry = Prepare(cache, "pinned", 20, new ResourceResidencyTestResource());
        using var source = sourceEntry.AcquirePreparedPin();
        var errors = new List<Exception?>();
        onHash = () => errors.Add(Record.Exception(() => { _ = source.Retain(); }));
        var retiring = cache.Reserve("other", 30);
        onHash = null;
        Assert.NotEmpty(errors);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        errors.Clear();
        retiring.Attach(new ResourceResidencyTestResource(attempt =>
            errors.Add(Record.Exception(() => { _ = source.Retain(); }))));
        retiring.ReleaseAfterRetirement();
        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
        Assert.Equal(1, sourceEntry.PinCount);
        Assert.Equal(20, cache.PinnedBytes);
        using var retained = source.Retain();
        Assert.Equal(2, sourceEntry.PinCount);
    }

    /// <summary>Rejected foreign-thread retention leaves the original source and its charge intact.</summary>
    [Fact]
    public void ForeignThreadCannotRetainOrResurrectPins()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var entry = Prepare(cache, "mesh", 20, new ResourceResidencyTestResource());
        using var source = entry.AcquirePreparedPin();
        var returned = source.Retain();
        returned.Dispose();
        var errors = new List<Exception?>();
        var worker = new Thread(() =>
        {
            errors.Add(Record.Exception(() => { _ = source.Retain(); }));
            errors.Add(Record.Exception(() => { _ = returned.Retain(); }));
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The bounded retention checks did not finish.");
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(1, entry.PinCount);
        Assert.Equal(20, cache.PinnedBytes);
        using var retained = source.Retain();
        Assert.Equal(2, entry.PinCount);
    }

    /// <summary>Counter exhaustion rejects retention before changing byte or pin accounting.</summary>
    [Fact]
    public void PinCountExhaustionLeavesTheSourcePinUsable()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 20, resource);
        using var source = entry.AcquirePreparedPin();
        entry.PinCount = int.MaxValue; // Admit the boundary without allocating two billion borrows.
        try
        {
            Assert.Throws<InvalidOperationException>(() => source.Retain());
            Assert.Equal(int.MaxValue, entry.PinCount);
            Assert.Equal(20, cache.PinnedBytes);
            Assert.Equal(20, cache.TotalBytes);
            Assert.Same(resource, source.Resource);
            Assert.Equal(0, resource.Attempts);
        }
        finally
        {
            entry.PinCount = 1;
        }

        using var retained = source.Retain();
        Assert.Equal(2, entry.PinCount);
    }

    /// <summary>Unpinned entries allocate no callback bundle, and returning every pin preserves callback reuse.</summary>
    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification =
            "Prepare transfers both resources to the cache; its using lifetime releases them after the pins return.")]
    public void CallbacksAreLazyAndReusableAfterEveryPinReturns()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var entry = Prepare(cache, "mesh", 20, new ResourceResidencyTestResource());
        var unpinned = Prepare(cache, "unpinned", 30, new ResourceResidencyTestResource());
        Assert.Null(entry.CachedPinCallbacks);
        Assert.Null(unpinned.CachedPinCallbacks);

        entry.PinCount = int.MaxValue;
        try
        {
            Assert.Throws<InvalidOperationException>(() => entry.AcquirePreparedPin());
            Assert.Null(entry.CachedPinCallbacks);
            Assert.Equal(int.MaxValue, entry.PinCount);
            Assert.Equal(0, cache.PinnedBytes);
        }
        finally
        {
            entry.PinCount = 0;
        }

        var first = entry.AcquirePreparedPin();
        var callbacks = entry.CachedPinCallbacks;
        Assert.NotNull(callbacks);
        first.Dispose();
        Assert.Equal(0, entry.PinCount);
        Assert.Equal(0, cache.PinnedBytes);

        using var second = entry.AcquirePreparedPin();
        Assert.NotSame(first, second);
        Assert.Same(callbacks, entry.CachedPinCallbacks);
        Assert.Null(unpinned.CachedPinCallbacks);
        Assert.Equal(1, entry.PinCount);
        Assert.Equal(20, cache.PinnedBytes);
    }

    /// <summary>Warmed retains allocate independent pin objects without recreating entry-bound delegates.</summary>
    /// <param name="publishFirst">Whether the original pin is acquired through resident lookup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification =
            "Prepare transfers the resource to the cache; its using lifetime releases it after the source pin returns.")]
    public void WarmRetainAndReturnAllocatesOnlyIndependentPins(bool publishFirst)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 20, resource);
        using var source = Acquire(cache, entry, publishFirst);
        var retained = new ResourceResidencyPin<ResourceResidencyTestResource>[4096];
        RetainAndReturn(source, retained);
        var before = GC.GetAllocatedBytesForCurrentThread();

        RetainAndReturn(source, retained);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        // A pin has four references and one bool: 56 bytes on x64. Allow 96 bytes per pin
        // plus 4 KiB slack, still below a pin plus the former closure and captured delegates.
        // The preallocated array makes every pin escape; neither assertions nor setup enter the counter.
        Assert.InRange(allocated, 0L, 96L * retained.Length + 4096);
        Assert.NotSame(source, retained[0]);
        Assert.NotSame(retained[0], retained[^1]);
        Assert.Equal(1, entry.PinCount);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(0, resource.Attempts);
        GC.KeepAlive(retained);
    }

    /// <summary>Creates escaping pins and returns each on the same thread without allocating test bookkeeping.</summary>
    /// <param name="source">Original pin retained throughout the loop.</param>
    /// <param name="retained">Preallocated storage keeping each independent pin observable.</param>
    private static void RetainAndReturn(ResourceResidencyPin<ResourceResidencyTestResource> source,
        ResourceResidencyPin<ResourceResidencyTestResource>[] retained)
    {
        for (var index = 0; index < retained.Length; index++)
        {
            var pin = source.Retain();
            retained[index] = pin;
            pin.Dispose();
        }
    }

    /// <summary>Acquires the original pin through the selected public candidate or resident path.</summary>
    /// <param name="cache">Cache used for resident-key lookup.</param>
    /// <param name="entry">Prepared entry whose original resource is requested.</param>
    /// <param name="publishFirst">Whether to publish before acquiring the pin.</param>
    /// <returns>A live pin owned independently of subsequent retained pins.</returns>
    private static ResourceResidencyPin<ResourceResidencyTestResource> Acquire(
        ResourceResidencyCache<string, ResourceResidencyTestResource> cache,
        ResourceResidencyEntry<string, ResourceResidencyTestResource> entry, bool publishFirst)
    {
        if (!publishFirst)
        {
            return entry.AcquirePreparedPin();
        }

        entry.PublishPrepared();
        Assert.True(cache.TryAcquire(entry.Key, out var pin));
        return pin!;
    }

    /// <summary>Reserves and prepares an exact synthetic resource without resolving publication.</summary>
    /// <param name="cache">Sole owner after attachment.</param>
    /// <param name="key">Full synthetic key.</param>
    /// <param name="bytes">Entry charge retained until actual release.</param>
    /// <param name="resource">Resource transferred to the cache.</param>
    /// <returns>The attached prepared entry.</returns>
    private static ResourceResidencyEntry<string, ResourceResidencyTestResource> Prepare(
        ResourceResidencyCache<string, ResourceResidencyTestResource> cache, string key, long bytes,
        ResourceResidencyTestResource resource)
    {
        var entry = cache.Reserve(key, bytes);
        entry.Attach(resource);
        entry.MarkPrepared();
        return entry;
    }
}
