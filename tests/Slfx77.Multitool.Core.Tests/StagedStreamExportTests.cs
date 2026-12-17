using System.Security.Cryptography;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded staged copying, exact publication, callback boundaries and borrowed source lifetime.</summary>
public sealed class StagedStreamExportTests
{
    private static readonly byte[] PublicationBytes = [2, 4, 6, 8, 10];
    private static readonly byte[] ExistingPublicationBytes = [91, 92, 93];

    /// <summary>A generated payload larger than the copy buffer preserves every byte, hash and cumulative progress.</summary>
    /// <returns>Completion after bounded output verification and independent file hashing.</returns>
    [Fact]
    public async Task LargeGeneratedPayloadUsesBoundedReadsAndRetainsItsOwner()
    {
        using var folder = new OriginalExportTestDirectory();
        const long length = 4 * 1024 * 1024 + 29;
        using var source = new GeneratedExportTestStream(length);
        var destination = Path.Combine(folder.Output, "large.bin");
        var token = TestContext.Current.CancellationToken;
        long previous = 0;
        var observations = 0;
        var result = await StagedStreamExport.WriteAsync(source, destination, length, computeSha256: true,
            progress: written =>
            {
                Assert.InRange(written - previous, 1, 65536);
                previous = written;
                observations++;
            }, cancellationToken: token);
        Assert.Equal(length, result.BytesWritten);
        Assert.Equal(length, previous);
        Assert.Equal(65, observations);
        Assert.Equal(65536, source.MaximumRequested);
        Assert.Equal(0, source.Disposals);
        await using var file = File.OpenRead(destination);
        Assert.Equal(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, token)), result.Sha256);
        file.Position = 0;
        var actual = new byte[65536];
        var expected = new byte[65536];
        long position = 0;
        int count;
        while ((count = await file.ReadAsync(actual.AsMemory(), token)) != 0)
        {
            for (var index = 0; index < count; index++)
            {
                expected[index] = unchecked((byte)((position + index) * 31 + 17));
            }

            Assert.True(actual.AsSpan(0, count).SequenceEqual(expected.AsSpan(0, count)));
            position += count;
        }

        Assert.Equal(length, position);
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>Cancellation after a successful temporary write preserves the original destination and borrowed source.</summary>
    /// <returns>Completion after cancellation and temporary cleanup are observed.</returns>
    [Fact]
    public async Task ProgressCancellationPreservesExistingDestination()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3, 4], 2);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StagedStreamExport.WriteAsync(
            source, destination, 4, true, progress: _ => cancellation.Cancel(), cancellationToken: cancellation.Token));
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, source.ReadCalls);
    }

    /// <summary>Truncation, excess bytes and read failures cannot replace an existing destination.</summary>
    /// <param name="failureKind">The length mismatch or read failure to exercise.</param>
    /// <returns>Completion after the original destination and temporary cleanup are checked.</returns>
    [Theory]
    [InlineData("short")]
    [InlineData("excess")]
    [InlineData("read")]
    public async Task FailedCopyPreservesExistingDestination(string failureKind)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3, 4], 2,
            failureKind == "read" ? 2 : null);
        var expectedLength = failureKind == "short" ? 5 : failureKind == "excess" ? 3 : 4;

        // Executes the same captured copy when the assertion selects its expected exception type.
        // <summary>Starts the captured staged copy with overwrite enabled and the expected length selected for the current failure case.</summary>
        // <returns>The copy operation whose failure must preserve the existing destination and borrowed source.</returns>
        Task<StagedStreamExportResult> Write()
        {
            return StagedStreamExport.WriteAsync(source, destination,
                expectedLength, true, cancellationToken: TestContext.Current.CancellationToken);
        }

        if (failureKind == "short")
        {
            await Assert.ThrowsAsync<EndOfStreamException>(Write);
        }
        else if (failureKind == "excess")
        {
            await Assert.ThrowsAsync<InvalidDataException>(Write);
        }
        else
        {
            Assert.Equal("Synthetic source failure.", (await Assert.ThrowsAsync<IOException>(Write)).Message);
        }

        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Overwrite is explicit and optional hashing does not invent a digest when disabled.</summary>
    /// <returns>Completion after refusal and successful replacement are checked.</returns>
    [Fact]
    public async Task OverwritePolicyIsExplicit()
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new MemoryStream([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<IOException>(() =>
            StagedStreamExport.WriteAsync(source, destination, 3, cancellationToken: token));
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.True(source.CanRead);
        source.Position = 0;
        var result = await StagedStreamExport.WriteAsync(source, destination, 3, true, cancellationToken: token);
        Assert.Equal(3, result.BytesWritten);
        Assert.Null(result.Sha256);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
    }

    /// <summary>The final validator sees a closed temporary file and can reject publication or request cancellation.</summary>
    /// <param name="cancel">Whether the validator cancels instead of raising its original policy failure.</param>
    /// <returns>Completion after the final prepublication boundary and cleanup are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidatorRunsBeforePublicationAndCanCancel(bool cancel)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        File.WriteAllText(destination, "keep");
        using var source = new OriginalExportTestStream([1, 2, 3]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidOperationException("Publication policy rejected this file.");
        var visited = false;
        var execution = StagedStreamExport.WriteAsync(source, destination, 3, true,
            validateBeforePublish: () =>
            {
                visited = true;
                var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                using var exclusive = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Equal(3, exclusive.Length);
                Assert.Equal("keep", File.ReadAllText(destination));
                if (cancel)
                {
                    cancellation.Cancel();
                }
                else
                {
                    throw failure;
                }
            }, cancellationToken: cancellation.Token);
        if (cancel)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => execution));
        }

        Assert.True(visited);
        Assert.Equal("keep", File.ReadAllText(destination));
        Assert.Single(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A broken stream cannot make invalid counts become output or progress.</summary>
    /// <param name="count">A negative or over-capacity count returned by the source.</param>
    /// <returns>Completion after malformed read rejection and temporary cleanup.</returns>
    [Theory]
    [InlineData(-1)]
    [InlineData(65537)]
    public async Task InvalidReadCountsAreRejected(int count)
    {
        using var folder = new OriginalExportTestDirectory();
        using var source = new GeneratedExportTestStream(1, count);
        await Assert.ThrowsAsync<InvalidDataException>(() => StagedStreamExport.WriteAsync(source,
            Path.Combine(folder.Output, "invalid.bin"), 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Output));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>An undefined publication value is rejected before the producer runs or an output directory is created.</summary>
    /// <returns>Completion after argument rejection and absence of filesystem side effects are checked.</returns>
    [Fact]
    public async Task UndefinedGeneratedPublicationPolicyHasNoSideEffects()
    {
        using var folder = new OriginalExportTestDirectory();
        var produced = false;
        var failure = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            StagedStreamExport.WriteGeneratedAsync(Path.Combine(folder.Output, "invalid.bin"), (_, _) =>
                {
                    produced = true;
                    return Task.CompletedTask;
                }, (StagedStreamPublicationPolicy)int.MaxValue,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal("publicationPolicy", failure.ParamName);
        Assert.False(produced);
        Assert.False(Directory.Exists(folder.Output));
    }

    /// <summary>Move preserves overwrite refusal and installs only complete bytes after the producer's owned source closes.</summary>
    /// <param name="overwrite">Whether the caller permits replacing the existing destination.</param>
    /// <returns>Completion after exact output, one input disposal and temporary cleanup are observed.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExplicitMovePolicyPreservesOverwriteAndProducerRetirement(bool overwrite)
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        await File.WriteAllBytesAsync(destination, ExistingPublicationBytes, token);
        OriginalExportTestStream? ownedSource = null;
        var validated = false;
        var execution = StagedStreamExport.WriteGeneratedAsync(destination, async (output, currentToken) =>
        {
            ownedSource = new OriginalExportTestStream(PublicationBytes, 2);
            await using var retiredSource = ownedSource;
            await retiredSource.CopyToAsync(output, 81920, currentToken);
        }, StagedStreamPublicationPolicy.Move, overwrite, () =>
        {
            validated = true;
            Assert.NotNull(ownedSource);
            Assert.Equal(1, ownedSource.Disposals);
            var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
            using var closedOutput = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.None);
            Assert.Equal(PublicationBytes.Length, closedOutput.Length);
            using var previousOutput = File.OpenRead(destination);
            Assert.Equal(ExistingPublicationBytes.Length, previousOutput.Length);
        }, token);

        if (overwrite)
        {
            var result = await execution;
            Assert.Equal(PublicationBytes.Length, result.BytesWritten);
            Assert.Null(result.Sha256);
        }
        else
        {
            await Assert.ThrowsAsync<IOException>(() => execution);
        }

        Assert.True(validated);
        Assert.NotNull(ownedSource);
        Assert.Equal(1, ownedSource.Disposals);
        Assert.Equal(overwrite ? PublicationBytes : ExistingPublicationBytes,
            await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
    }

    /// <summary>Cancellation during generated output preserves the original destination and caller token under Move.</summary>
    /// <returns>Completion after the canceled stage is removed without publication.</returns>
    [Fact]
    public async Task ExplicitMoveCancellationPreservesDestinationAndToken()
    {
        var token = TestContext.Current.CancellationToken;
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        await File.WriteAllBytesAsync(destination, ExistingPublicationBytes, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            StagedStreamExport.WriteGeneratedAsync(destination, async (output, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                await cancellation.CancelAsync();
            }, StagedStreamPublicationPolicy.Move, true, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(ExistingPublicationBytes, await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
    }

    /// <summary>A real Windows deletion denial retains the original validation error and independent temporary cleanup error.</summary>
    /// <returns>Completion after both exact causes are observed and the fixture's temporary lock is released.</returns>
    [Fact]
    public async Task ExplicitMoveRetainsPrimaryAndTemporaryDeletionFailures()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(),
            "Windows delete sharing is required to deny temporary deletion.");
        var token = TestContext.Current.CancellationToken;
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        await File.WriteAllBytesAsync(destination, ExistingPublicationBytes, token);
        var original = new InvalidOperationException("Original publication validation failed.");
        FileStream? heldTemporary = null;
        try
        {
            var failure = await Assert.ThrowsAsync<AggregateException>(() =>
                StagedStreamExport.WriteGeneratedAsync(destination,
                    async (output, currentToken) => await output.WriteAsync(PublicationBytes, currentToken),
                    StagedStreamPublicationPolicy.Move, true, () =>
                    {
                        var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
                        heldTemporary = File.Open(temporary, FileMode.Open, FileAccess.Read, FileShare.Read);
                        throw original;
                    }, token));

            Assert.Collection(failure.InnerExceptions,
                primary => Assert.Same(original, primary),
                cleanup => Assert.IsType<IOException>(cleanup));
            Assert.Equal(ExistingPublicationBytes, await File.ReadAllBytesAsync(destination, token));
            Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
        }
        finally
        {
            if (heldTemporary is not null)
            {
                await heldTemporary.DisposeAsync();
            }
        }
    }

    /// <summary>
    ///     Windows creation metadata matches the requested native move or replacement, including the original default
    ///     overload.
    /// </summary>
    /// <param name="publicationPolicy">Null selects the original overload; other values select the explicit policy.</param>
    /// <returns>Completion after installed identity metadata and exact bytes are checked.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData(StagedStreamPublicationPolicy.PreserveDestinationMetadata)]
    [InlineData(StagedStreamPublicationPolicy.Move)]
    public async Task GeneratedPublicationPolicyKeepsItsDocumentedFileMetadata(
        StagedStreamPublicationPolicy? publicationPolicy)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(),
            "Windows creation metadata is required for the native publication oracle.");
        var token = TestContext.Current.CancellationToken;
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        await File.WriteAllBytesAsync(destination, ExistingPublicationBytes, token);
        var originalCreation = new DateTime(2010, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        var temporaryCreation = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        File.SetCreationTimeUtc(destination, originalCreation);
        var expectedDestination = Path.Combine(folder.Root, "native-existing.bin");
        var expectedTemporary = Path.Combine(folder.Root, "native-temporary.bin");
        await File.WriteAllBytesAsync(expectedDestination, ExistingPublicationBytes, token);
        await File.WriteAllBytesAsync(expectedTemporary, PublicationBytes, token);
        File.SetCreationTimeUtc(expectedDestination, originalCreation);
        File.SetCreationTimeUtc(expectedTemporary, temporaryCreation);
        if (publicationPolicy == StagedStreamPublicationPolicy.Move)
        {
            File.Move(expectedTemporary, expectedDestination, true);
        }
        else
        {
            File.Replace(expectedTemporary, expectedDestination, null);
        }

        var expectedCreation = File.GetCreationTimeUtc(expectedDestination);
        Func<Stream, CancellationToken, Task> write = async (output, currentToken) =>
            await output.WriteAsync(PublicationBytes, currentToken);
        var validate = () =>
        {
            var temporary = Assert.Single(Directory.GetFiles(folder.Output, "*.tmp"));
            File.SetCreationTimeUtc(temporary, temporaryCreation);
        };

        var result = publicationPolicy is { } explicitPolicy
            ? await StagedStreamExport.WriteGeneratedAsync(destination, write, explicitPolicy, true,
                validate, token)
            : await StagedStreamExport.WriteGeneratedAsync(destination, write, true,
                validate, token);

        Assert.Equal(expectedCreation, File.GetCreationTimeUtc(destination));
        Assert.Equal(PublicationBytes.Length, result.BytesWritten);
        Assert.Equal(PublicationBytes, await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
    }

    /// <summary>Close-only, producer and both cancellation failures retain the exact real output without deleting it early.</summary>
    /// <param name="failureKind">Close-only, producer IO, foreign cancellation, or requested cancellation.</param>
    /// <returns>Completion after explicit cursor-before-file retirement with the original failure and previous output intact.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task FailedOutputCloseRetainsOriginalFailureAndExactTemporary(int failureKind)
    {
        using var folder = new OriginalExportTestDirectory();
        Directory.CreateDirectory(folder.Output);
        var destination = Path.Combine(folder.Output, "existing.bin");
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllBytesAsync(destination, ExistingPublicationBytes, token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var foreign = new CancellationTokenSource();
        var closeFailure = new IOException("The actual output cursor could not close.");
        await using var storage = new StagedOutputTestStorage(closeFailure, 1);
        Exception? primary = failureKind switch
        {
            1 => new IOException("The original producer failed."),
            2 => new OperationCanceledException("An independent producer was canceled.", foreign.Token),
            3 => new OperationCanceledException("The staged producer was canceled.", cancellation.Token),
            _ => null
        };
        var validated = false;
        var failure = await Record.ExceptionAsync(() => StagedStreamExport.StageAsync(destination, true,
            StagedStreamPublicationPolicy.Move, false, null, async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                if (failureKind == 3)
                {
                    await cancellation.CancelAsync();
                }

                if (primary is not null)
                {
                    throw primary;
                }

                return PublicationBytes.LongLength;
            }, () => validated = true, cancellation.Token, storage: storage));
        Assert.Same(primary ?? closeFailure, failure);
        Assert.NotNull(failure);
        if (primary is not null)
        {
            Assert.Same(closeFailure, failure.Data[StagedStreamExport.OutputCleanupFailureDataKey]);
        }

        if (failure is OperationCanceledException canceled)
        {
            Assert.Equal(failureKind == 2 ? foreign.Token : cancellation.Token, canceled.CancellationToken);
        }

        Assert.False(validated);
        Assert.Equal(1, storage.CloseAttempts);
        Assert.Equal(0, storage.DeleteAttempts);
        Assert.False(storage.Closed);
        Assert.True(File.Exists(storage.Temporary));
        var retirement = StagedStreamExport.GetOutputRetirement(failure);
        Assert.NotNull(retirement);
        Assert.Same(retirement, StagedStreamExport.GetOutputRetirement(failure));
        Assert.NotNull(StagedStreamExport.GetInputRetirement(failure));
        Assert.Equal(1, storage.CloseAttempts);
        await retirement.DisposeAsync();
        Assert.Equal(2, storage.CloseAttempts);
        Assert.Equal(1, storage.DeleteAttempts);
        Assert.True(storage.Closed);
        Assert.False(File.Exists(storage.Temporary));
        Assert.Equal(ExistingPublicationBytes, await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
        await retirement.DisposeAsync();
        Assert.Equal(2, storage.CloseAttempts);
        Assert.Equal(1, storage.DeleteAttempts);
    }

    /// <summary>Successful output closure gates the unchanged input-retirement hook and publication validator.</summary>
    /// <returns>Completion after the real exclusive output closes and the original final bytes become visible.</returns>
    [Fact]
    public async Task OutputCloseCompletesBeforeInputRetirementAndPublication()
    {
        using var folder = new OriginalExportTestDirectory();
        var destination = Path.Combine(folder.Output, "complete.bin");
        var token = TestContext.Current.CancellationToken;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var storage = new StagedOutputTestStorage
        {
            BeforeClose = () =>
            {
                entered.TrySetResult();
                return new ValueTask(release.Task);
            }
        };
        var inputRetirements = 0;
        var validated = false;
        var execution = StagedStreamExport.StageAsync(destination, false, StagedStreamPublicationPolicy.Move,
            false, null, async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                return PublicationBytes.LongLength;
            }, () =>
            {
                Assert.True(storage.Closed);
                Assert.Equal(1, inputRetirements);
                validated = true;
            }, token, () =>
            {
                Assert.True(storage.Closed);
                inputRetirements++;
                return ValueTask.CompletedTask;
            }, storage);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            Assert.False(execution.IsCompleted);
            Assert.False(File.Exists(destination));
            Assert.True(File.Exists(storage.Temporary));
            Assert.Equal(0, inputRetirements);
            Assert.False(validated);
        }
        finally
        {
            release.TrySetResult();
            await execution.WaitAsync(TimeSpan.FromSeconds(10), token);
        }

        Assert.True(validated);
        Assert.Equal(1, storage.CloseAttempts);
        Assert.Equal(0, storage.DeleteAttempts);
        Assert.Equal(PublicationBytes.LongLength, (await execution).BytesWritten);
        Assert.Equal(PublicationBytes, await File.ReadAllBytesAsync(destination, token));
        Assert.Equal(destination, Assert.Single(Directory.GetFiles(folder.Output)));
    }

    /// <summary>Independent deletion failure preserves the existing aggregate and exposes its raw exact-file owner.</summary>
    /// <returns>Completion after one explicit deletion retry removes only the staged file.</returns>
    [Fact]
    public async Task FailedTemporaryDeletionPreservesAggregateAndFinalRawOwner()
    {
        using var folder = new OriginalExportTestDirectory();
        var token = TestContext.Current.CancellationToken;
        var destination = Path.Combine(folder.Output, "missing.bin");
        var primary = new IOException("The producer failed before publication.");
        var deletion = new IOException("The exact temporary could not be removed.");
        await using var storage = new StagedOutputTestStorage(deleteFailure: deletion, deleteFailures: 1);
        var failure = await Assert.ThrowsAsync<AggregateException>(() => StagedStreamExport.StageAsync(destination,
            false, StagedStreamPublicationPolicy.Move, false, null, async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                throw primary;
            }, null, token, storage: storage));
        Assert.StartsWith("Stream export and temporary cleanup both failed.", failure.Message);
        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.Same(primary, failure.InnerExceptions[0]);
        Assert.Same(deletion, failure.InnerExceptions[1]);
        Assert.IsAssignableFrom<IAsyncDisposable>(failure.Data[StagedStreamExport.OutputRetirementDataKey]);
        Assert.True(storage.Closed);
        Assert.Equal(1, storage.CloseAttempts);
        Assert.Equal(1, storage.DeleteAttempts);
        Assert.True(File.Exists(storage.Temporary));
        var retirement = StagedStreamExport.GetOutputRetirement(failure);
        Assert.NotNull(retirement);
        await retirement.DisposeAsync();
        Assert.Equal(1, storage.CloseAttempts);
        Assert.Equal(2, storage.DeleteAttempts);
        Assert.False(File.Exists(destination));
        Assert.Empty(Directory.GetFiles(folder.Output));
        await retirement.DisposeAsync();
        Assert.Equal(2, storage.DeleteAttempts);
    }

    /// <summary>Nested staging preserves prior raw owners and both close diagnostics before outer cleanup.</summary>
    /// <returns>Completion after the inner exact file retires before the outer cursor and file.</returns>
    [Fact]
    public async Task NestedOutputFailurePreservesPriorOwnerBeforeOuterStage()
    {
        using var folder = new OriginalExportTestDirectory();
        var token = TestContext.Current.CancellationToken;
        var primary = new IOException("The nested producer failed.");
        var innerClose = new IOException("The inner cursor could not close.");
        var outerClose = new IOException("The outer cursor could not close.");
        await using var inner = new StagedOutputTestStorage(innerClose, 1);
        var innerFailure = await Record.ExceptionAsync(() => StagedStreamExport.StageAsync(
            Path.Combine(folder.Output, "inner.bin"), false, StagedStreamPublicationPolicy.Move, false, null,
            async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                throw primary;
            }, null, token, storage: inner));
        Assert.Same(primary, innerFailure);
        var prior = primary.Data[StagedStreamExport.OutputRetirementDataKey];
        StagedOutputTestStorage? outer = null;
        await using var outerStorage = new StagedOutputTestStorage(outerClose, 1)
        {
            BeforeClose = () =>
            {
                if (outer!.CloseAttempts > 1)
                {
                    Assert.True(inner.Closed);
                    Assert.Equal(1, inner.DeleteAttempts);
                    Assert.False(File.Exists(inner.Temporary));
                }

                return ValueTask.CompletedTask;
            }
        };
        outer = outerStorage;
        var outerFailure = await Record.ExceptionAsync(() => StagedStreamExport.StageAsync(
            Path.Combine(folder.Output, "outer.bin"), false, StagedStreamPublicationPolicy.Move, false, null,
            async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                throw primary;
            }, null, token, storage: outerStorage));
        Assert.Same(primary, outerFailure);
        Assert.NotSame(prior, primary.Data[StagedStreamExport.OutputRetirementDataKey]);
        var cleanup = Assert.IsType<AggregateException>(primary.Data[StagedStreamExport.OutputCleanupFailureDataKey]);
        Assert.Same(innerClose, cleanup.InnerExceptions[0]);
        Assert.Same(outerClose, cleanup.InnerExceptions[1]);
        Assert.Equal(0, inner.DeleteAttempts);
        Assert.Equal(0, outerStorage.DeleteAttempts);
        var retirement = StagedStreamExport.GetOutputRetirement(primary);
        Assert.NotNull(retirement);
        await retirement.DisposeAsync();
        Assert.Equal(2, inner.CloseAttempts);
        Assert.Equal(2, outerStorage.CloseAttempts);
        Assert.Equal(1, inner.DeleteAttempts);
        Assert.Equal(1, outerStorage.DeleteAttempts);
        Assert.Empty(Directory.GetFiles(folder.Output));
    }

    /// <summary>A later exact-file failure retries no successful close and keeps the caller's source last.</summary>
    /// <returns>Completion after separate close and deletion retries, without publishing or replaying generation.</returns>
    [Fact]
    public async Task OutputRetryKeepsSourceLastAndDoesNotRepeatSuccessfulClose()
    {
        using var folder = new OriginalExportTestDirectory();
        var token = TestContext.Current.CancellationToken;
        var close = new IOException("The output first close failed.");
        var deletion = new IOException("The first deletion after close failed.");
        await using var storage = new StagedOutputTestStorage(close, 1, deletion, 1);
        var failure = await Record.ExceptionAsync(() => StagedStreamExport.StageAsync(
            Path.Combine(folder.Output, "missing.bin"), false, StagedStreamPublicationPolicy.Move, false, null,
            async (output, _, currentToken) =>
            {
                await output.WriteAsync(PublicationBytes, currentToken);
                return PublicationBytes.LongLength;
            }, null, token, storage: storage));
        Assert.Same(close, failure);
        var retirement = StagedStreamExport.GetInputRetirement(failure!);
        Assert.NotNull(retirement);
        var source = new OriginalExportTestStream([]);
        await using var sourceLast = new MediaInputOwner(retirement, source);
        Assert.Same(deletion, await Record.ExceptionAsync(() => sourceLast.DisposeAsync().AsTask()));
        Assert.Equal(2, storage.CloseAttempts);
        Assert.True(storage.Closed);
        Assert.Equal(1, storage.DeleteAttempts);
        Assert.Equal(0, source.Disposals);
        Assert.True(File.Exists(storage.Temporary));
        await sourceLast.DisposeAsync();
        Assert.Equal(2, storage.CloseAttempts);
        Assert.Equal(2, storage.DeleteAttempts);
        Assert.Equal(1, source.Disposals);
        Assert.False(File.Exists(storage.Temporary));
        Assert.Empty(Directory.GetFiles(folder.Output));
        await sourceLast.DisposeAsync();
        Assert.Equal(2, storage.CloseAttempts);
        Assert.Equal(2, storage.DeleteAttempts);
        Assert.Equal(1, source.Disposals);
    }
}
