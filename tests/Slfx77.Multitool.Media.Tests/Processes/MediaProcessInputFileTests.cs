using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Processes;

/// <summary>Checks bounded file copying, child-compatible reads and exact temporary ownership without launching processes.</summary>
public sealed class MediaProcessInputFileTests
{
    /// <summary>Copies only the current remainder, handles short reads, and exposes flushed seekable binary content.</summary>
    [Fact]
    public async Task CurrentPositionShortReadsAndChildCompatibleSharingPreserveBytes()
    {
        var bytes = Enumerable.Range(0, 2 * 65536 + 31).Select(value => (byte)(value * 73)).ToArray();
        using var input = new MediaProcessInputTestStream(bytes, 1001);
        input.Position = 13;
        var owner = await MediaProcessInputFile.CreateAsync(input, bytes.Length - 13,
            TestContext.Current.CancellationToken);
        var path = owner.Path;
        var directory = Path.GetDirectoryName(path)!;
        try
        {
            Assert.Equal("input.bin", Path.GetFileName(path));
            Assert.Equal(bytes.Length - 13, owner.Length);
            Assert.Equal(bytes.Length, input.Position);
            Assert.Equal(65536, input.MaximumRequested);
            Assert.False(input.WasDisposed);
            using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.Equal(bytes.AsSpan(13).ToArray(),
                await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            Assert.Equal(owner.Length - 1, reader.Seek(-1, SeekOrigin.End));
            Assert.Equal(bytes[^1], reader.ReadByte());
        }
        finally
        {
            await owner.DisposeAsync();
        }

        Assert.False(File.Exists(path));
        Assert.False(Directory.Exists(directory));
        input.Position = 0;
        Assert.Equal(bytes[0], input.ReadByte());
    }

    /// <summary>Empty and exact-size inputs succeed, including a zero cap and overflow-safe long.MaxValue policy.</summary>
    /// <param name="length">The complete fixture size.</param>
    /// <param name="limit">The inclusive copy cap.</param>
    [Theory]
    [InlineData(0, 0L)]
    [InlineData(65536, 65536L)]
    [InlineData(17, long.MaxValue)]
    public async Task InclusiveBoundsAdmitEmptyExactAndLargePolicies(int length, long limit)
    {
        using var input = new MediaProcessInputTestStream(new byte[length]);
        await using var owner =
            await MediaProcessInputFile.CreateAsync(input, limit, TestContext.Current.CancellationToken);
        Assert.Equal(length, owner.Length);
        Assert.Equal(length, new FileInfo(owner.Path).Length);
        Assert.InRange(input.MaximumRequested, 1, 65536);
        Assert.False(input.WasDisposed);
    }

    /// <summary>Overflow consumes only the allowed bytes and one probe byte, then removes its exact owned paths.</summary>
    /// <param name="limit">A boundary that must reject a longer source.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(65536)]
    public async Task OverflowIsBoundedAndCleansOnlyItsOwnedChild(int limit)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        var marker = Path.Combine(parent, "keep.txt");
        await File.WriteAllTextAsync(marker, "caller-owned", TestContext.Current.CancellationToken);
        using var input = new MediaProcessInputTestStream(new byte[limit + 97]);
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => MediaProcessInputFile.CreateAsync(input, limit,
                parent, TestContext.Current.CancellationToken).AsTask());
            Assert.Equal(limit + 1, input.BytesRead);
            Assert.InRange(input.MaximumRequested, 1, 65536);
            Assert.False(input.WasDisposed);
            Assert.Equal(new[] { marker }, Directory.GetFileSystemEntries(parent));
            Assert.Equal("caller-owned", await File.ReadAllTextAsync(marker, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(marker);
            Directory.Delete(parent, false);
        }
    }

    /// <summary>
    ///     Cancellation during copying cleans the unpublished child and preserves the caller token even for a foreign
    ///     exception.
    /// </summary>
    /// <param name="throwForeignToken">Whether the source also throws a cancellation exception carrying another token.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MidCopyCancellationCleansOwnedPathsAndPreservesToken(bool throwForeignToken)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var cancellation = new CancellationTokenSource();
        using var input = new MediaProcessInputTestStream(new byte[17], 3);
        input.AfterRead = () =>
        {
            Assert.Single(Directory.GetDirectories(parent));
            cancellation.Cancel();
            if (throwForeignToken) throw new OperationCanceledException(CancellationToken.None);
        };
        try
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                MediaProcessInputFile.CreateAsync(input, 17, parent, cancellation.Token).AsTask());
            Assert.Equal(cancellation.Token, error.CancellationToken);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>A source failure retains its original exception and cleans its unpublished temporary child.</summary>
    [Fact]
    public async Task ReadFailureIsNotReplacedAndBorrowedSourceRemainsOpen()
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var input = new MediaProcessInputTestStream(new byte[17], 3);
        var expected = new IOException("Synthetic source failure.");
        input.AfterRead = () => throw expected;
        try
        {
            var actual = await Assert.ThrowsAsync<IOException>(() => MediaProcessInputFile.CreateAsync(input, 17,
                parent, TestContext.Current.CancellationToken).AsTask());
            Assert.Same(expected, actual);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Repeated disposal shares one completion and leaves the caller-owned temporary parent intact.</summary>
    [Fact]
    public async Task DisposalSharesCompletionAndPreservesParent()
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var input = new MemoryStream(new byte[] { 0, 128, 255 });
        var owner = await MediaProcessInputFile.CreateAsync(input, 3, parent, TestContext.Current.CancellationToken);
        try
        {
            var first = owner.DisposeAsync().AsTask();
            var second = owner.DisposeAsync().AsTask();
            Assert.Same(first, second);
            await Task.WhenAll(first, second);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.True(input.CanRead);
        }
        finally
        {
            await owner.DisposeAsync();
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Disposal never recursively removes an unexpected file placed beside the owned input.</summary>
    [Fact]
    public async Task UnexpectedSiblingSurvivesFailedDirectoryCleanup()
    {
        using var input = new MemoryStream(new byte[] { 1 });
        var owner = await MediaProcessInputFile.CreateAsync(input, 1, TestContext.Current.CancellationToken);
        var directory = Path.GetDirectoryName(owner.Path)!;
        var sibling = Path.Combine(directory, "preserve.txt");
        await File.WriteAllTextAsync(sibling, "unexpected", TestContext.Current.CancellationToken);
        try
        {
            var first = owner.DisposeAsync().AsTask();
            await Assert.ThrowsAnyAsync<IOException>(() => first);
            Assert.Same(first, owner.DisposeAsync().AsTask());
            Assert.False(File.Exists(owner.Path));
            Assert.Equal("unexpected", await File.ReadAllTextAsync(sibling, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(sibling);
            Directory.Delete(directory, false);
        }
    }

    /// <summary>Ordinary Windows sharing rejects source mutation, while Unix creation limits directory and file permissions.</summary>
    [Fact]
    public async Task PlatformOwnershipMatchesDeclaredAccessContract()
    {
        using var input = new MemoryStream(new byte[] { 7, 8, 9 });
        await using var owner =
            await MediaProcessInputFile.CreateAsync(input, 3, TestContext.Current.CancellationToken);
        if (OperatingSystem.IsWindows())
        {
            Assert.Throws<IOException>(() =>
            {
                using var writer = new FileStream(owner.Path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            });
            Assert.Throws<IOException>(() => File.Delete(owner.Path));
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(owner.Path));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                File.GetUnixFileMode(Path.GetDirectoryName(owner.Path)!));
        }
    }

    /// <summary>Invalid capability declarations and limits fail before allocating a child in the supplied parent.</summary>
    /// <param name="readable">Declared read capability.</param>
    /// <param name="seekable">Declared seek capability.</param>
    /// <param name="limit">Requested byte cap.</param>
    [Theory]
    [InlineData(false, true, 1L)]
    [InlineData(true, false, 1L)]
    [InlineData(true, true, -1L)]
    public async Task InvalidInputFailsBeforeTemporaryAllocation(bool readable, bool seekable, long limit)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var input = new MediaProcessInputTestStream(new byte[1], canRead: readable, canSeek: seekable);
        try
        {
            await Assert.ThrowsAnyAsync<ArgumentException>(() => MediaProcessInputFile.CreateAsync(input, limit,
                parent, TestContext.Current.CancellationToken).AsTask());
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Pre-cancellation retains its token and wins before validating even a null source or negative limit.</summary>
    [Fact]
    public async Task PreCancellationPrecedesArgumentValidation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MediaProcessInputFile.CreateAsync(null!, -1, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, error.CancellationToken);
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            MediaProcessInputFile.CreateAsync(null!, 0, TestContext.Current.CancellationToken).AsTask());
    }
}
