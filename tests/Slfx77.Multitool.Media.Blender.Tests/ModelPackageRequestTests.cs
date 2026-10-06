// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Media.Blender.Operations;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks package request ownership and invalid destinations before any source work.</summary>
public sealed class ModelPackageRequestTests
{
    /// <summary>The default policy selects blend and snapshots caller options without opening or retiring borrowed inputs.</summary>
    [Fact]
    public async Task RequestOwnsOptionsAndDefaultsToBlend()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var appOptions = new Dictionary<string, string> { ["variant"] = "original" };
        var path = Path.Combine(tree.Root, "package.ZIP");
        var request = new ModelPackageRequest(input, path,
            _ => throw new InvalidOperationException("Construction must not create a cache."),
            _ => throw new InvalidOperationException("Construction must not estimate memory."), appOptions: appOptions);
        appOptions["variant"] = "changed";
        appOptions["late"] = "value";

        Assert.Same(input, request.Input);
        Assert.Equal(path, request.OutputPath);
        Assert.Equal("blend", request.Options.Format);
        Assert.False(request.Options.Overwrite);
        Assert.Equal(ModelNativeDetail.Metadata, request.NativeDetail);
        Assert.Null(request.SourceSnapshotOutput);
        Assert.Equal("original", request.AppOptions["variant"]);
        Assert.False(request.AppOptions.ContainsKey("late"));
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.DisposeCalls);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>A package requires an absolute ZIP file path rather than a directory or another artifact extension.</summary>
    /// <param name="destination">The invalid relative name or suffix below the absolute temporary root.</param>
    /// <param name="absolute">Whether to anchor the invalid destination under the test tree.</param>
    [Theory]
    [InlineData("relative.zip", false)]
    [InlineData("result.blend", true)]
    [InlineData("result.glb", true)]
    [InlineData("no-extension", true)]
    public async Task InvalidDestinationIsRejectedWithoutInputAccess(string destination, bool absolute)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var path = absolute ? Path.Combine(tree.Root, destination) : destination;

        Assert.ThrowsAny<ArgumentException>(() => new ModelPackageRequest(input, path,
            _ => new ModelPackageTestCache(source.Events), _ => new ModelMemoryEstimate(4, 0, "Tiny fixture.")));

        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>A valid ZIP extension cannot make the input container a valid replacement destination.</summary>
    /// <param name="overwrite">Whether replacement was explicitly requested.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceContainerAliasIsRejectedBeforeExistingOutputSkip(bool overwrite)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var path = Path.Combine(tree.OutputDirectory, "source.zip");
        await File.WriteAllTextAsync(path, "source-container", TestContext.Current.CancellationToken);
        var input = ModelInputItem.ContainerEntry(source.Add(), path);

        Assert.ThrowsAny<ArgumentException>(() => new ModelPackageRequest(input, path,
            _ => new ModelPackageTestCache(source.Events), _ => new ModelMemoryEstimate(4, 0, "Tiny fixture."),
            new ModelConvertOptions("blend", overwrite: overwrite)));

        Assert.Equal("source-container", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Empty(source.Opened);
    }

    /// <summary>Only blend planning is valid, and undefined native detail cannot enter the read lifetime.</summary>
    [Fact]
    public async Task NonBlendOptionsAndUndefinedNativeDetailAreRejected()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var path = Path.Combine(tree.Root, "package.zip");
        Func<ModelInputItem, IModelReadCacheScope> cache = _ => new ModelPackageTestCache(source.Events);
        Func<ModelInputItem, ModelMemoryEstimate> estimate = _ => new ModelMemoryEstimate(4, 0, "Tiny fixture.");

        Assert.ThrowsAny<ArgumentException>(() =>
            new ModelPackageRequest(input, path, cache, estimate, new ModelConvertOptions()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelPackageRequest(input, path, cache, estimate,
            nativeDetail: (ModelNativeDetail)99));
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>The old nine-argument call and new explicit snapshot overload retain their distinct signatures.</summary>
    [Fact]
    public async Task SnapshotOverloadBorrowsOutputAndPreservesOriginalConstructor()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        var output = Path.Combine(tree.Root, "result.zip");
        Func<ModelInputItem, IModelReadCacheScope> cache = _ =>
            throw new InvalidOperationException("Construction must not create a cache.");
        Func<ModelInputItem, ModelMemoryEstimate> estimate = _ =>
            throw new InvalidOperationException("Construction must not estimate memory.");
        var old = new ModelPackageRequest(input, output, cache, estimate, null,
            ModelNativeDetail.Metadata, null, null, default);
        Assert.NotNull(typeof(ModelPackageRequest).GetConstructor(
        [
            typeof(ModelInputItem), typeof(string), typeof(Func<ModelInputItem, IModelReadCacheScope>),
            typeof(Func<ModelInputItem, ModelMemoryEstimate>), typeof(ModelConvertOptions), typeof(ModelNativeDetail),
            typeof(IReadOnlyDictionary<string, string>), typeof(ModelCompanionResolver), typeof(IProgress<ModelWriteProgress>)
        ]));
        using var snapshot = new MemoryStream();
        var options = new Dictionary<string, string> { ["variant"] = "original" };
        var captured = new ModelPackageRequest(input, output, cache, estimate, null,
            ModelNativeDetail.Full, options, null, null, snapshot);
        options["variant"] = "mutated";

        Assert.Null(old.SourceSnapshotOutput);
        Assert.Same(snapshot, captured.SourceSnapshotOutput);
        Assert.Same(input, captured.Input);
        Assert.Equal(ModelNativeDetail.Full, captured.NativeDetail);
        Assert.Equal("original", captured.AppOptions["variant"]);
        Assert.Equal(0, snapshot.Length);
        Assert.True(snapshot.CanWrite);
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.DisposeCalls);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>Invalid sink capabilities are rejected before source, estimate or cache work.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotMustBeWritableAtConstruction(bool disposed)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
        using var snapshot = disposed ? new MemoryStream() : new MemoryStream([1, 2, 3], writable: false);
        if (disposed) await snapshot.DisposeAsync();

        Assert.Throws<ArgumentException>(() => new ModelPackageRequest(input, Path.Combine(tree.Root, "result.zip"),
            _ => throw new InvalidOperationException("No cache."), _ => throw new InvalidOperationException("No estimate."),
            null, ModelNativeDetail.Metadata, null, null, null, snapshot));
        Assert.Empty(source.Opened);
        Assert.False(Directory.Exists(tree.Root));
    }

    /// <summary>Known FileStream aliases cannot overwrite the physical input or qualify an existing output as a snapshot.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotFileAliasIsRefusedWithoutChangingExistingBytes(bool aliasesPackage)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        Directory.CreateDirectory(tree.Root);
        var inputPath = Path.Combine(tree.Root, "input.nif");
        var output = Path.Combine(tree.Root, "result.zip");
        var alias = aliasesPackage ? output : inputPath;
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(alias, "original-bytes", token);
        var input = ModelInputItem.File(source.Add(), inputPath);
        await using var snapshot = new FileStream(alias, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        Assert.Throws<ArgumentException>(() => new ModelPackageRequest(input, output,
            _ => throw new InvalidOperationException("No cache."), _ => throw new InvalidOperationException("No estimate."),
            null, ModelNativeDetail.Metadata, null, null, null, snapshot));
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.Position);
        await snapshot.DisposeAsync();
        Assert.Equal("original-bytes", await File.ReadAllTextAsync(alias, token));
        Assert.Empty(source.Opened);
    }
}
