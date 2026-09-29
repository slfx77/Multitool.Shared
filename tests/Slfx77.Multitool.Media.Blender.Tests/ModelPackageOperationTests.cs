// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Media.Blender.Operations;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks real package publication through tiny source reads and an injected deterministic memory observer.</summary>
public sealed class ModelPackageOperationTests
{
    /// <summary>
    ///     One conversion-purpose read produces a real ZIP before stream/cache retirement, preserving exact read
    ///     dependencies.
    /// </summary>
    [Fact]
    public async Task PackageReadsOnceWithConversionPurposeAndRetiresInOrder()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        ModelPackageTestCache? cache = null;
        ModelCompanionResolver companions = (_, _, token) =>
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<IReadOnlyList<ModelSourceItem>>([]);
        };
        var reader = new ModelPackageTestReader
        {
            OnRead = (item, context, _) =>
            {
                Assert.Same(input.Source, item);
                Assert.Same(item, context.Item);
                Assert.Same(cache, context.CacheScope);
                Assert.Same(companions, context.CompanionResolver);
                Assert.Equal(ModelReadPurpose.Conversion, context.Purpose);
                Assert.Equal(ModelNativeDetail.Full, context.NativeDetail);
                Assert.Equal("original", context.AppOptions["variant"]);
                Assert.Equal(0, context.Input.Position);
                source.Events.Add("read");
            }
        };
        var progress = new List<ModelWriteProgress>();
        var request = new ModelPackageRequest(input, output,
            _ => cache = new ModelPackageTestCache(source.Events), Estimate,
            nativeDetail: ModelNativeDetail.Full,
            appOptions: new Dictionary<string, string> { ["variant"] = "original" },
            companionResolver: companions, progress: new BlendTestProgress(value =>
            {
                progress.Add(value);
                Assert.False(File.Exists(output));
                Assert.Equal(0, cache!.DisposeCalls);
                Assert.True(Assert.Single(reader.Reads).Context.Input.CanRead);
                source.Events.Add("package");
            }));

        var result = await Operation(reader).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Same(input, result.Input);
        Assert.Equal(output, result.OutputPath);
        Assert.Equal(new FileInfo(output).Length, result.BytesWritten);
        Assert.NotNull(result.PlannedFidelity);
        Assert.Equal(input.Source.Reference, result.Coverage!.Source);
        Assert.NotNull(result.MemoryUsage);
        Assert.Null(result.CleanupFailure);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        var notification = Assert.Single(progress);
        Assert.Equal("bytes", notification.Unit);
        Assert.Equal(result.BytesWritten, notification.Completed);
        Assert.Equal(notification.Completed, notification.Total);
        Assert.Equal(["stream:1", "cache", "read", "package", "stream:2", "cache-dispose"], source.Events);
        Assert.Equal(1, reader.ProbeCalls);
        Assert.Single(reader.Reads);
        Assert.Equal(2, source.Opened.Count);
        Assert.All(source.Opened, reference => Assert.Same(input.Source.Reference, reference));
        Assert.All(source.Streams, stream => Assert.False(stream.CanRead));
        Assert.Equal(0, source.DisposeCalls);
        Assert.Equal(1, cache!.DisposeCalls);
        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
        using var package = new BlendTestPackage(output);
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal("minimal", package.Root.GetProperty("name").GetString());
        Assert.Equal([0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f],
            package.Floats(BlendTestPackage.Stream(0, 0, "position")));
        Assert.Equal([0, 1, 2], package.Ints(BlendTestPackage.Stream(0, 0, "indices")));
    }

    /// <summary>A preexisting destination prevents probing, memory observation, estimates, cache creation and progress.</summary>
    [Fact]
    public async Task ExistingOutputSkipsBeforeEverySourceDependency()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        await File.WriteAllTextAsync(output, "existing", TestContext.Current.CancellationToken);
        var reader = new ModelPackageTestReader();
        var operation = new ModelPackageOperation(new ModelSourceRegistry([reader]),
            new ModelMemoryGate(() => throw new InvalidOperationException("Skipped inputs must not observe memory.")));
        var request = new ModelPackageRequest(input, output,
            _ => throw new InvalidOperationException("Skipped inputs must not create a cache."),
            _ => throw new InvalidOperationException("Skipped inputs must not estimate memory."),
            progress: new BlendTestProgress(_ =>
                throw new InvalidOperationException("Skipped inputs have no package progress.")));

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal("existing", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(0, reader.ProbeCalls);
        Assert.Empty(reader.Reads);
        Assert.Empty(source.Opened);
        Assert.Null(result.MemoryUsage);
        Assert.Null(result.Coverage);
        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>Explicit replacement publishes a complete package over an existing output.</summary>
    [Fact]
    public async Task OverwriteReplacesExistingOutputWithCompletePackage()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        await File.WriteAllTextAsync(output, "previous", TestContext.Current.CancellationToken);

        var result = await Operation(new ModelPackageTestReader()).ExecuteAsync(Request(source, input, output, true),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        using var package = new BlendTestPackage(output);
        Assert.Equal("minimal", package.Root.GetProperty("name").GetString());
        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>A competing destination appearing after staging is retained unless overwrite was explicitly allowed.</summary>
    /// <param name="overwrite">Whether the publication may replace a racing output.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DestinationRaceHonorsOverwriteAndRemovesStaging(bool overwrite)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var competing = Path.Combine(tree.Root, "competing.zip");
        await File.WriteAllTextAsync(competing, "competing-writer", TestContext.Current.CancellationToken);
        var progress = new BlendTestProgress(_ => File.Move(competing, output));

        var result = await Operation(new ModelPackageTestReader()).ExecuteAsync(
            Request(source, input, output, overwrite, progress),
            TestContext.Current.CancellationToken);

        Assert.Equal(overwrite ? ModelItemOutcome.Converted : ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        if (overwrite)
        {
            using var package = new BlendTestPackage(output);
            Assert.Equal("minimal", package.Root.GetProperty("name").GetString());
        }
        else
        {
            Assert.Equal("appeared during run", result.Reason);
            Assert.Equal(0, result.BytesWritten);
            Assert.Equal("competing-writer",
                await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        }

        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
        Assert.All(source.Streams, stream => Assert.False(stream.CanRead));
    }

    /// <summary>Canceling completed staging prevents publication and retains any previous destination.</summary>
    /// <param name="existing">Whether replacement of a previous destination was authorized.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProgressCancellationDeletesStageWithoutPublishing(bool existing)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        if (existing) await File.WriteAllTextAsync(output, "previous", TestContext.Current.CancellationToken);
        var progressCalls = 0;
        var progress = new BlendTestProgress(_ =>
        {
            progressCalls++;
            cancellation.Cancel();
        });

        var result = await Operation(new ModelPackageTestReader())
            .ExecuteAsync(Request(source, input, output, existing, progress), cancellation.Token);

        Assert.Equal(ModelItemOutcome.Canceled, result.Outcome);
        Assert.Equal(130, result.ExitCode);
        Assert.Equal(1, progressCalls);
        if (existing)
            Assert.Equal("previous", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(existing ? new[] { output } : [], Directory.GetFiles(tree.OutputDirectory));
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
    }

    /// <summary>Cancellation during retirement cannot turn a published package into a canceled result.</summary>
    [Fact]
    public async Task CancellationDuringRetirementKeepsPublishedSuccess()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var request = new ModelPackageRequest(input, output,
            _ => new ModelPackageTestCache(source.Events)
            {
                OnDispose = () =>
                {
                    Assert.True(File.Exists(output));
                    Assert.All(source.Streams, stream => Assert.False(stream.CanRead));
                    cancellation.Cancel();
                }
            }, Estimate);

        var result = await Operation(new ModelPackageTestReader()).ExecuteAsync(request, cancellation.Token);

        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Null(result.CleanupFailure);
        using var package = new BlendTestPackage(output);
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
    }

    /// <summary>Failed retirement preserves the committed output and both exact failed handles for caller recovery.</summary>
    [Fact]
    public async Task CleanupFailuresRetainPublishedPackageAndFailedHandles()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource
            { FullInputDisposeFailure = new IOException("input retirement failed") };
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        ModelPackageTestCache? cache = null;
        var request = new ModelPackageRequest(input, output,
            _ => cache = new ModelPackageTestCache(source.Events)
                { DisposeFailure = new IOException("cache retirement failed") }, Estimate);

        var result = await Operation(new ModelPackageTestReader())
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("input retirement failed", result.CleanupFailure, StringComparison.Ordinal);
        Assert.Contains("cache retirement failed", result.CleanupFailure, StringComparison.Ordinal);
        Assert.Same(source.Streams[1], result.UnretiredInput);
        Assert.Same(cache, result.UnretiredCache);
        Assert.True(result.UnretiredInput!.CanRead);
        Assert.Equal(0, source.DisposeCalls);
        Assert.Equal(1, cache!.DisposeCalls);
        Assert.Equal(["stream:1", "cache", "stream:2", "cache-dispose"], source.Events);
        using var package = new BlendTestPackage(output);
        Assert.Equal(2, package.Root.GetProperty("packageVersion").GetInt32());
        source.Streams[1].DisposeFailure = null;
        cache.DisposeFailure = null;
        await result.UnretiredInput.DisposeAsync();
        await result.UnretiredCache!.DisposeAsync();
        Assert.False(source.Streams[1].CanRead);
    }

    /// <summary>A full-reader failure cleans its owned input and scope without creating an output or stage.</summary>
    [Fact]
    public async Task ReaderFailureRetiresInputAndCacheWithoutPublishing()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var reader = new ModelPackageTestReader
            { OnRead = (_, _, _) => throw new InvalidDataException("broken fixture") };

        var result = await Operation(reader)
            .ExecuteAsync(Request(source, input, output), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Failed, result.Outcome);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("broken fixture", result.Reason, StringComparison.Ordinal);
        Assert.Null(result.Coverage);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
        Assert.Equal(["stream:1", "cache", "stream:2", "cache-dispose"], source.Events);
    }

    /// <summary>Rejected content never reaches memory admission, cache creation or full model reading.</summary>
    /// <param name="signature">The tiny unsupported or unrelated signature.</param>
    /// <param name="outcome">The expected compact recognition outcome.</param>
    [Theory]
    [InlineData("UNS1", ModelItemOutcome.Unsupported)]
    [InlineData("text", ModelItemOutcome.NotAModel)]
    public async Task UnrecognizedOrUnsupportedContentStopsBeforeAdmission(string signature, ModelItemOutcome outcome)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var item = source.Add(bytes: Encoding.ASCII.GetBytes(signature));
        var input = ModelInputItem.File(item, Path.Combine(tree.Root, "input.nif"));
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var reader = new ModelPackageTestReader();
        var operation = new ModelPackageOperation(new ModelSourceRegistry([reader]),
            new ModelMemoryGate(() => throw new InvalidOperationException("Rejected content cannot observe memory.")));
        var request = new ModelPackageRequest(input, output,
            _ => throw new InvalidOperationException("Rejected content cannot create a cache."),
            _ => throw new InvalidOperationException("Rejected content cannot estimate memory."));

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(1, result.ExitCode);
        Assert.Single(source.Opened);
        Assert.Empty(reader.Reads);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>Sequential requests require a fresh cache; rejecting a reused scope does not dispose it again.</summary>
    [Fact]
    public async Task ReusedCacheIsRejectedWithoutReopeningOrRetiringItAgain()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var reader = new ModelPackageTestReader();
        var operation = Operation(reader);
        var cache = new ModelPackageTestCache(source.Events);
        var first = await operation.ExecuteAsync(
            new ModelPackageRequest(input, Path.Combine(tree.OutputDirectory, "first.zip"), _ => cache, Estimate),
            TestContext.Current.CancellationToken);
        var second = await operation.ExecuteAsync(
            new ModelPackageRequest(input, Path.Combine(tree.OutputDirectory, "second.zip"), _ => cache, Estimate),
            TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Converted, first.Outcome);
        Assert.Equal(ModelItemOutcome.Failed, second.Outcome);
        Assert.Equal(1, second.ExitCode);
        Assert.Contains("reused", second.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, cache.DisposeCalls);
        Assert.Single(reader.Reads);
        Assert.Equal(3, source.Opened.Count);
        Assert.Null(second.UnretiredCache);
        Assert.False(File.Exists(Path.Combine(tree.OutputDirectory, "second.zip")));
        var third = await operation.ExecuteAsync(
            Request(source, input, Path.Combine(tree.OutputDirectory, "third.zip")),
            TestContext.Current.CancellationToken);
        Assert.Equal(ModelItemOutcome.Converted, third.Outcome);
        Assert.Equal(2, reader.Reads.Count);
    }

    /// <summary>An active operation rejects a second request while the original read still retires normally.</summary>
    [Fact]
    public async Task ConcurrentExecutionIsRejectedWithoutDisturbingOriginalPublication()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var reader = new ModelPackageTestReader
        {
            OnRead = (_, _, token) =>
            {
                entered.TrySetResult();
                release.Wait(token);
            }
        };
        var operation = Operation(reader);
        var output = Path.Combine(tree.OutputDirectory, "first.zip");
        var running = operation.ExecuteAsync(Request(source, input, output), TestContext.Current.CancellationToken);
        ModelPackageResult result;
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Throws<InvalidOperationException>(() =>
            {
                _ = operation.ExecuteAsync(Request(source, input, Path.Combine(tree.OutputDirectory, "second.zip")),
                    TestContext.Current.CancellationToken);
            });
        }
        finally
        {
            release.Set();
            result = await running;
        }

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Single(reader.Reads);
        Assert.Equal(2, source.Opened.Count);
        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
    }

    /// <summary>Creates an exact directly named input with a nonexistent physical mapping.</summary>
    private static ModelInputItem Input(BlendTestTree tree, ModelPackageTestSource source)
    {
        return ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
    }

    /// <summary>Admits only tiny synthetic work without observing the host's physical memory.</summary>
    private static ModelPackageOperation Operation(ModelPackageTestReader reader)
    {
        return new ModelPackageOperation(new ModelSourceRegistry([reader]),
            new ModelMemoryGate(() => new ModelMemorySample(16L * 1024 * 1024 * 1024)));
    }

    /// <summary>Declares the exact fixture bytes with no companions.</summary>
    private static ModelMemoryEstimate Estimate(ModelInputItem input)
    {
        return new ModelMemoryEstimate(input.Source.Length!.Value, 0, "Four fixture bytes, no companions.");
    }

    /// <summary>Supplies a fresh scope and optional publication observer for one destination.</summary>
    private static ModelPackageRequest Request(ModelPackageTestSource source, ModelInputItem input, string output,
        bool overwrite = false, IProgress<ModelWriteProgress>? progress = null)
    {
        return new ModelPackageRequest(input, output, _ => new ModelPackageTestCache(source.Events), Estimate,
            new ModelConvertOptions("blend", overwrite: overwrite), progress: progress);
    }
}
