using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises inspection admission and shared source/cache ownership at the model read boundary.</summary>
public sealed class ModelReadLifetimeTests
{
    /// <summary>An adapter must opt in before inspection can allocate caches or open the full source.</summary>
    [Fact]
    public async Task InspectionWithoutDeclaredSupportFailsBeforeCacheOrInput()
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("same.mesh", occurrence: "entry:2");
        var reader = new ModelConversionTestReader();
        var lifetime = new ModelReadLifetime();
        var cacheCreated = false;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => lifetime.ReadAsync(item, reader, () =>
                {
                    cacheCreated = true;
                    return new ModelConversionTestCache("unexpected", source.Events);
                }, _ => true, ModelNativeDetail.Metadata, null, null, ModelReadPurpose.Inspection,
                TestContext.Current.CancellationToken));
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        Assert.False(cacheCreated);
        Assert.Empty(source.Opened);
        Assert.Empty(reader.Reads);
        Assert.Null(lifetime.Coverage);
        Assert.Null(lifetime.CleanupFailure);
    }

    /// <summary>Both supported purposes pass the exact occurrence and start-position input, retiring stream before cache.</summary>
    [Theory]
    [InlineData(ModelReadPurpose.Conversion)]
    [InlineData(ModelReadPurpose.Inspection)]
    public async Task SupportedReadRetainsPurposeIdentityAndOrderedOwnership(ModelReadPurpose purpose)
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("nested/same.mesh", occurrence: "entry:8");
        var cache = new ModelConversionTestCache("scope", source.Events);
        var reader = new ModelConversionTestReader
        {
            SupportsInspectionWithoutPixelDecoding = true,
            OnRead = (actualItem, context, cancellationToken) =>
            {
                Assert.Same(item, actualItem);
                Assert.Same(item, context.Item);
                Assert.Same(cache, context.CacheScope);
                Assert.Equal(purpose, context.Purpose);
                Assert.Equal(0, context.Input.Position);
                Assert.Equal("full", context.AppOptions["detail"]);
                return ModelConversionTestReader.ReadModel(actualItem, context, cancellationToken);
            }
        };
        var lifetime = new ModelReadLifetime();
        try
        {
            var result = await lifetime.ReadAsync(item, reader, () => cache, _ => true,
                ModelNativeDetail.Full, new Dictionary<string, string> { ["detail"] = "full" }, null,
                purpose, TestContext.Current.CancellationToken);
            Assert.Same(result.Coverage, lifetime.Coverage);
            Assert.Same(cache, lifetime.UnretiredCache);
            Assert.True(lifetime.UnretiredInput!.CanRead);
            Assert.Equal(0, cache.DisposeCalls);
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        await lifetime.RetireAsync();
        Assert.Equal(new[] { "cache:scope", "stream", "dispose:scope" }, source.Events);
        Assert.Same(item.Reference, Assert.Single(source.Opened));
        Assert.Equal(0, source.SourceDisposals);
        Assert.Null(lifetime.UnretiredInput);
        Assert.Null(lifetime.UnretiredCache);
        Assert.Null(lifetime.CleanupFailure);
    }

    /// <summary>A reused cache remains owned by its original item and is neither opened nor disposed by the rejected read.</summary>
    [Fact]
    public async Task ReusedCacheDoesNotAcquireOrDisposeAnotherItemsScope()
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("item.mesh");
        var cache = new ModelConversionTestCache("borrowed", source.Events);
        var lifetime = new ModelReadLifetime();
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => lifetime.ReadAsync(item,
                new ModelConversionTestReader(), () => cache, _ => false, ModelNativeDetail.Metadata,
                null, null, ModelReadPurpose.Conversion, TestContext.Current.CancellationToken));
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        Assert.Empty(source.Opened);
        Assert.Equal(0, cache.DisposeCalls);
        Assert.Null(lifetime.UnretiredCache);
        await cache.DisposeAsync();
    }

    /// <summary>Coverage is retained for invalid geometry only after its complete source occurrence matches.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedReadsRetainOnlyIdentityValidatedCoverage(bool substituteOccurrence)
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("same.mesh", occurrence: "entry:1");
        var other = source.Add("same.mesh", occurrence: "entry:2");
        var cache = new ModelConversionTestCache("scope", source.Events);
        var reader = new ModelConversionTestReader
        {
            OnRead = (actualItem, context, cancellationToken) =>
            {
                var read = ModelConversionTestReader.ReadModel(substituteOccurrence ? other : actualItem,
                    context, cancellationToken);
                var invalid = new ModelDocument("fixture.model", "invalid", [new SceneDefinition("root", [0])], [], []);
                return new ModelReadResult(invalid, read.Coverage);
            }
        };
        var lifetime = new ModelReadLifetime();
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(lifetime, item, reader, cache));
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        if (substituteOccurrence)
        {
            Assert.Null(lifetime.Coverage);
        }
        else
        {
            Assert.Equal(item.Reference, lifetime.Coverage!.Source);
        }

        Assert.Equal(1, cache.DisposeCalls);
        Assert.Equal(1, source.StreamDisposals);
        Assert.Null(lifetime.UnretiredInput);
        Assert.Null(lifetime.UnretiredCache);
    }

    /// <summary>A failed cache retirement preserves the exact handle and a bounded diagnostic after input retirement.</summary>
    [Fact]
    public async Task CacheRetirementFailurePreservesHandleAndBoundedEvidence()
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("item.mesh");
        var cache = new ModelConversionTestCache("scope", source.Events)
        {
            DisposeFailure = new IOException(new string('x', 4096))
        };
        var lifetime = new ModelReadLifetime();
        try
        {
            await ReadAsync(lifetime, item, new ModelConversionTestReader(), cache);
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        Assert.Same(cache, lifetime.UnretiredCache);
        Assert.Null(lifetime.UnretiredInput);
        Assert.Equal(new string('x', 2048) + " [truncated]", lifetime.CleanupFailure);
        Assert.Equal(new[] { "cache:scope", "stream", "dispose:scope" }, source.Events);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>A source-open failure still retires the fresh cache and never releases the borrowed source.</summary>
    [Fact]
    public async Task InputOpenFailureRetiresAcquiredCache()
    {
        await using var source = new ModelOutputTestSource { OpenFailure = _ => new IOException("open failed") };
        var item = source.Add("item.mesh");
        var cache = new ModelConversionTestCache("scope", source.Events);
        var lifetime = new ModelReadLifetime();
        try
        {
            await Assert.ThrowsAsync<IOException>(() =>
                ReadAsync(lifetime, item, new ModelConversionTestReader(), cache));
        }
        finally
        {
            await lifetime.RetireAsync();
        }

        Assert.Equal(1, cache.DisposeCalls);
        Assert.Null(lifetime.UnretiredInput);
        Assert.Null(lifetime.UnretiredCache);
        Assert.Null(lifetime.Coverage);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>The context rejects undefined purposes without taking ownership of its borrowed dependencies.</summary>
    [Fact]
    public async Task ContextRejectsUndefinedPurposeWithoutOwnershipTransfer()
    {
        await using var source = new ModelOutputTestSource();
        var item = source.Add("item.mesh");
        await using var input = await item.OpenReadAsync(TestContext.Current.CancellationToken);
        await using var cache = new ModelConversionTestCache("scope", source.Events);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelReadContext(item, input, cache,
            purpose: (ModelReadPurpose)99));
        Assert.True(input.CanRead);
        Assert.Equal(0, cache.DisposeCalls);
        Assert.Equal(ModelReadPurpose.Conversion, new ModelReadContext(item, input, cache).Purpose);
    }

    /// <summary>Supplies the common conversion dependencies while leaving retirement explicit in each test.</summary>
    private static Task<ModelReadResult> ReadAsync(ModelReadLifetime lifetime, ModelSourceItem item,
        IModelSourceReader reader, IModelReadCacheScope cache)
    {
        return lifetime.ReadAsync(item, reader,
            () => cache, _ => true, ModelNativeDetail.Metadata, null, null, ModelReadPurpose.Conversion,
            TestContext.Current.CancellationToken);
    }
}
