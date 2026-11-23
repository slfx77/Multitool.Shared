using System.Security.Cryptography;
using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies independent encoded-byte identity and scoped file cleanup.</summary>
[Collection("Prepared media files")]
public sealed class PreparedMediaFileTests
{
    /// <summary>Stream preparation retains exact bytes and bounded requests, optionally verifying the digest.</summary>
    /// <param name="verifyHash">Whether the caller supplies an expected SHA-256 digest.</param>
    /// <returns>Completion after source ownership and independent file cleanup are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StreamPreparationUsesBoundedCopyAndLeavesSourceOpen(bool verifyHash)
    {
        var bytes = new byte[3 * 65536 + 19];
        new Random(913).NextBytes(bytes);
        using var source = new OriginalExportTestStream(bytes, 4093);
        var hash = verifyHash ? Convert.ToHexString(SHA256.HashData(bytes)) : null;
        var prepared = await PreparedMediaFile.CreateAsync(source, ".wav", bytes.Length, hash,
            TestContext.Current.CancellationToken);
        var path = prepared.FilePath;
        try
        {
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(65536, source.MaximumRequested);
            Assert.Equal(bytes.LongLength, source.Position);
            Assert.Equal(0, source.Disposals);
            Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
        }
        finally
        {
            await prepared.DisposeAsync();
        }

        Assert.False(File.Exists(path));
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
        Assert.True(source.CanRead);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Length, digest and read failures leave no newly owned temporary directory or media file.</summary>
    /// <param name="failureKind">The explicit malformed payload or I/O failure to exercise.</param>
    /// <returns>Completion after cleanup and borrowed-source observations.</returns>
    [Theory]
    [InlineData("hash")]
    [InlineData("short")]
    [InlineData("excess")]
    [InlineData("read")]
    public async Task FailedStreamPreparationCleansItsDirectory(string failureKind)
    {
        await using var sentinel =
            await PreparedMediaFile.CreateAsync(new byte[] { 9, 8, 7 }, ".wav", TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        using var source = new OriginalExportTestStream([1, 2, 3, 4], 2,
            failureKind == "read" ? 2 : null);
        var length = failureKind switch { "short" => 5, "excess" => 3, _ => 4 };
        var hash = failureKind == "hash" ? Convert.ToHexString(SHA256.HashData(new byte[] { 1, 9, 3, 4 })) : null;
        var pending =
            PreparedMediaFile.CreateAsync(source, ".ogg", length, hash, TestContext.Current.CancellationToken);

        if (failureKind == "short")
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => pending);
        }
        else if (failureKind == "read")
        {
            Assert.Equal("Synthetic source failure.", (await Assert.ThrowsAsync<IOException>(() => pending)).Message);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => pending);
        }

        Assert.Equal(directories, MediaDirectories());
        Assert.Equal(new byte[] { 9, 8, 7 }, File.ReadAllBytes(sentinel.FilePath));
        Assert.True(source.CanRead);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>A canceled asynchronous stream read releases both staging and preparation storage without disposing its input.</summary>
    /// <returns>Completion after the blocked read observes cancellation and the owned directory disappears.</returns>
    [Fact]
    public async Task CancellationDuringStreamReadCleansOwnedStorage()
    {
        await using var sentinel =
            await PreparedMediaFile.CreateAsync(new byte[] { 7 }, ".wav", TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        var readGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = new OriginalExportTestStream([1, 2, 3], readGate: readGate.Task);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var pending = PreparedMediaFile.CreateAsync(source, ".wav", 3, cancellationToken: cancellation.Token);
        try
        {
            await source.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
        finally
        {
            cancellation.Cancel();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);

        Assert.Equal(directories, MediaDirectories());
        Assert.True(File.Exists(sentinel.FilePath));
        Assert.Equal(1, source.ReadCalls);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Malformed hash syntax and invalid extensions are rejected before reading or creating temporary directories.</summary>
    /// <returns>Completion after both preflight failures are observed without side effects.</returns>
    [Fact]
    public async Task StreamArgumentsAreValidatedBeforeStorageOrReads()
    {
        var directories = MediaDirectories();
        using var source = new OriginalExportTestStream([1]);
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            PreparedMediaFile.CreateAsync(source, ".wav", 1, "invalid", token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            PreparedMediaFile.CreateAsync(source, ".wav/other", 1, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            PreparedMediaFile.CreateAsync(source, ".wav", -1, cancellationToken: token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PreparedMediaFile.CreateAsync(source, ".wav", 1,
            cancellationToken: canceled.Token));

        Assert.Equal(directories, MediaDirectories());
        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Files larger than one write chunk preserve every byte and are removed independently.</summary>
    [Fact]
    public async Task CopiesMultipleWriteChunksExactlyAndDeletesOnlyOwnedOutput()
    {
        var bytes = new byte[3 * 65536 + 19];
        new Random(451).NextBytes(bytes);
        var first = await PreparedMediaFile.CreateAsync(bytes, ".wav", TestContext.Current.CancellationToken);
        var second = await PreparedMediaFile.CreateAsync(bytes, ".wav", TestContext.Current.CancellationToken);
        try
        {
            Assert.NotEqual(first.FilePath, second.FilePath);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(first.FilePath, TestContext.Current.CancellationToken));
            await first.DisposeAsync();
            Assert.False(File.Exists(first.FilePath));
            Assert.True(File.Exists(second.FilePath));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(second.FilePath, TestContext.Current.CancellationToken));
        }
        finally
        {
            await first.DisposeAsync();
            await second.DisposeAsync();
        }

        Assert.False(Directory.Exists(Path.GetDirectoryName(second.FilePath)));
    }

    /// <summary>New same-length content creates a distinct immutable file instead of returning earlier preview bytes.</summary>
    [Fact]
    public async Task ChangedPayloadCannotReuseEarlierFileBytes()
    {
        await using var first =
            await PreparedMediaFile.CreateAsync(new byte[] { 1, 2, 3 }, ".mp3", TestContext.Current.CancellationToken);
        await using var second =
            await PreparedMediaFile.CreateAsync(new byte[] { 1, 9, 3 }, ".mp3", TestContext.Current.CancellationToken);
        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.Equal(new byte[] { 1, 2, 3 },
            await File.ReadAllBytesAsync(first.FilePath, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 1, 9, 3 },
            await File.ReadAllBytesAsync(second.FilePath, TestContext.Current.CancellationToken));
    }

    /// <summary>Path-like extensions cannot choose a directory or overwrite another owned file.</summary>
    [Theory]
    [InlineData("../bad")]
    [InlineData(".wav/other")]
    [InlineData(".wav\\other")]
    [InlineData("wav")]
    [InlineData(".")]
    public async Task RejectsUnsafeExtensions(string extension)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            PreparedMediaFile.CreateAsync(new byte[] { 1 }, extension, TestContext.Current.CancellationToken));
    }

    /// <summary>Pre-canceled preparation does not begin file creation.</summary>
    [Fact]
    public async Task PreCanceledPreparationDoesNotWrite()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            PreparedMediaFile.CreateAsync(new byte[] { 1 }, ".wav", cancellation.Token));
    }

    /// <summary>A canceled selection releases a real completed file even when its preparation returns after cancellation.</summary>
    [Fact]
    public async Task CanceledSelectionDeletesTheLatePreparedFile()
    {
        await using var jobs = new OwnedPreparation<PreparedMediaFile>();
        var ready = new TaskCompletionSource<PreparedMediaFile>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = jobs.RunAsync(async token =>
            {
                var file = await PreparedMediaFile.CreateAsync(new byte[65537], ".wav", token);
                ready.SetResult(file);
                await release.Task;
                return file;
            }, _ => throw new InvalidOperationException("Canceled file must not be adopted."),
            TestContext.Current.CancellationToken);
        PreparedMediaFile file;
        try
        {
            file = await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(File.Exists(file.FilePath));
            jobs.Cancel();
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.False(await pending);
        Assert.False(File.Exists(file.FilePath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(file.FilePath)));
    }

    /// <summary>Retains failed stream preparation storage while the actual original cursor remains borrowed and readable.</summary>
    /// <param name="cancel">Whether a real blocked source read is canceled instead of failing after its first fragment.</param>
    /// <returns>Completion after unexpected-child refusal and explicit cleanup of the exact failed preparation directory.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StreamFailureRetainsStorageWithoutTakingBorrowedSource(bool cancel)
    {
        byte[] sentinelBytes = [19, 18];
        byte[] blockerBytes = [81, 82, 83];
        byte[] sourceBytes = [1, 2, 3, 4];
        await using var sentinel = await PreparedMediaFile.CreateAsync(sentinelBytes, ".wav",
            TestContext.Current.CancellationToken);
        var directories = MediaDirectories();
        var readGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var originalReadFailure = new IOException("Original prepared-media cursor read failure.");
        using var source = new OriginalExportTestStream(sourceBytes, 2, 2, readGate.Task)
        {
            ReadFailure = originalReadFailure
        };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        string? directory = null;
        string? blocker = null;
        IAsyncDisposable? retirement = null;
        var pending = PreparedMediaFile.CreateAsync(source, ".ogg", 4, cancellationToken: cancellation.Token);
        try
        {
            await source.ReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            directory = Assert.Single(MediaDirectories().Except(directories, StringComparer.Ordinal));
            blocker = Path.Combine(directory, "test-owned-unexpected-child");
            await File.WriteAllBytesAsync(blocker, blockerBytes, TestContext.Current.CancellationToken);
            if (cancel)
            {
                await cancellation.CancelAsync();
            }

            readGate.TrySetResult();
            var failure = await Record.ExceptionAsync(() => pending);
            Assert.NotNull(failure);
            retirement = PreparedMediaFile.GetInputRetirement(failure);
            if (cancel)
            {
                Assert.Equal(cancellation.Token,
                    Assert.IsAssignableFrom<OperationCanceledException>(failure).CancellationToken);
            }
            else
            {
                Assert.Same(originalReadFailure, failure);
            }

            Assert.IsAssignableFrom<IOException>(failure.Data[PreparedMediaFile.CleanupFailureDataKey]);
            Assert.IsAssignableFrom<IAsyncDisposable>(failure.Data[PreparedMediaFile.RetirementDataKey]);
            Assert.NotNull(retirement);
            Assert.Same(retirement, PreparedMediaFile.GetInputRetirement(failure));
            Assert.Equal(blocker, Assert.Single(Directory.GetFiles(directory)));
            Assert.Empty(Directory.GetDirectories(directory));
            Assert.True(source.CanRead);
            Assert.Equal(0, source.Disposals);
            Assert.Equal(cancel ? 1 : 2, source.ReadCalls);
            Assert.Equal(cancel ? 0L : 2L, source.Position);
            Assert.Equal(65536, source.MaximumRequested);
            await Assert.ThrowsAnyAsync<IOException>(() => retirement.DisposeAsync().AsTask());
            Assert.Equal(blockerBytes, await File.ReadAllBytesAsync(blocker, TestContext.Current.CancellationToken));
            Assert.Equal(sentinelBytes,
                await File.ReadAllBytesAsync(sentinel.FilePath, TestContext.Current.CancellationToken));

            File.Delete(blocker);
            await retirement.DisposeAsync();
            Assert.False(Directory.Exists(directory));
            await retirement.DisposeAsync();
            Assert.Equal(directories, MediaDirectories());
            Assert.True(source.CanRead);
            Assert.Equal(0, source.Disposals);
        }
        finally
        {
            readGate.TrySetResult();
            await Record.ExceptionAsync(() => pending);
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

    /// <summary>Snapshots only directory names so serialized tests can identify any storage leaked by a failed preparation.</summary>
    /// <returns>Ordinally ordered temporary-media directory names, without opening unrelated media payloads.</returns>
    private static string[] MediaDirectories()
    {
        var parent = Path.Combine(Path.GetTempPath(), "Multitool.Shared", "media-preview");
        return Directory.Exists(parent) ? Directory.GetDirectories(parent).Order(StringComparer.Ordinal).ToArray() : [];
    }
}
