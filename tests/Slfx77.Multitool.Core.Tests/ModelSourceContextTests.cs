using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Tests borrowing against real source leases and exact companion occurrences without creating another source
///     owner.
/// </summary>
public sealed class ModelSourceContextTests
{
    /// <summary>
    ///     Retiring a browser snapshot leaves the operation's original source usable until its existing lease is
    ///     released.
    /// </summary>
    [Fact]
    public async Task ItemAndContextBorrowTheRetainedSnapshotWithoutReplacingItsOwner()
    {
        var occurrence = new AssetReference("old", "models/same.nif", "entry:7");
        var source = new OccurrenceAssetTestSource("old", StringComparer.Ordinal, (occurrence, "MDL1"u8.ToArray()));
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var lease = session.AcquireCurrent()!;
        try
        {
            var item = new ModelSourceItem(lease.Snapshot.Source, new AssetEntry(occurrence, 4));
            await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
            await using var cache = new CacheScope();
            var context = new ModelReadContext(item, input, cache);
            await session.ReplaceAsync(new OccurrenceAssetTestSource("new", StringComparer.Ordinal),
                TestContext.Current.CancellationToken);
            Assert.Same(source, item.Source);
            Assert.Same(occurrence, item.Reference);
            Assert.Same(item, context.Item);
            Assert.Same(input, context.Input);
            Assert.Same(cache, context.CacheScope);
            Assert.False((object)context is IDisposable);
            Assert.False((object)context is IAsyncDisposable);
            Assert.Equal(0, cache.Disposals);
            Assert.True(input.CanRead);
            var probe = await ModelSourceCandidate.CreateAsync(item, TestContext.Current.CancellationToken);
            Assert.True(probe.Content.SequenceEqual("MDL1"u8));
            Assert.Equal(77, input.ReadByte());
        }
        finally
        {
            await lease.DisposeAsync();
        }

        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.OpenReadAsync(occurrence, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Default lookup preserves every matching sibling occurrence and opens the original source using its complete
    ///     token.
    /// </summary>
    [Fact]
    public async Task DefaultCompanionsKeepAmbiguousOccurrencesAndBorrowTheSameSource()
    {
        var owner = new AssetReference("archive", "models/model.nif", "entry:1");
        var first = new AssetReference("archive", "models/texture.dds", "entry:2");
        var second = new AssetReference("archive", "models/texture.dds", "entry:3");
        var fallback = new AssetReference("archive", "other/texture.dds", "entry:4");
        await using var source = new OccurrenceAssetTestSource("archive", StringComparer.OrdinalIgnoreCase,
            (owner, [1]), (first, [2]), (second, [3]), (fallback, [4]));
        var item = new ModelSourceItem(source, new AssetEntry(owner, 1));
        await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
        await using var cache = new CacheScope();
        var context = new ModelReadContext(item, input, cache);
        var matches = await context.CompanionResolver(item, "texture.dds", TestContext.Current.CancellationToken);

        Assert.Equal(2, matches.Count);
        Assert.Same(first, matches[0].Reference);
        Assert.Same(second, matches[1].Reference);
        Assert.All(matches, match => Assert.Same(source, match.Source));
        await using var companion = await matches[1].OpenReadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, companion.ReadByte());
        var missing = await context.CompanionResolver(item, "missing.dds", TestContext.Current.CancellationToken);
        Assert.Empty(missing);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await context.CompanionResolver(item, "texture.dds", canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(0, cache.Disposals);
    }

    /// <summary>
    ///     An application resolver may return already-retained external companions while keeping its token and exact
    ///     owner.
    /// </summary>
    [Fact]
    public async Task CustomCompanionResolverRetainsExternalIdentityAndOriginalToken()
    {
        var owner = new AssetReference("models", "file.nif", "record:5");
        var texture = new AssetReference("textures", "file.dds", "record:8");
        await using var modelSource = new OccurrenceAssetTestSource("models", StringComparer.Ordinal, (owner, [1]));
        await using var textureSource =
            new OccurrenceAssetTestSource("textures", StringComparer.Ordinal, (texture, [2]));
        var item = new ModelSourceItem(modelSource, new AssetEntry(owner, 1));
        var companion = new ModelSourceItem(textureSource, new AssetEntry(texture, 1));
        await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
        await using var cache = new CacheScope();
        ModelSourceItem? observedOwner = null;
        CancellationToken observedToken = default;
        ModelCompanionResolver resolver = (requestedOwner, name, cancellationToken) =>
        {
            Assert.Equal("textures/file.dds", name);
            observedOwner = requestedOwner;
            observedToken = cancellationToken;
            return ValueTask.FromResult<IReadOnlyList<ModelSourceItem>>(Array.AsReadOnly(new[] { companion }));
        };
        var context = new ModelReadContext(item, input, cache, companionResolver: resolver);
        var result = await context.CompanionResolver(item, "textures/file.dds", TestContext.Current.CancellationToken);
        Assert.Same(resolver, context.CompanionResolver);
        Assert.Same(item, observedOwner);
        Assert.Equal(TestContext.Current.CancellationToken, observedToken);
        Assert.Same(companion, Assert.Single(result));
        Assert.Same(textureSource, result[0].Source);
        Assert.Same(texture, result[0].Reference);
    }

    /// <summary>Options are immutable opaque strings and native retention does not mutate cache or input ownership.</summary>
    [Fact]
    public async Task ContextCopiesOptionsAndBorrowsFreshTypedCacheScopes()
    {
        var reference = new AssetReference("source", "model.nif", "row:8");
        await using var source = new OccurrenceAssetTestSource("source", StringComparer.Ordinal, (reference, [1]));
        var item = new ModelSourceItem(source, new AssetEntry(reference, 1));
        await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
        await using var firstCache = new CacheScope();
        await using var secondCache = new CacheScope();
        Dictionary<string, string> options = new(StringComparer.Ordinal)
        {
            ["data-root"] = " C:\\Exact Path ",
            ["Data-Root"] = "distinct opaque key"
        };
        var first = new ModelReadContext(item, input, firstCache, ModelNativeDetail.Full, options);
        var second = new ModelReadContext(item, input, secondCache);
        options.Clear();
        Assert.Equal(" C:\\Exact Path ", first.AppOptions["data-root"]);
        Assert.Equal("distinct opaque key", first.AppOptions["Data-Root"]);
        Assert.Equal(2, first.AppOptions.Count);
        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, string>)first.AppOptions).Clear());
        Assert.Empty(second.AppOptions);
        Assert.Equal(ModelNativeDetail.Full, first.NativeDetail);
        Assert.Equal(ModelNativeDetail.Metadata, second.NativeDetail);
        Assert.NotSame(first.CacheScope, second.CacheScope);
        Assert.Equal(0, firstCache.Disposals);
        Assert.Equal(0, secondCache.Disposals);
        Assert.True(input.CanRead);
    }

    /// <summary>
    ///     Foreign sources, invalid length, unsupported native detail and non-start streams fail without taking
    ///     ownership.
    /// </summary>
    [Fact]
    public async Task InvalidReadDependenciesFailWithoutDisposingBorrowedResources()
    {
        var reference = new AssetReference("source", "model.nif", "row:1");
        await using var source = new OccurrenceAssetTestSource("source", StringComparer.Ordinal, (reference, [1, 2]));
        Assert.Throws<ArgumentException>(() =>
            new ModelSourceItem(source, new AssetEntry(new AssetReference("other", "model.nif"), 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelSourceItem(source, new AssetEntry(reference, -1)));
        var item = new ModelSourceItem(source, new AssetEntry(reference, 2));
        await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
        await using var cache = new CacheScope();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelReadContext(item, input, cache, (ModelNativeDetail)99));
        Assert.Throws<ArgumentNullException>(() => new ModelReadContext(item, input, null!));
        input.Position = 1;
        Assert.Throws<ArgumentException>(() => new ModelReadContext(item, input, cache));
        Assert.True(input.CanRead);
        Assert.Equal(0, cache.Disposals);
        Assert.Equal(2, input.ReadByte());
    }

    /// <summary>Counts explicit operation-owned cache cleanup without owning a source or stream.</summary>
    private sealed class CacheScope : IModelReadCacheScope
    {
        /// <summary>The number of explicit owner releases.</summary>
        internal int Disposals { get; private set; }

        /// <summary>Records caller-owned cleanup; contexts and readers must not invoke it.</summary>
        public ValueTask DisposeAsync()
        {
            Disposals++;
            return ValueTask.CompletedTask;
        }
    }
}
