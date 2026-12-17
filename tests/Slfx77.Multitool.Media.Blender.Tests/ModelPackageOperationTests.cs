// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Core.Models.Sources;
using Slfx77.Multitool.Media.Blender.Operations;
using Xunit;
using Xunit.Sdk;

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
        if (existing)
        {
            await File.WriteAllTextAsync(output, "previous", TestContext.Current.CancellationToken);
        }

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
        {
            Assert.Equal("previous", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        }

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

    /// <summary>Literal source values precede planning; the package's root scale never replaces source values.</summary>
    [Theory]
    [InlineData(ModelNativeDetail.Metadata)]
    [InlineData(ModelNativeDetail.Full)]
    public async Task SnapshotCapturesOriginalConversionDocumentAndContext(ModelNativeDetail nativeDetail)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        using var snapshot = new SnapshotStream();
        ModelCompanionResolver resolver = (_, _, token) =>
        {
            token.ThrowIfCancellationRequested();
            return ValueTask.FromResult<IReadOnlyList<ModelSourceItem>>([]);
        };
        var reader = new SnapshotReader((item, context) =>
        {
            Assert.Same(input.Source, item);
            Assert.Same(resolver, context.CompanionResolver);
            Assert.Equal(nativeDetail, context.NativeDetail);
            Assert.Equal("original-option", context.AppOptions["variant"]);
            source.Events.Add("source-literal");
            var document = SnapshotDocument(item.Reference, context.Purpose, context.NativeDetail);
            var native = Assert.Single(document.NativeStates);
            Assert.Equal(nativeDetail == ModelNativeDetail.Full, native.HasRawContent);
            Assert.Equal(nativeDetail == ModelNativeDetail.Full ? 4 : 0, native.RawByteLength);
            // Explicitly empty retained bytes must remain distinct from Metadata's absent raw bytes.
            var empty = new SceneNativeState(native.Target, native.Kind, native.Version, native.PayloadJson,
                rawBytes: ReadOnlyMemory<byte>.Empty);
            Assert.True(empty.HasRawContent);
            Assert.Equal(0, empty.RawByteLength);
            return document;
        });
        var options = new Dictionary<string, string> { ["variant"] = "original-option" };
        snapshot.OnFirstWrite = () =>
        {
            Assert.False(File.Exists(output));
            Assert.True(source.Streams[1].CanRead);
            Assert.DoesNotContain("cache-dispose", source.Events);
            source.Events.Add("source-write");
        };
        snapshot.OnFlush = () => source.Events.Add("source-flush");
        var request = new ModelPackageRequest(input, output, _ => new ModelPackageTestCache(source.Events), Estimate,
            new ModelConvertOptions("blend", 3), nativeDetail, options, resolver,
            new BlendTestProgress(_ =>
            {
                Assert.Equal(1, snapshot.FlushCalls);
                AssertOriginalSnapshot(snapshot.Bytes, input.Source.Reference, nativeDetail);
                source.Events.Add("package");
            }), snapshot);
        options["variant"] = "mutated-after-request";

        var result = await Operation(reader).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.True(result.Outcome == ModelItemOutcome.Converted, result.Reason);
        Assert.Equal(0, result.ExitCode);
        Assert.Single(reader.Inner.Reads);
        Assert.Equal(ModelReadPurpose.Conversion, reader.Inner.Reads[0].Context.Purpose);
        Assert.Equal([
            "stream:1", "cache", "source-literal", "source-write", "source-flush", "package",
            "stream:2", "cache-dispose"
        ], source.Events);
        AssertOriginalSnapshot(snapshot.Bytes, input.Source.Reference, nativeDetail);
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.DisposeCalls);
        using var package = new BlendTestPackage(output);
        Assert.Equal(6d, package.Root.GetProperty("root").GetProperty("scale").GetDouble());
        Assert.Equal(snapshot.Bytes, package.Read("source/model-document.json"));
        // The independent expected document is constructed from fixture declarations, never from the output package.
        using var expected = new MemoryStream();
        ModelDocumentJsonWriter.Write(expected,
            SnapshotDocument(input.Source.Reference, ModelReadPurpose.Conversion, nativeDetail),
            TestContext.Current.CancellationToken);
        Assert.Equal(expected.ToArray(), snapshot.Bytes);
        using var inspection = new MemoryStream();
        ModelDocumentJsonWriter.Write(inspection,
            SnapshotDocument(input.Source.Reference, ModelReadPurpose.Inspection, nativeDetail),
            TestContext.Current.CancellationToken);
        Assert.False(inspection.ToArray().AsSpan().SequenceEqual(snapshot.Bytes));
    }

    /// <summary>Equal counts, self-consistent JSON and retained package hashes cannot replace literal source expectations.</summary>
    [Theory]
    [InlineData("source-id")]
    [InlineData("native-byte")]
    [InlineData("unused-material-swap")]
    [InlineData("source-scalar")]
    public void SnapshotLiteralOracleRejectsIndependentMutations(string mutation)
    {
        var reference = new AssetReference("source-guid-original", "model.nif", "occurrence:7");
        using var original = new MemoryStream();
        ModelDocumentJsonWriter.Write(original,
            SnapshotDocument(reference, ModelReadPurpose.Conversion, ModelNativeDetail.Full),
            TestContext.Current.CancellationToken);
        AssertOriginalSnapshot(original.ToArray(), reference, ModelNativeDetail.Full);
        var root = JsonNode.Parse(original.ToArray())!.AsObject();
        var document = root["document"]!;
        switch (mutation)
        {
            case "source-id": document["sourceIdentity"] = "source-guid-substituted"; break;
            case "native-byte":
                document["nativeStates"]![0]!["rawContent"] = Convert.ToBase64String([0, 255, 7, 8]); break;
            case "unused-material-swap":
                var materials = document["materials"]!.AsArray();
                var first = materials[0]!.DeepClone();
                materials[0] = materials[1]!.DeepClone();
                materials[1] = first;
                break;
            case "source-scalar": document["units"]!["metersPerUnit"] = 3; break;
            default: throw new ArgumentOutOfRangeException(nameof(mutation));
        }

        var changed = Encoding.UTF8.GetBytes(root.ToJsonString());
        Assert.IsAssignableFrom<XunitException>(
            Record.Exception(() => AssertOriginalSnapshot(changed, reference, ModelNativeDetail.Full)));
    }

    /// <summary>A structurally valid source that needs material preparation is captured before Plan refuses it.</summary>
    [Fact]
    public async Task SnapshotCompletesBeforeWriterPlanningRefusal()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        using var snapshot = new SnapshotStream();
        var reader = new SnapshotReader((item, context) =>
            SnapshotDocument(item.Reference, context.Purpose, context.NativeDetail, true));
        var result = await Operation(reader).ExecuteAsync(SnapshotRequest(source, input,
            Path.Combine(tree.OutputDirectory, "result.zip"), snapshot), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Unsupported, result.Outcome);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("snapshot-test-required", result.Reason, StringComparison.Ordinal);
        Assert.Null(result.PlannedFidelity);
        Assert.NotNull(result.Coverage);
        Assert.Equal(1, snapshot.FlushCalls);
        using var json = JsonDocument.Parse(snapshot.Bytes);
        Assert.Equal("conversion-source", json.RootElement.GetProperty("document").GetProperty("name").GetString());
        Assert.Equal("snapshot-test-required", json.RootElement.GetProperty("document").GetProperty("materials")[0]
            .GetProperty("source").GetProperty("requiredPreparation").GetProperty("code").GetString());
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.DisposeCalls);
        Assert.All(source.Streams, stream => Assert.False(stream.CanRead));
    }

    /// <summary>Partial write, final flush and mid-snapshot cancellation all stop before a package is planned or staged.</summary>
    [Theory]
    [InlineData("write")]
    [InlineData("flush")]
    [InlineData("cancel")]
    public async Task SnapshotFailureRetiresReadAndPreventsPublication(string failure)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var snapshot = new SnapshotStream
        {
            WriteFailure = failure == "write" ? new IOException("snapshot write failed") : null,
            FlushFailure = failure == "flush" ? new IOException("snapshot flush failed") : null,
            OnFirstWrite = failure == "cancel" ? cancellation.Cancel : null
        };
        var reader = new SnapshotReader((item, context) =>
            SnapshotDocument(item.Reference, context.Purpose, context.NativeDetail, padding: 150000));
        var result = await Operation(reader).ExecuteAsync(SnapshotRequest(source, input,
            Path.Combine(tree.OutputDirectory, "result.zip"), snapshot), cancellation.Token);

        Assert.Equal(failure == "cancel" ? ModelItemOutcome.Canceled : ModelItemOutcome.Failed, result.Outcome);
        Assert.Equal(failure == "cancel" ? 130 : 1, result.ExitCode);
        if (failure != "cancel")
        {
            Assert.Contains("snapshot " + failure + " failed", result.Reason, StringComparison.Ordinal);
        }

        Assert.True(snapshot.Bytes.Length > 0);
        Assert.Null(result.PlannedFidelity);
        Assert.NotNull(result.Coverage);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.DisposeCalls);
        Assert.Equal(["stream:1", "cache", "stream:2", "cache-dispose"], source.Events);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>A disposed borrowed sink is rechecked before an existing-output skip or any source/memory work.</summary>
    [Fact]
    public async Task SnapshotCapabilityIsRecheckedBeforeExistingOutputSkip()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        await File.WriteAllTextAsync(output, "existing", TestContext.Current.CancellationToken);
        using var snapshot = new SnapshotStream();
        var request = SnapshotRequest(source, input, output, snapshot);
        await snapshot.DisposeAsync();
        var operation = new ModelPackageOperation(new ModelSourceRegistry([new ModelPackageTestReader()]),
            new ModelMemoryGate(() => throw new InvalidOperationException("No memory observation.")));

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Failed, result.Outcome);
        Assert.Contains("writable", result.Reason, StringComparison.Ordinal);
        Assert.Empty(source.Opened);
        Assert.Null(result.MemoryUsage);
        Assert.Equal("existing", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        Assert.Empty(snapshot.Bytes);
    }

    /// <summary>Only Converted/exit 0 qualifies a capture; both early and post-read skips preserve the competing ZIP.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotDoesNotConvertSkipIntoPairSuccess(bool afterRead)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var competing = Path.Combine(tree.Root, "competing.zip");
        await File.WriteAllTextAsync(afterRead ? competing : output, "competing",
            TestContext.Current.CancellationToken);
        using var snapshot = new SnapshotStream();
        var request = SnapshotRequest(source, input, output, snapshot,
            afterRead ? new BlendTestProgress(_ => File.Move(competing, output)) : null);

        var result = await Operation(new ModelPackageTestReader())
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Skipped, result.Outcome);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(0, result.BytesWritten);
        Assert.Equal(afterRead ? 1 : 0, snapshot.FlushCalls);
        Assert.Equal(afterRead, snapshot.Bytes.Length > 0);
        Assert.Equal("competing", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal([output], Directory.GetFiles(tree.OutputDirectory));
        Assert.True(snapshot.CanWrite);
    }

    /// <summary>Pre-cancel and full-reader failure leave the snapshot untouched and do not create a ZIP.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotIsUntouchedBeforeSuccessfulRead(bool preCanceled)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        using var snapshot = new SnapshotStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = new ModelPackageTestReader { OnRead = (_, _, _) => throw new InvalidDataException("read failed") };
        var request = SnapshotRequest(source, input, Path.Combine(tree.OutputDirectory, "result.zip"), snapshot);
        if (preCanceled)
        {
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                Operation(reader).ExecuteAsync(request, cancellation.Token));
            Assert.Empty(source.Opened);
        }
        else
        {
            var result = await Operation(reader).ExecuteAsync(request, cancellation.Token);
            Assert.Equal(ModelItemOutcome.Failed, result.Outcome);
            Assert.Contains("read failed", result.Reason, StringComparison.Ordinal);
            Assert.All(source.Streams, stream => Assert.False(stream.CanRead));
        }

        Assert.Empty(snapshot.Bytes);
        Assert.Equal(0, snapshot.FlushCalls);
        Assert.True(snapshot.CanWrite);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>The snapshot does not alter committed-output accounting for late cancellation or failed retirement.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SnapshotPreservesPublishedOutcomeAndCleanupFailure(bool failRetirement)
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        using var snapshot = new SnapshotStream();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        ModelPackageTestCache? cache = null;
        var request = new ModelPackageRequest(input, output,
            _ => cache = new ModelPackageTestCache(source.Events)
            {
                OnDispose = () =>
                {
                    Assert.True(File.Exists(output));
                    Assert.Equal(1, snapshot.FlushCalls);
                    cancellation.Cancel();
                },
                DisposeFailure = failRetirement ? new IOException("cache retirement failed") : null
            }, Estimate, null, ModelNativeDetail.Metadata, null, null, null, snapshot);

        var result = await Operation(new ModelPackageTestReader()).ExecuteAsync(request, cancellation.Token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(failRetirement ? 1 : 0, result.ExitCode);
        Assert.True(File.Exists(output));
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.DisposeCalls);
        if (failRetirement)
        {
            Assert.Contains("cache retirement failed", result.CleanupFailure, StringComparison.Ordinal);
            Assert.Same(cache, result.UnretiredCache);
            cache!.DisposeFailure = null;
            await result.UnretiredCache!.DisposeAsync();
        }
        else
        {
            Assert.Null(result.CleanupFailure);
        }
    }

    /// <summary>An invalid direct alias is never written; ordinary ownership still retires the opened input.</summary>
    [Fact]
    public async Task SnapshotAliasOfOwnedInputIsRejectedAndInputStillRetires()
    {
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var original = source.Add();
        using var aliased = new MemoryStream();
        aliased.Write("MDL1"u8);
        aliased.Position = 0;
        await using var aliasSource = new SnapshotAliasSource(source, aliased);
        var item = new ModelSourceItem(aliasSource, original.Entry);
        var input = ModelInputItem.File(item, Path.Combine(tree.Root, "input.nif"));
        var output = Path.Combine(tree.OutputDirectory, "result.zip");
        var request = new ModelPackageRequest(input, output, _ => new ModelPackageTestCache(source.Events), Estimate,
            null, ModelNativeDetail.Metadata, null, null, null, aliased);

        var result = await Operation(new ModelPackageTestReader())
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Failed, result.Outcome);
        Assert.Contains("aliases the opened input", result.Reason, StringComparison.Ordinal);
        Assert.Equal("MDL1"u8.ToArray(), aliased.ToArray());
        Assert.False(aliased.CanRead);
        Assert.False(aliased.CanWrite);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Null(result.PlannedFidelity);
        Assert.Equal(2, aliasSource.OpenCalls);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
        Assert.Equal(["stream:1", "cache", "cache-dispose"], source.Events);
    }

    /// <summary>The unchanged five-second monitor cancels a cooperative source sink without closing it.</summary>
    [Fact]
    public async Task SnapshotSerializationRemainsInsideMemoryWatchdog()
    {
        const long gib = 1024L * 1024 * 1024;
        using var tree = new BlendTestTree();
        await using var source = new ModelPackageTestSource();
        var input = Input(tree, source);
        var available = 8 * gib;
        var operationToken = CancellationToken.None;
        var reader = new SnapshotReader((item, context) =>
            SnapshotDocument(item.Reference, context.Purpose, context.NativeDetail, padding: 150000));
        reader.Inner.OnRead = (_, _, token) => operationToken = token;
        using var snapshot = new SnapshotStream
        {
            OnFirstWrite = () =>
            {
                Interlocked.Exchange(ref available, gib);
                // Only this synthetic sink cooperates from within its synchronous Write. Production cannot interrupt
                // arbitrary caller code or close a borrowed stream to force cancellation.
                if (!operationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(20)))
                {
                    throw new TimeoutException("The ordinary memory watchdog did not cancel the cooperative sink.");
                }

                operationToken.ThrowIfCancellationRequested();
            }
        };
        var operation = new ModelPackageOperation(new ModelSourceRegistry([reader]),
            new ModelMemoryGate(() => new ModelMemorySample(Interlocked.Read(ref available))));

        var result = await operation.ExecuteAsync(SnapshotRequest(source, input,
                Path.Combine(tree.OutputDirectory, "result.zip"), snapshot), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(ModelItemOutcome.Failed, result.Outcome);
        Assert.Equal("Memory watchdog stopped packaging.", result.Reason);
        Assert.Equal(gib, result.MemoryUsage!.MinimumAvailableBytes);
        Assert.NotNull(result.Coverage);
        Assert.Null(result.PlannedFidelity);
        Assert.True(snapshot.Bytes.Length > 0);
        Assert.Equal(0, snapshot.FlushCalls);
        Assert.True(snapshot.CanWrite);
        Assert.Equal(0, snapshot.DisposeCalls);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Empty(Directory.GetFiles(tree.OutputDirectory));
    }

    /// <summary>Creates an exact directly named input with a nonexistent physical mapping.</summary>
    private static ModelInputItem Input(BlendTestTree tree, ModelPackageTestSource source)
    {
        return ModelInputItem.File(source.Add(), Path.Combine(tree.Root, "input.nif"));
    }

    /// <summary>Admits only tiny synthetic work without observing the host's physical memory.</summary>
    private static ModelPackageOperation Operation(IModelSourceReader reader)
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

    /// <summary>
    ///     Creates a package request with a fresh scoped cache, metadata native detail and a borrowed snapshot
    ///     destination.
    /// </summary>
    /// <param name="source">Source whose event log receives cache lifetime events.</param>
    /// <param name="input">Model input processed by the operation.</param>
    /// <param name="output">Package output path.</param>
    /// <param name="snapshot">Caller-owned stream receiving the original document snapshot.</param>
    /// <param name="progress">Optional operation progress observer.</param>
    private static ModelPackageRequest SnapshotRequest(ModelPackageTestSource source, ModelInputItem input,
        string output, Stream snapshot, IProgress<ModelWriteProgress>? progress = null)
    {
        return new ModelPackageRequest(input, output, _ => new ModelPackageTestCache(source.Events), Estimate,
            null, ModelNativeDetail.Metadata, null, null, progress, snapshot);
    }

    /// <summary>
    ///     Builds a source-identity fixture with unused materials and native provenance, varying purpose, retained bytes
    ///     and optional preparation refusal.
    /// </summary>
    /// <param name="reference">Literal source identity stored in the fixture.</param>
    /// <param name="purpose">Selects conversion or inspection control names and units.</param>
    /// <param name="detail">Full detail retains four native bytes; other detail omits them.</param>
    /// <param name="requiresPreparation">Adds an unresolved preparation requirement to the first material.</param>
    /// <param name="padding">Number of filler characters, or zero for the literal extras JSON fixture.</param>
    private static ModelDocument SnapshotDocument(AssetReference reference, ModelReadPurpose purpose,
        ModelNativeDetail detail, bool requiresPreparation = false, int padding = 0)
    {
        var minimal = BlendTestScenes.Minimal();
        var conversion = purpose == ModelReadPurpose.Conversion;
        var first = new SceneMaterial("unused-first", Vector4.One)
        {
            Source = requiresPreparation
                ? new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
                    requiredPreparation: new SceneMaterialPreparationRequirement("snapshot-test-required",
                        "Unresolved source operation."))
                : null
        };
        var companion = new AssetReference("companion-guid-original", "unused/native.bin", "entry:19");
        return new ModelDocument("fixture.nif", conversion ? "conversion-source" : "inspection-control",
            minimal.Scenes, minimal.Nodes, minimal.Meshes,
            [first, new SceneMaterial("unused-second", new Vector4(0.25f, 0.5f, 0.75f, 1))],
            sourceIdentity: reference.ToString(),
            extrasJson: padding == 0
                ? "{ \"z\" : 7, \"a\" : null }"
                : "{\"padding\":\"" + new string('x', padding) + "\"}",
            units: new SceneUnits(conversion ? 2 : 5, SceneValueProvenance.Authored, "literal-source-units"),
            sourceBasis: BlendTestScenes.ZUp,
            nativeStates:
            [
                new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.original", 3,
                    "{ \"opaque\" : [9, 2], \"empty\" : \"\" }",
                    new SceneSourceLocation("companion-guid-original", "block:17", 12, 4, companion),
                    detail == ModelNativeDetail.Full
                        ? new ReadOnlyMemory<byte>([0, 255, 7, 9])
                        : (ReadOnlyMemory<byte>?)null)
            ]);
    }

    /// <summary>
    ///     Checks literal conversion-snapshot fields, unused material order, provenance and native-byte presence rather
    ///     than trusting package self-consistency.
    /// </summary>
    /// <param name="bytes">Serialized document snapshot to inspect.</param>
    /// <param name="reference">Expected original source identity.</param>
    /// <param name="detail">Expected native-byte retention level.</param>
    private static void AssertOriginalSnapshot(byte[] bytes, AssetReference reference, ModelNativeDetail detail)
    {
        using var json = JsonDocument.Parse(bytes);
        Assert.Equal(1, json.RootElement.GetProperty("schemaVersion").GetInt32());
        var document = json.RootElement.GetProperty("document");
        Assert.Equal("conversion-source", document.GetProperty("name").GetString());
        Assert.Equal(reference.ToString(), document.GetProperty("sourceIdentity").GetString());
        Assert.Equal("{ \"z\" : 7, \"a\" : null }", document.GetProperty("extrasJson").GetString());
        Assert.Equal(2d, document.GetProperty("units").GetProperty("metersPerUnit").GetDouble());
        Assert.Collection(document.GetProperty("materials").EnumerateArray(),
            material => Assert.Equal("unused-first", material.GetProperty("name").GetString()),
            material => Assert.Equal("unused-second", material.GetProperty("name").GetString()));
        Assert.Equal([0.25f, 0.5f, 0.75f, 1f], document.GetProperty("materials")[1].GetProperty("baseColor")
            .EnumerateArray().Select(value => value.GetSingle()).ToArray());
        var native = Assert.Single(document.GetProperty("nativeStates").EnumerateArray());
        Assert.Equal("fixture.original", native.GetProperty("kind").GetString());
        Assert.Equal(3, native.GetProperty("version").GetInt32());
        Assert.Equal("{ \"opaque\" : [9, 2], \"empty\" : \"\" }", native.GetProperty("payloadJson").GetString());
        var location = native.GetProperty("sourceLocation");
        Assert.Equal("companion-guid-original", location.GetProperty("sourceIdentity").GetString());
        Assert.Equal("block:17", location.GetProperty("elementIdentity").GetString());
        Assert.Equal(12, location.GetProperty("byteOffset").GetInt64());
        Assert.Equal(4, location.GetProperty("byteLength").GetInt64());
        var asset = location.GetProperty("assetReference");
        Assert.Equal("companion-guid-original", asset.GetProperty("sourceId").GetString());
        Assert.Equal("unused/native.bin", asset.GetProperty("path").GetString());
        Assert.Equal("entry:19", asset.GetProperty("occurrenceId").GetString());
        Assert.Equal(detail == ModelNativeDetail.Full, native.GetProperty("hasRawContent").GetBoolean());
        Assert.Equal(detail == ModelNativeDetail.Full ? 4 : 0, native.GetProperty("rawByteLength").GetInt32());
        if (detail == ModelNativeDetail.Full)
        {
            Assert.Equal(new byte[] { 0, 255, 7, 9 }, native.GetProperty("rawContent").GetBytesFromBase64());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, native.GetProperty("rawContent").ValueKind);
        }
    }

    /// <summary>
    ///     Wraps the ordinary fixture reader while replacing its decoded document with a caller-supplied snapshot
    ///     fixture.
    /// </summary>
    /// <param name="document">Factory called after the inner read succeeds; its result replaces only the document.</param>
    private sealed class SnapshotReader(Func<ModelSourceItem, ModelReadContext, ModelDocument> document)
        : IModelSourceReader
    {
        internal ModelPackageTestReader Inner { get; } = new();

        /// <summary>Exposes the inner fixture reader format identifier.</summary>
        public string FormatId => Inner.FormatId;

        /// <summary>Declares that inspection does not require pixel decoding.</summary>
        public bool SupportsInspectionWithoutPixelDecoding => true;

        /// <summary>Delegates format recognition to the inner fixture reader.</summary>
        /// <param name="candidate">Candidate passed unchanged to the inner probe.</param>
        public ModelProbeResult Probe(ModelSourceCandidate candidate)
        {
            return Inner.Probe(candidate);
        }

        /// <summary>Performs the inner read, then substitutes the factory document while preserving the returned coverage.</summary>
        /// <param name="item">Source item passed to the inner reader and document factory.</param>
        /// <param name="context">Read purpose and detail supplied to both operations.</param>
        /// <param name="cancellationToken">Token forwarded to the inner read; the document factory has no token parameter.</param>
        public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
        {
            var read = Inner.Read(item, context, cancellationToken);
            return new ModelReadResult(document(item, context), read.Coverage);
        }
    }

    /// <summary>A tiny forward-only borrowed sink; any accidental seek, position access or close is observable.</summary>
    private sealed class SnapshotStream : Stream
    {
        private readonly MemoryStream _bytes = new();

        /// <summary>Returns a copy of all snapshot bytes accumulated so far.</summary>
        internal byte[] Bytes => _bytes.ToArray();

        internal int DisposeCalls { get; private set; }
        internal int FlushCalls { get; private set; }
        internal Action? OnFirstWrite { get; set; }
        internal Action? OnFlush { get; set; }
        internal Exception? WriteFailure { get; init; }
        internal Exception? FlushFailure { get; init; }

        /// <summary>Reports that the snapshot sink does not support reading.</summary>
        public override bool CanRead => false;

        /// <summary>Reports that the snapshot sink does not support seeking.</summary>
        public override bool CanSeek => false;

        /// <summary>Reports writable until a managed disposal call has been observed.</summary>
        public override bool CanWrite => DisposeCalls == 0;

        /// <summary>Throws because querying the forward-only sink length is unsupported.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects both reading and setting position so accidental seek-dependent snapshot writes are observable.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Converts the requested array slice to a span and delegates to the recording write path.</summary>
        /// <param name="buffer">Buffer containing the bytes to append.</param>
        /// <param name="offset">Start of the buffer slice.</param>
        /// <param name="count">Number of bytes in the slice.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        /// <summary>
        ///     Appends bytes, invokes the first-write callback while the prior buffer is empty, then throws any configured
        ///     write failure.
        /// </summary>
        /// <param name="buffer">Bytes appended after checking that managed disposal has not occurred.</param>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(DisposeCalls != 0, this);
            var first = _bytes.Length == 0;
            _bytes.Write(buffer);
            if (first)
            {
                OnFirstWrite?.Invoke();
            }

            if (WriteFailure is { } failure)
            {
                throw failure;
            }
        }

        /// <summary>
        ///     Counts a flush and invokes its callback before throwing any configured failure; rejects calls after managed
        ///     disposal.
        /// </summary>
        public override void Flush()
        {
            ObjectDisposedException.ThrowIf(DisposeCalls != 0, this);
            FlushCalls++;
            OnFlush?.Invoke();
            if (FlushFailure is { } failure)
            {
                throw failure;
            }
        }

        /// <summary>Counts managed disposal calls and disposes the backing buffer before invoking base stream disposal.</summary>
        /// <param name="disposing">Whether this is managed disposal; false leaves the backing buffer untouched.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCalls++;
                _bytes.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>Always rejects reading from the forward-only snapshot sink.</summary>
        /// <param name="buffer">Unused destination buffer.</param>
        /// <param name="offset">Unused destination offset.</param>
        /// <param name="count">Unused requested byte count.</param>
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Always rejects seeking in the forward-only snapshot sink.</summary>
        /// <param name="offset">Unused requested offset.</param>
        /// <param name="origin">Unused seek origin.</param>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Always rejects resizing the forward-only snapshot sink.</summary>
        /// <param name="value">Unused requested length.</param>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Recognition owns an ordinary stream; only the full read intentionally receives the invalid alias.</summary>
    private sealed class SnapshotAliasSource(ModelPackageTestSource inner, Stream aliased) : IAssetSource
    {
        internal int OpenCalls { get; private set; }

        /// <summary>Exposes the wrapped asset source identity.</summary>
        public string Id => inner.Id;

        /// <summary>Exposes the wrapped asset source display name.</summary>
        public string DisplayName => inner.DisplayName;

        /// <summary>Exposes the wrapped source path comparison rules.</summary>
        public StringComparer PathComparer => inner.PathComparer;

        /// <summary>Delegates metadata enumeration to the wrapped source with the supplied prefix and cancellation token.</summary>
        /// <param name="prefix">Optional path prefix passed unchanged.</param>
        /// <param name="cancellationToken">Cancellation token forwarded to the wrapped enumeration.</param>
        public IAsyncEnumerable<AssetEntry> EnumerateAsync(string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            return inner.EnumerateAsync(prefix, cancellationToken);
        }

        /// <summary>
        ///     Checks cancellation, delegates the first open, and returns the same borrowed aliased stream on every later
        ///     open.
        /// </summary>
        /// <param name="reference">Asset reference used only by the delegated first open.</param>
        /// <param name="cancellationToken">Checked before counting the open and forwarded on the first call.</param>
        public ValueTask<Stream> OpenReadAsync(AssetReference reference, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenCalls++;
            return OpenCalls == 1 ? inner.OpenReadAsync(reference, cancellationToken) : ValueTask.FromResult(aliased);
        }

        /// <summary>Completes without disposing either the wrapped source or the borrowed aliased stream.</summary>
        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
