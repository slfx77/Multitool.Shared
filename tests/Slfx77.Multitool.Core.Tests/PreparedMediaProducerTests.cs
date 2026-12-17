using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact streamed production, bounded disk growth and cleanup of producer failures.</summary>
[Collection("Prepared media files")]
public sealed class PreparedMediaProducerTests
{
    /// <summary>A producer can mix synchronous and asynchronous writes without taking ownership of the temporary file.</summary>
    /// <param name="disposeView">Whether the producer disposes its borrowed stream before returning.</param>
    /// <returns>Completion after exact bytes, retired stream access and owner cleanup are verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProducerWritesExactBytesAndCannotRetainWritableFile(bool disposeView)
    {
        var bytes = new byte[2 * 65536 + 7];
        new Random(451).NextBytes(bytes);
        Stream? borrowed = null;
        var prepared = await PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            borrowed = output;
            Assert.False(output.CanRead);
            Assert.False(output.CanSeek);
            output.Write(bytes, 0, 7);
            for (var offset = 7; offset < bytes.Length; offset += 65536)
            {
                await output.WriteAsync(bytes.AsMemory(offset, Math.Min(65536, bytes.Length - offset)), token);
            }

            Assert.Equal(bytes.LongLength, output.Length);
            await output.FlushAsync(token);
            if (disposeView)
            {
                await output.DisposeAsync();
            }
        }, ".wav", bytes.Length, TestContext.Current.CancellationToken);
        var path = prepared.FilePath;
        try
        {
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.NotNull(borrowed);
            Assert.False(borrowed.CanWrite);
            Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(1));
        }
        finally
        {
            await prepared.DisposeAsync();
        }

        Assert.False(File.Exists(path));
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }

    /// <summary>An empty producer is valid only when its exact expected payload is empty.</summary>
    /// <returns>Completion after independent empty-file ownership is verified.</returns>
    [Fact]
    public async Task ZeroLengthProductionOwnsAnEmptyFile()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync(static (_, _) => Task.CompletedTask,
            ".wav", 0, TestContext.Current.CancellationToken);
        Assert.True(File.Exists(prepared.FilePath));
        Assert.Equal(0, new FileInfo(prepared.FilePath).Length);
    }

    /// <summary>Short output, producer errors and cancellation remove only the failed preparation's storage.</summary>
    /// <param name="kind">The producer failure or cancellation boundary to exercise.</param>
    /// <returns>Completion after no new temporary directories or writable views remain.</returns>
    [Theory]
    [InlineData("short")]
    [InlineData("throw")]
    [InlineData("cancel-return")]
    [InlineData("cancel-write")]
    public async Task FailedProductionCleansOwnedStorage(string kind)
    {
        await using var sentinel =
            await PreparedMediaFile.CreateAsync(new byte[] { 9 }, ".wav", TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Stream? borrowed = null;
        var pending = PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            borrowed = output;
            await output.WriteAsync(new byte[] { 1, 2 }, token);
            if (kind == "throw")
            {
                throw new InvalidOperationException("Synthetic producer failure.");
            }

            if (kind.StartsWith("cancel", StringComparison.Ordinal))
            {
                await cancellation.CancelAsync();
            }

            if (kind == "cancel-write")
            {
                await output.WriteAsync(new byte[] { 3, 4 }, CancellationToken.None);
            }
        }, ".wav", kind == "cancel-return" ? 2 : 4, cancellation.Token);
        if (kind == "short")
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => pending);
        }
        else if (kind == "throw")
        {
            Assert.Equal("Synthetic producer failure.",
                (await Assert.ThrowsAsync<InvalidOperationException>(() => pending)).Message);
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        }

        Assert.Equal(directories, MediaDirectories());
        Assert.Equal(new byte[] { 9 },
            await File.ReadAllBytesAsync(sentinel.FilePath, TestContext.Current.CancellationToken));
        Assert.NotNull(borrowed);
        Assert.False(borrowed.CanWrite);
    }

    /// <summary>An oversized write is rejected in full before it can grow the on-disk payload.</summary>
    /// <returns>Completion after both the flushed file length and final cleanup are checked.</returns>
    [Fact]
    public async Task ExcessWriteCannotGrowTheTemporaryBeyondItsAllowance()
    {
        var directories = MediaDirectories();
        var pending = PreparedMediaFile.CreateAsync(async (output, token) =>
        {
            await output.WriteAsync(new byte[] { 1, 2 }, token);
            await output.FlushAsync(token);
            var directory = Assert.Single(MediaDirectories().Except(directories, StringComparer.Ordinal));
            var path = Assert.Single(Directory.GetFiles(directory));
            try
            {
                await output.WriteAsync(new byte[] { 3, 4, 5 }, token);
            }
            catch (InvalidDataException)
            {
                Assert.Equal(2, output.Length);
                Assert.Equal(2, new FileInfo(path).Length);
                throw;
            }
        }, ".wav", 4, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => pending);
        Assert.Equal(directories, MediaDirectories());
    }

    /// <summary>Producers cannot bypass the exact-length bound using seek or direct length changes.</summary>
    /// <returns>Completion after unsupported operations leave an otherwise valid preparation intact.</returns>
    [Fact]
    public async Task SeekAndLengthChangesCannotBypassTheBound()
    {
        await using var prepared = await PreparedMediaFile.CreateAsync((output, _) =>
        {
            Assert.Throws<NotSupportedException>(() => output.SetLength(1024));
            Assert.Throws<NotSupportedException>(() => output.Seek(1024, SeekOrigin.Begin));
            Assert.Throws<NotSupportedException>(() => output.Position = 1024);
            Assert.Throws<NotSupportedException>(() => output.ReadByte());
            output.WriteByte(17);
            return Task.CompletedTask;
        }, ".wav", 1, TestContext.Current.CancellationToken);
        Assert.Equal(new byte[] { 17 },
            await File.ReadAllBytesAsync(prepared.FilePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Argument validation and pre-cancellation precede storage creation and producer invocation.</summary>
    /// <returns>Completion after all rejected calls leave the temporary parent unchanged.</returns>
    [Fact]
    public async Task InvalidArgumentsNeverInvokeTheProducer()
    {
        var directories = MediaDirectories();
        var calls = 0;
        Func<Stream, CancellationToken, Task> producer = (_, _) =>
        {
            calls++;
            return Task.CompletedTask;
        };
        var token = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<ArgumentNullException>(() => PreparedMediaFile.CreateAsync(
            null!, ".wav", 0, token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            PreparedMediaFile.CreateAsync(producer, ".wav/other", 0, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            PreparedMediaFile.CreateAsync(producer, ".wav", -1, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PreparedMediaFile.CreateAsync(producer, ".wav", 0,
            new CancellationToken(true)));
        Assert.Equal(0, calls);
        Assert.Equal(directories, MediaDirectories());
    }

    /// <summary>
    ///     Retains failed creation storage without deleting an unexpected child or replacing the original producer
    ///     failure.
    /// </summary>
    /// <param name="cancel">Whether the producer throws its exact requested-token cancellation after writing a real fragment.</param>
    /// <returns>Completion after explicit retry refuses the child, then removes only the operation's empty directory.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProducerFailureRetainsUnexpectedChildAndRetryableOwnedStorage(bool cancel)
    {
        byte[] sentinelBytes = [9, 8, 7];
        byte[] blockerBytes = [71, 72, 73];
        byte[] fragment = [1, 2];
        await using var sentinel = await PreparedMediaFile.CreateAsync(sentinelBytes, ".wav",
            TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Exception original = cancel
            ? new OperationCanceledException("Original requested producer cancellation.", cancellation.Token)
            : new IOException("Original prepared-media producer failure.");
        string? directory = null;
        string? blocker = null;
        Stream? borrowed = null;
        IAsyncDisposable? retirement = null;
        try
        {
            var pending = PreparedMediaFile.CreateAsync(async (output, token) =>
            {
                borrowed = output;
                await output.WriteAsync(fragment, token);
                await output.FlushAsync(token);
                directory = Assert.Single(MediaDirectories().Except(directories, StringComparer.Ordinal));
                blocker = Path.Combine(directory, "test-owned-unexpected-child");
                await File.WriteAllBytesAsync(blocker, blockerBytes, TestContext.Current.CancellationToken);
                if (cancel)
                {
                    await cancellation.CancelAsync();
                }

                throw original;
            }, ".wav", 4, cancellation.Token);
            var failure = await Record.ExceptionAsync(() => pending);
            Assert.NotNull(failure);
            retirement = PreparedMediaFile.GetInputRetirement(failure);
            Assert.Same(original, failure);
            Assert.Equal(cancel, cancellation.IsCancellationRequested);
            if (failure is OperationCanceledException canceled)
            {
                Assert.Equal(cancellation.Token, canceled.CancellationToken);
            }

            Assert.IsAssignableFrom<IOException>(failure.Data[PreparedMediaFile.CleanupFailureDataKey]);
            Assert.IsAssignableFrom<IAsyncDisposable>(failure.Data[PreparedMediaFile.RetirementDataKey]);
            Assert.NotNull(retirement);
            Assert.Same(retirement, PreparedMediaFile.GetInputRetirement(failure));
            Assert.NotNull(directory);
            Assert.NotNull(blocker);
            Assert.True(Directory.Exists(directory));
            Assert.Equal(blocker, Assert.Single(Directory.GetFiles(directory)));
            Assert.Empty(Directory.GetDirectories(directory));
            Assert.Equal(blockerBytes, await File.ReadAllBytesAsync(blocker, TestContext.Current.CancellationToken));
            Assert.NotNull(borrowed);
            Assert.False(borrowed.CanWrite);
            Assert.Throws<ObjectDisposedException>(() => borrowed.WriteByte(3));
            await Assert.ThrowsAnyAsync<IOException>(() => retirement.DisposeAsync().AsTask());
            Assert.True(Directory.Exists(directory));
            Assert.Equal(blockerBytes, await File.ReadAllBytesAsync(blocker, TestContext.Current.CancellationToken));
            Assert.Equal(sentinelBytes,
                await File.ReadAllBytesAsync(sentinel.FilePath, TestContext.Current.CancellationToken));

            File.Delete(blocker);
            await retirement.DisposeAsync();
            Assert.False(Directory.Exists(directory));
            await retirement.DisposeAsync();
            Assert.Equal(directories, MediaDirectories());
        }
        finally
        {
            if (blocker is not null && File.Exists(blocker))
            {
                File.Delete(blocker);
            }

            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }
            else if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory);
            }
        }
    }

    /// <summary>Aggregate-wrapped nested storage retires before its enclosing preparation, without losing either exact owner.</summary>
    /// <returns>
    ///     Completion after an inner blocker protects the already empty outer directory until explicit ordered retry
    ///     succeeds.
    /// </returns>
    [Fact]
    public async Task NestedAggregateRetainsInnerStorageBeforeEnclosingDirectory()
    {
        byte[] sentinelBytes = [29, 28];
        byte[] blockerBytes = [91, 92];
        byte[] fragment = [1, 2];
        await using var sentinel = await PreparedMediaFile.CreateAsync(sentinelBytes, ".wav",
            TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        var originalInner = new IOException("Original nested producer failure.");
        AggregateException? originalOuter = null;
        string? innerDirectory = null;
        string? outerDirectory = null;
        string? innerBlocker = null;
        string? outerBlocker = null;
        Stream? innerBorrowed = null;
        Stream? outerBorrowed = null;
        IAsyncDisposable? retirement = null;
        try
        {
            var pending = PreparedMediaFile.CreateAsync(async (outerOutput, outerToken) =>
            {
                outerBorrowed = outerOutput;
                await outerOutput.WriteAsync(fragment, outerToken);
                await outerOutput.FlushAsync(outerToken);
                outerDirectory = Assert.Single(MediaDirectories().Except(directories, StringComparer.Ordinal));
                outerBlocker = Path.Combine(outerDirectory, "test-owned-outer-child");
                await File.WriteAllBytesAsync(outerBlocker, blockerBytes, TestContext.Current.CancellationToken);
                var beforeInner = MediaDirectories();
                var inner = PreparedMediaFile.CreateAsync(async (innerOutput, innerToken) =>
                {
                    innerBorrowed = innerOutput;
                    await innerOutput.WriteAsync(fragment, innerToken);
                    await innerOutput.FlushAsync(innerToken);
                    innerDirectory = Assert.Single(MediaDirectories().Except(beforeInner, StringComparer.Ordinal));
                    innerBlocker = Path.Combine(innerDirectory, "test-owned-inner-child");
                    await File.WriteAllBytesAsync(innerBlocker, blockerBytes, TestContext.Current.CancellationToken);
                    throw originalInner;
                }, ".ogg", 4, outerToken);
                var innerFailure = await Record.ExceptionAsync(() => inner);
                Assert.Same(originalInner, innerFailure);
                originalOuter = new AggregateException("Original enclosing producer aggregate.", innerFailure!);
                throw originalOuter;
            }, ".wav", 4, TestContext.Current.CancellationToken);
            var failure = await Record.ExceptionAsync(() => pending);
            Assert.NotNull(failure);
            retirement = PreparedMediaFile.GetInputRetirement(failure);
            Assert.NotNull(originalOuter);
            Assert.Same(originalOuter, failure);
            Assert.Same(originalInner, Assert.Single(originalOuter.InnerExceptions));
            Assert.IsAssignableFrom<IOException>(originalInner.Data[PreparedMediaFile.CleanupFailureDataKey]);
            Assert.NotNull(PreparedMediaFile.GetInputRetirement(originalInner));
            Assert.NotNull(retirement);
            Assert.Same(retirement, PreparedMediaFile.GetInputRetirement(failure));
            Assert.NotNull(innerDirectory);
            Assert.NotNull(outerDirectory);
            Assert.NotEqual(innerDirectory, outerDirectory);
            Assert.NotNull(innerBlocker);
            Assert.NotNull(outerBlocker);
            Assert.Equal(innerBlocker, Assert.Single(Directory.GetFiles(innerDirectory)));
            Assert.Equal(outerBlocker, Assert.Single(Directory.GetFiles(outerDirectory)));
            Assert.NotNull(innerBorrowed);
            Assert.NotNull(outerBorrowed);
            Assert.False(innerBorrowed.CanWrite);
            Assert.False(outerBorrowed.CanWrite);

            // The empty outer directory is an observable prerequisite: it must not retire before the blocked inner owner.
            File.Delete(outerBlocker);
            await Assert.ThrowsAnyAsync<IOException>(() => retirement.DisposeAsync().AsTask());
            Assert.True(Directory.Exists(outerDirectory));
            Assert.Empty(Directory.GetFiles(outerDirectory));
            Assert.Equal(blockerBytes,
                await File.ReadAllBytesAsync(innerBlocker, TestContext.Current.CancellationToken));
            Assert.Equal(sentinelBytes,
                await File.ReadAllBytesAsync(sentinel.FilePath, TestContext.Current.CancellationToken));
            File.Delete(innerBlocker);
            await retirement.DisposeAsync();
            Assert.False(Directory.Exists(innerDirectory));
            Assert.False(Directory.Exists(outerDirectory));
            await retirement.DisposeAsync();
            Assert.Equal(directories, MediaDirectories());
        }
        finally
        {
            if (innerBlocker is not null && File.Exists(innerBlocker))
            {
                File.Delete(innerBlocker);
            }

            if (outerBlocker is not null && File.Exists(outerBlocker))
            {
                File.Delete(outerBlocker);
            }

            if (retirement is not null)
            {
                await retirement.DisposeAsync();
            }

            if (innerDirectory is not null && Directory.Exists(innerDirectory))
            {
                Directory.Delete(innerDirectory);
            }

            if (outerDirectory is not null && Directory.Exists(outerDirectory))
            {
                Directory.Delete(outerDirectory);
            }
        }
    }

    /// <summary>Snapshots directory names only so serialized tests can detect failed-preparation storage leaks.</summary>
    /// <returns>Ordinally ordered names without reading unrelated media payloads.</returns>
    private static string[] MediaDirectories()
    {
        var parent = Path.Combine(Path.GetTempPath(), "Multitool.Shared", "media-preview");
        return Directory.Exists(parent) ? Directory.GetDirectories(parent).Order(StringComparer.Ordinal).ToArray() : [];
    }
}
