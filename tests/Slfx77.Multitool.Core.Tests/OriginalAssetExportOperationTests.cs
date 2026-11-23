using System.Security.Cryptography;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies original bytes, portable outputs, bounded copying and independent source/job ownership.</summary>
public sealed class OriginalAssetExportOperationTests
{
    /// <summary>Short nonseekable reads preserve every byte, output identity and hash with at most a 64 KiB copy buffer.</summary>
    [Fact]
    public async Task CopiesOriginalBytesAcrossShortReadsAndDisposesOnlyStreams()
    {
        using var folder = new OriginalExportTestDirectory();
        var bytes = Enumerable.Range(0, 160003).Select(index => (byte)(index * 31)).ToArray();
        var stream = new OriginalExportTestStream(bytes, 5003);
        await using var source = new OriginalExportTestSource(_ => stream);
        var observations = new List<OriginalAssetExportProgress>();
        var request = Request(source, folder, bytes.Length, "nested/original.wav") with
        {
            Progress = new OriginalExportTestProgress(observations.Add)
        };
        var result =
            await new OriginalAssetExportOperation().ExecuteAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(source.Reference, result.Reference);
        Assert.Equal("nested/original.wav", result.RelativePath);
        Assert.Equal(Path.Combine(folder.Output, "nested", "original.wav"), result.OutputPath);
        Assert.Equal(bytes.Length, result.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Sha256);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(result.OutputPath, TestContext.Current.CancellationToken));
        Assert.Equal(65536, stream.MaximumRequested);
        Assert.Equal(1, stream.Disposals);
        Assert.Equal(0, source.Disposals);
        Assert.Equal(bytes.Length, observations[^1].BytesWritten);
        Assert.All(observations, value => Assert.Equal(source.Reference, value.Reference));
        Assert.All(observations, value => Assert.Equal(bytes.Length, value.ExpectedLength));
        Assert.True(observations.Zip(observations.Skip(1))
            .All(pair => pair.First.BytesWritten < pair.Second.BytesWritten));
        AssertNoTemporaryFiles(folder.Output);
    }

    /// <summary>A valid empty original produces an empty file and the standard empty-payload digest.</summary>
    [Fact]
    public async Task EmptyPayloadCommitsWithoutInventedData()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([]);
        await using var source = new OriginalExportTestSource(_ => stream);
        var result =
            await new OriginalAssetExportOperation().ExecuteAsync(Request(source, folder, 0),
                TestContext.Current.CancellationToken);
        Assert.Equal(0, result.Length);
        Assert.Equal(0, new FileInfo(result.OutputPath).Length);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", result.Sha256);
        Assert.Equal(1, stream.Disposals);
    }

    /// <summary>A filesystem-safe Unicode-whitespace name remains the adapter's exact planned destination.</summary>
    [Fact]
    public async Task PlannedUnicodeWhitespaceFilenameIsPreserved()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3]);
        await using var source = new OriginalExportTestSource(_ => stream);
        var result = await new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 3, "\u00a0"), TestContext.Current.CancellationToken);
        Assert.Equal("\u00a0", result.RelativePath);
        Assert.Equal(Path.Combine(folder.Output, "\u00a0"), result.OutputPath);
        Assert.Equal(new byte[] { 1, 2, 3 },
            await File.ReadAllBytesAsync(result.OutputPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Both truncated and excess source data are refused without publishing a partial final file.</summary>
    /// <param name="expectedLength">The incorrect size declared for the four-byte fixture.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public async Task DeclaredLengthMismatchRemovesTemporaryOutput(int expectedLength)
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3, 4], 2);
        await using var source = new OriginalExportTestSource(_ => stream);
        await Assert.ThrowsAsync<InvalidDataException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, expectedLength), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Output));
        Assert.Equal(1, stream.Disposals);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A pre-canceled operation neither opens the source nor creates output directories.</summary>
    [Fact]
    public async Task PreCancellationDoesNotOpenOrCreateAnything()
    {
        using var folder = new OriginalExportTestDirectory();
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 1), new CancellationToken(true)));
        Assert.Equal(0, source.Opens);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>Cancellation after a successful temporary write prevents publication and retires the open stream.</summary>
    [Fact]
    public async Task CancellationAfterProgressPreservesCompletedEarlierOutput()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3, 4], 2);
        await using var source = new OriginalExportTestSource(_ => stream);
        Directory.CreateDirectory(folder.Output);
        var previous = Path.Combine(folder.Output, "previous.bin");
        await File.WriteAllBytesAsync(previous, new byte[] { 77 }, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        var request = Request(source, folder, 4) with
        {
            Progress = new OriginalExportTestProgress(_ => cancellation.Cancel())
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(request, cancellation.Token));
        Assert.Equal(new byte[] { 77 }, await File.ReadAllBytesAsync(previous, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(1, stream.ReadCalls);
        Assert.Equal(1, stream.Disposals);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>An input failure after a partial copy removes only its temporary file, retaining prior outputs.</summary>
    [Fact]
    public async Task SourceReadFailureKeepsPriorOutputsAndRetiresStream()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3, 4], 2, 2);
        await using var source = new OriginalExportTestSource(_ => stream);
        Directory.CreateDirectory(folder.Output);
        var previous = Path.Combine(folder.Output, "previous.bin");
        await File.WriteAllTextAsync(previous, "keep", TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<IOException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 4), TestContext.Current.CancellationToken));
        Assert.Equal("Synthetic source failure.", failure.Message);
        Assert.Equal("keep", await File.ReadAllTextAsync(previous, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(1, stream.Disposals);
    }

    /// <summary>One stateless operation instance preserves its first completed export when its next export fails.</summary>
    [Fact]
    public async Task CompletedFirstOperationSurvivesSecondOperationFailure()
    {
        using var folder = new OriginalExportTestDirectory();
        var first = new OriginalExportTestStream([11, 22, 33]);
        var second = new OriginalExportTestStream([44, 55]);
        var opened = 0;
        await using var source = new OriginalExportTestSource(_ => opened++ == 0 ? first : second);
        var operation = new OriginalAssetExportOperation();
        var completed = await operation.ExecuteAsync(Request(source, folder, 3, "first.bin"),
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => operation.ExecuteAsync(
            Request(source, folder, 3, "second.bin"), TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 11, 22, 33 },
            await File.ReadAllBytesAsync(completed.OutputPath, TestContext.Current.CancellationToken));
        Assert.Equal(completed.Sha256,
            Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(completed.OutputPath,
                TestContext.Current.CancellationToken))));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(2, source.Opens);
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, second.Disposals);
    }

    /// <summary>A source-open failure propagates unchanged without leaving an owned temporary file.</summary>
    [Fact]
    public async Task SourceOpenFailureKeepsSourceBorrowed()
    {
        using var folder = new OriginalExportTestDirectory();
        var failure = new IOException("Source could not open its payload.");
        await using var source = new OriginalExportTestSource(_ => throw failure);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(
                Request(source, folder, 3), TestContext.Current.CancellationToken)));
        Assert.Empty(Directory.GetFiles(folder.Output));
        Assert.Equal(1, source.Opens);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>An existing case-equivalent destination is refused before a source stream can be opened.</summary>
    [Fact]
    public async Task ExistingOutputAliasIsNeverOverwritten()
    {
        using var folder = new OriginalExportTestDirectory();
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        Directory.CreateDirectory(folder.Output);
        var previous = Path.Combine(folder.Output, "ORIGINAL.BIN");
        await File.WriteAllTextAsync(previous, "existing", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 3), TestContext.Current.CancellationToken));
        Assert.Equal("existing", await File.ReadAllTextAsync(previous, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Opens);
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>An existing directory with different casing is refused rather than producing host-dependent trees.</summary>
    [Fact]
    public async Task ExistingDirectoryAliasIsRefused()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(Path.Combine(folder.Output, "Mixed"));
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        await Assert.ThrowsAsync<IOException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 1, "mixed/original.bin"), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Output, "*", SearchOption.AllDirectories));
        Assert.Equal(0, source.Opens);
    }

    /// <summary>A competing final file appearing during copying wins; the operation removes only its own temp.</summary>
    [Fact]
    public async Task ExistingOutputAtCommitIsPreserved()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3]);
        await using var source = new OriginalExportTestSource(_ => stream);
        var target = Path.Combine(folder.Output, "original.bin");
        var request = Request(source, folder, 3) with
        {
            Progress = new OriginalExportTestProgress(_ => File.WriteAllText(target, "competing output"))
        };
        await Assert.ThrowsAsync<IOException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(request, TestContext.Current.CancellationToken));
        Assert.Equal("competing output", await File.ReadAllTextAsync(target, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(1, stream.Disposals);
    }

    /// <summary>A progress callback failure remains visible and cannot publish an incomplete job as successful.</summary>
    [Fact]
    public async Task ProgressFailureRemovesUncommittedOutput()
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1, 2, 3]);
        await using var source = new OriginalExportTestSource(_ => stream);
        var failure = new InvalidOperationException("Progress observer failed.");
        var request = Request(source, folder, 3) with { Progress = new OriginalExportTestProgress(_ => throw failure) };
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(request, TestContext.Current.CancellationToken)));
        Assert.Empty(Directory.GetFiles(folder.Output));
        Assert.Equal(1, stream.Disposals);
    }

    /// <summary>A captured source lease keeps a running export independent of a later browser generation.</summary>
    [Fact]
    public async Task CapturedLeaseSurvivesSourceReplacementUntilExportFinishes()
    {
        using var folder = new OriginalExportTestDirectory();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stream = new OriginalExportTestStream([1, 2, 3], readGate: gate.Task);
        var source = new OriginalExportTestSource(_ => stream);
        await using var session = new BrowserSession();
        await session.ReplaceAsync(source, TestContext.Current.CancellationToken);
        var lease = session.AcquireCurrent()!;
        Task<OriginalAssetExportResult>? running = null;
        try
        {
            running = new OriginalAssetExportOperation().ExecuteAsync(Request(source, folder, 3),
                TestContext.Current.CancellationToken);
            await stream.ReadStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
            var replacement =
                new OriginalExportTestSource(_ => throw new InvalidOperationException("Replacement must not be read."));
            await session.ReplaceAsync(replacement, TestContext.Current.CancellationToken);
            Assert.True(lease.Snapshot.CancellationToken.IsCancellationRequested);
            Assert.Equal(0, source.Disposals);
            gate.SetResult();
            var result = await running;
            Assert.Equal(new byte[] { 1, 2, 3 },
                await File.ReadAllBytesAsync(result.OutputPath, TestContext.Current.CancellationToken));
            Assert.Equal(0, source.Disposals);
            Assert.Equal(0, replacement.Opens);
        }
        finally
        {
            gate.TrySetResult();
            // Drain the owned operation before releasing its source even if an assertion failed.
            // Its success is checked above; cleanup must preserve the original assertion failure.
            if (running is not null)
            {
                await ((Task)running).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing |
                                                     ConfigureAwaitOptions.ContinueOnCapturedContext);
            }

            await lease.DisposeAsync();
        }

        Assert.Equal(1, source.Disposals);
        Assert.Equal(1, stream.Disposals);
    }

    /// <summary>Rooted, empty and traversal plans are refused before writing or source access.</summary>
    /// <param name="relative">The invalid planned output passed without application sanitization.</param>
    [Theory]
    [InlineData("../outside.bin")]
    [InlineData("/outside.bin")]
    [InlineData("C:\\outside.bin")]
    [InlineData(".")]
    [InlineData("")]
    public async Task InvalidPlanDoesNotCreateOutput(string relative)
    {
        using var folder = new OriginalExportTestDirectory();
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 1, relative), TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Opens);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>A foreign source reference is rejected before its selected output can be created.</summary>
    [Fact]
    public async Task ForeignReferenceDoesNotOpenSource()
    {
        using var folder = new OriginalExportTestDirectory();
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        var request = Request(source, folder, 1) with { Reference = new AssetReference("foreign", "records/00000000") };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(request, TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Opens);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>A negative decoded size is invalid before source or output work starts.</summary>
    [Fact]
    public async Task NegativeExpectedLengthDoesNotOpenOrCreateOutput()
    {
        using var folder = new OriginalExportTestDirectory();
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, -1), TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Opens);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>An existing directory link cannot redirect an export into another tree.</summary>
    [Fact]
    public async Task LinkedOutputDescendantIsRefused()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var external = Directory.CreateDirectory(Path.Combine(folder.Root, "external")).FullName;
        CreateDirectoryLink(Path.Combine(folder.Output, "linked"), external);
        await using var source =
            new OriginalExportTestSource(_ => throw new InvalidOperationException("Must not open."));
        await Assert.ThrowsAsync<IOException>(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 1, "linked/original.bin"), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(external));
        Assert.Equal(0, source.Opens);
    }

    /// <summary>Complete bytes remain staged while an asynchronous source close is pending, then publish once.</summary>
    [Fact]
    public async Task InputClosesBeforeOriginalOutputBecomesVisible()
    {
        using var folder = new OriginalExportTestDirectory();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bytes = new byte[] { 1, 9, 2, 8 };
        var stream = new OriginalExportTestStream(bytes)
        {
            BeforeDisposeAsync = async () =>
            {
                entered.TrySetResult();
                await release.Task;
            }
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        var target = Path.Combine(folder.Output, "original.bin");
        var running = new OriginalAssetExportOperation().ExecuteAsync(Request(source, folder, bytes.Length),
            TestContext.Current.CancellationToken);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(running.IsCompleted);
            Assert.False(File.Exists(target));
            Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            release.SetResult();
            var result = await running;
            Assert.Equal(target, result.OutputPath);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), result.Sha256);
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Equal(1, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            AssertNoTemporaryFiles(folder.Output);
        }
        finally
        {
            release.TrySetResult();
            await ((Task)running).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing |
                                                 ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }

    /// <summary>A failed close never publishes, including when the existing truncation wrapper must retain its retry owner.</summary>
    /// <param name="truncated">Whether the source ends one byte before its declared export length.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedInputClosePreventsPublicationAndRetainsExplicitRetry(bool truncated)
    {
        using var folder = new OriginalExportTestDirectory();
        var closeFailure = new IOException("Original input still owns its cursor.");
        var stream = new OriginalExportTestStream([1, 2, 3])
        {
            DisposalFailure = closeFailure,
            DisposalFailuresRemaining = 1
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        IAsyncDisposable? retained = null;
        try
        {
            var failure = await Assert.ThrowsAnyAsync<Exception>(() => new OriginalAssetExportOperation().ExecuteAsync(
                Request(source, folder, truncated ? 4 : 3), TestContext.Current.CancellationToken));
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(StagedStreamExport.GetInputRetirement(failure));
            Assert.Same(retained, StagedStreamExport.GetInputRetirement(failure));
            if (truncated)
            {
                var original =
                    Assert.IsType<EndOfStreamException>(Assert.IsType<InvalidDataException>(failure).InnerException);
                Assert.Same(closeFailure, failure.Data[StagedStreamExport.InputCleanupFailureDataKey]);
                Assert.Same(closeFailure, original.Data[StagedStreamExport.InputCleanupFailureDataKey]);
                Assert.Same(original.Data[StagedStreamExport.InputRetirementDataKey],
                    failure.Data[StagedStreamExport.InputRetirementDataKey]);
            }
            else
            {
                Assert.Same(closeFailure, failure);
                Assert.Null(failure.Data[StagedStreamExport.InputCleanupFailureDataKey]);
            }

            Assert.Empty(Directory.GetFiles(folder.Output));
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            var aggregateOwner = Assert.IsAssignableFrom<IAsyncDisposable>(
                StagedStreamExport.GetInputRetirement(new AggregateException(failure, failure)));
            await aggregateOwner.DisposeAsync();
            await retained.DisposeAsync();
            Assert.Equal(2, stream.DisposalAttempts);
            Assert.Equal(1, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            Assert.Empty(Directory.GetFiles(folder.Output));
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }
        }
    }

    /// <summary>The original read error and independent close error remain separately observable without an immediate retry.</summary>
    [Fact]
    public async Task ReadAndCloseFailuresKeepOriginalCausesAndBorrowedSource()
    {
        using var folder = new OriginalExportTestDirectory();
        var readFailure = new IOException("Exact original read failure.");
        var closeFailure = new IOException("Exact original close failure.");
        var stream = new OriginalExportTestStream([1, 2, 3], 1, 1)
        {
            ReadFailure = readFailure,
            DisposalFailure = closeFailure,
            DisposalFailuresRemaining = 1
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        IAsyncDisposable? retained = null;
        try
        {
            var actual = await Assert.ThrowsAsync<IOException>(() => new OriginalAssetExportOperation().ExecuteAsync(
                Request(source, folder, 3), TestContext.Current.CancellationToken));
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(StagedStreamExport.GetInputRetirement(actual));
            Assert.Same(readFailure, actual);
            Assert.Same(closeFailure, actual.Data[StagedStreamExport.InputCleanupFailureDataKey]);
            Assert.Equal(2, stream.ReadCalls);
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            Assert.Empty(Directory.GetFiles(folder.Output));
            await retained.DisposeAsync();
            Assert.Equal(2, stream.ReadCalls);
            Assert.Equal(2, stream.DisposalAttempts);
            Assert.Equal(1, stream.Disposals);
            Assert.Empty(Directory.GetFiles(folder.Output));
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }
        }
    }

    /// <summary>Cancellation keeps its original token and failed-input owner while preserving earlier completed files.</summary>
    [Fact]
    public async Task CanceledCopyWithFailedCloseRetainsTokenAndPreviousOutput()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var previous = Path.Combine(folder.Output, "previous.bin");
        await File.WriteAllBytesAsync(previous, new byte[] { 77 }, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        var closeFailure = new IOException("Canceled input still needs explicit close.");
        var stream = new OriginalExportTestStream([1, 2, 3], 1)
        {
            DisposalFailure = closeFailure,
            DisposalFailuresRemaining = 1
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        var request = Request(source, folder, 3) with
        {
            Progress = new OriginalExportTestProgress(_ => cancellation.Cancel())
        };
        IAsyncDisposable? retained = null;
        try
        {
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new OriginalAssetExportOperation().ExecuteAsync(request, cancellation.Token));
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(StagedStreamExport.GetInputRetirement(failure));
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Same(closeFailure, failure.Data[StagedStreamExport.InputCleanupFailureDataKey]);
            Assert.Equal(1, stream.ReadCalls);
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Equal(0, stream.Disposals);
            Assert.Equal(new byte[] { 77 },
                await File.ReadAllBytesAsync(previous, TestContext.Current.CancellationToken));
            Assert.Equal(previous, Assert.Single(Directory.GetFiles(folder.Output)));
            await retained.DisposeAsync();
            Assert.Equal(2, stream.DisposalAttempts);
            Assert.Equal(1, stream.Disposals);
            Assert.Equal(0, source.Disposals);
            Assert.Equal(previous, Assert.Single(Directory.GetFiles(folder.Output)));
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }
        }
    }

    /// <summary>Cancellation raised during a successful input close is observed before the staged payload is installed.</summary>
    [Fact]
    public async Task CancellationDuringInputClosePreventsPublication()
    {
        using var folder = new OriginalExportTestDirectory();
        using var cancellation = new CancellationTokenSource();
        var stream = new OriginalExportTestStream([1, 2, 3])
        {
            BeforeDisposeAsync = () =>
            {
                cancellation.Cancel();
                return ValueTask.CompletedTask;
            }
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new OriginalAssetExportOperation().ExecuteAsync(Request(source, folder, 3), cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Null(StagedStreamExport.GetInputRetirement(failure));
        Assert.Equal(1, stream.DisposalAttempts);
        Assert.Equal(1, stream.Disposals);
        Assert.Equal(0, source.Disposals);
        Assert.Empty(Directory.GetFiles(folder.Output));
    }

    /// <summary>A close-only EOF error is the original input-close failure, rather than a renamed payload truncation.</summary>
    [Fact]
    public async Task InputCloseEndOfStreamIsNotRelabeledAsTruncation()
    {
        using var folder = new OriginalExportTestDirectory();
        var closeFailure = new EndOfStreamException("Closing the input failed.");
        var stream = new OriginalExportTestStream([1, 2, 3])
        {
            DisposalFailure = closeFailure,
            DisposalFailuresRemaining = 1
        };
        await using var source = new OriginalExportTestSource(_ => stream);
        IAsyncDisposable? retained = null;
        try
        {
            var failure = await Assert.ThrowsAsync<EndOfStreamException>(() =>
                new OriginalAssetExportOperation().ExecuteAsync(
                    Request(source, folder, 3), TestContext.Current.CancellationToken));
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(StagedStreamExport.GetInputRetirement(failure));
            Assert.Same(closeFailure, failure);
            Assert.Null(failure.Data[StagedStreamExport.InputCleanupFailureDataKey]);
            Assert.Equal(1, stream.DisposalAttempts);
            Assert.Empty(Directory.GetFiles(folder.Output));
            await retained.DisposeAsync();
            Assert.Equal(2, stream.DisposalAttempts);
            Assert.Equal(1, stream.Disposals);
            Assert.Equal(0, source.Disposals);
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }
        }
    }

    /// <summary>The new owning entry point retires its transferred input even when preflight or pre-cancellation rejects it.</summary>
    /// <param name="preCanceled">Whether cancellation wins before the invalid byte declaration is inspected.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwningPreflightFailureStillRetiresTransferredCursor(bool preCanceled)
    {
        using var folder = new OriginalExportTestDirectory();
        var stream = new OriginalExportTestStream([1]);
        using var cancellation = new CancellationTokenSource();
        if (preCanceled)
        {
            await cancellation.CancelAsync();
        }

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => StagedStreamExport.WriteOwnedAsync(stream,
            Path.Combine(folder.Output, "original.bin"), -1, cancellationToken: cancellation.Token));
        if (preCanceled)
        {
            Assert.Equal(cancellation.Token,
                Assert.IsAssignableFrom<OperationCanceledException>(failure).CancellationToken);
        }
        else
        {
            Assert.IsType<ArgumentOutOfRangeException>(failure);
        }

        Assert.Null(StagedStreamExport.GetInputRetirement(failure));
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(1, stream.DisposalAttempts);
        Assert.Equal(1, stream.Disposals);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>The owning-copy API preserves an existing destination and still closes its transferred input exactly once.</summary>
    [Fact]
    public async Task OwningCopyNeverReplacesExistingDestination()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var target = Path.Combine(folder.Output, "original.bin");
        var previous = new byte[] { 77, 88 };
        await File.WriteAllBytesAsync(target, previous, TestContext.Current.CancellationToken);
        var stream = new OriginalExportTestStream([1, 2, 3]);
        var failure = await Assert.ThrowsAsync<IOException>(() => StagedStreamExport.WriteOwnedAsync(stream,
            target, 3, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(previous, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
        Assert.Equal(target, Assert.Single(Directory.GetFiles(folder.Output)));
        Assert.Null(StagedStreamExport.GetInputRetirement(failure));
        Assert.Equal(1, stream.DisposalAttempts);
        Assert.Equal(1, stream.Disposals);
        AssertNoTemporaryFiles(folder.Output);
    }

    /// <summary>The actual original-export boundary preserves nested pending output across EOF translation and close-only EOF.</summary>
    /// <param name="truncatedRead">
    ///     Whether EOF is an original producer failure with independent close failure, rather than
    ///     output-close-only EOF.
    /// </param>
    /// <returns>Completion after the exact nested output closes and deletes through the final original-export marker.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedOutputRetirementSurvivesOriginalEofBoundary(bool truncatedRead)
    {
        using var folder = new OriginalExportTestDirectory();
        var token = TestContext.Current.CancellationToken;
        var readFailure = new EndOfStreamException("The nested source ended early.");
        Exception closeFailure = truncatedRead
            ? new IOException("The nested real output close failed.")
            : new EndOfStreamException("The nested output close itself reported EOF.");
        await using var storage = new StagedOutputTestStorage(closeFailure, 1);
        var stagedFailure = await Record.ExceptionAsync(() => StagedStreamExport.StageAsync(
            Path.Combine(folder.Output, "nested.bin"), false, StagedStreamPublicationPolicy.Move, false, null,
            async (output, _, currentToken) =>
            {
                await output.WriteAsync(new byte[] { 1, 2 }, currentToken);
                if (truncatedRead)
                {
                    throw readFailure;
                }

                return 2;
            }, null, token, storage: storage));
        Assert.Same(truncatedRead ? readFailure : closeFailure, stagedFailure);
        Assert.NotNull(stagedFailure);
        var pending =
            Assert.IsAssignableFrom<IAsyncDisposable>(stagedFailure.Data[StagedStreamExport.OutputRetirementDataKey]);
        var input = new OriginalExportTestStream([3], failAfterBytes: 0) { ReadFailure = stagedFailure };
        await using var source = new OriginalExportTestSource(_ => input);
        var failure = await Record.ExceptionAsync(() => new OriginalAssetExportOperation().ExecuteAsync(
            Request(source, folder, 1), token));
        Assert.NotNull(failure);
        if (truncatedRead)
        {
            Assert.IsType<InvalidDataException>(failure);
            Assert.Same(stagedFailure, failure.InnerException);
            Assert.Same(closeFailure, failure.Data[StagedStreamExport.OutputCleanupFailureDataKey]);
        }
        else
        {
            Assert.Same(stagedFailure, failure);
            Assert.False(failure.Data.Contains(StagedStreamExport.OutputCleanupFailureDataKey));
        }

        Assert.Same(pending, failure.Data[StagedStreamExport.OutputRetirementDataKey]);
        Assert.Equal(1, source.Opens);
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, input.DisposalAttempts);
        Assert.Equal(1, input.Disposals);
        Assert.Equal(1, storage.CloseAttempts);
        Assert.Equal(0, storage.DeleteAttempts);
        Assert.True(File.Exists(storage.Temporary));
        Assert.False(File.Exists(Path.Combine(folder.Output, "original.bin")));
        var retirement = StagedStreamExport.GetInputRetirement(failure);
        Assert.NotNull(retirement);
        Assert.Same(retirement, StagedStreamExport.GetInputRetirement(failure));
        await retirement.DisposeAsync();
        Assert.Equal(2, storage.CloseAttempts);
        Assert.Equal(1, storage.DeleteAttempts);
        Assert.Equal(0, source.Disposals);
        Assert.Empty(Directory.GetFiles(folder.Output));
    }

    /// <summary>Creates an explicitly selected fixture request with no implicit output renaming.</summary>
    /// <param name="source">The borrowed synthetic source.</param>
    /// <param name="directory">The owned fixture directory.</param>
    /// <param name="length">The size expected from the selected payload.</param>
    /// <param name="relative">The complete relative filename to test.</param>
    /// <returns>A request for the source's exact reference.</returns>
    private static OriginalAssetExportRequest Request(OriginalExportTestSource source,
        OriginalExportTestDirectory directory,
        long length, string relative = "original.bin")
    {
        return new OriginalAssetExportRequest(source, source.Reference, length, relative, directory.Output);
    }

    /// <summary>Requires successful completion to leave no owned temporary files.</summary>
    /// <param name="output">The owned output tree to inspect.</param>
    private static void AssertNoTemporaryFiles(string output)
    {
        Assert.Empty(Directory.GetFiles(output, "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Creates an actual directory link or records the host's unavailable link privilege as a skipped test.</summary>
    /// <param name="path">The new link beneath the owned fixture directory.</param>
    /// <param name="target">The separate directory inside that same owned fixture tree.</param>
    private static void CreateDirectoryLink(string path, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(path, target);
        }
        catch (UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted on this host.");
        }
        catch (IOException error) when (OperatingSystem.IsWindows() && (error.HResult & 0xffff) == 1314)
        {
            Assert.Skip("Windows has not granted this process the symbolic-link privilege.");
        }
    }
}
