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

    /// <summary>Copies an unknown-length remainder without seeking, and retains ownership of only the temporary file.</summary>
    [Fact]
    public async Task ForwardOnlyShortReadsPreserveExactRemainderAndBorrowedOwnership()
    {
        var bytes = Enumerable.Range(0, 2 * 65536 + 31).Select(value => (byte)(value * 73)).ToArray();
        using var input = new MediaProcessInputTestStream(bytes, 1001, canSeek: false);
        var prefix = new byte[13];
        Assert.Equal(prefix.Length, await input.ReadAsync(prefix, TestContext.Current.CancellationToken));
        var owner = await MediaProcessInputFile.CreateAsync(input, bytes.Length - prefix.Length,
            TestContext.Current.CancellationToken);
        var path = owner.Path;
        var directory = Path.GetDirectoryName(path)!;
        try
        {
            Assert.False(input.CanSeek);
            Assert.Equal(bytes.Length - prefix.Length, owner.Length);
            Assert.Equal(bytes.Length, input.BytesRead);
            Assert.Equal(65536, input.MaximumRequested);
            Assert.False(input.WasDisposed);
            Assert.Equal(bytes.AsSpan(prefix.Length).ToArray(),
                await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
            using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.Equal(owner.Length - 1, reader.Seek(-1, SeekOrigin.End));
            Assert.Equal(bytes[^1], reader.ReadByte());
        }
        finally
        {
            await owner.DisposeAsync();
        }

        Assert.False(File.Exists(path));
        Assert.False(Directory.Exists(directory));
        Assert.False(input.WasDisposed);
        Assert.Equal(0, await input.ReadAsync(prefix, TestContext.Current.CancellationToken));
    }

    /// <summary>Empty and exact-size inputs succeed, including a zero cap and overflow-safe long.MaxValue policy.</summary>
    /// <param name="length">The complete fixture size.</param>
    /// <param name="limit">The inclusive copy cap.</param>
    /// <param name="seekable">Whether the source supports seeking and length queries.</param>
    [Theory]
    [InlineData(0, 0L, true)]
    [InlineData(0, 0L, false)]
    [InlineData(1, 1L, true)]
    [InlineData(1, 1L, false)]
    [InlineData(65536, 65536L, true)]
    [InlineData(65536, 65536L, false)]
    [InlineData(17, long.MaxValue, true)]
    [InlineData(17, long.MaxValue, false)]
    public async Task InclusiveBoundsAdmitEmptyExactAndLargePolicies(int length, long limit, bool seekable)
    {
        using var input = new MediaProcessInputTestStream(new byte[length], canSeek: seekable);
        await using var owner =
            await MediaProcessInputFile.CreateAsync(input, limit, TestContext.Current.CancellationToken);
        Assert.Equal(length, owner.Length);
        Assert.Equal(length, new FileInfo(owner.Path).Length);
        Assert.InRange(input.MaximumRequested, 1, 65536);
        Assert.False(input.WasDisposed);
    }

    /// <summary>Overflow consumes only the allowed bytes and one probe byte, then removes its exact owned paths.</summary>
    /// <param name="limit">A boundary that must reject a longer source.</param>
    /// <param name="seekable">Whether the source supports seeking and length queries.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(7, true)]
    [InlineData(7, false)]
    [InlineData(65536, true)]
    [InlineData(65536, false)]
    public async Task OverflowIsBoundedAndCleansOnlyItsOwnedChild(int limit, bool seekable)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        var marker = Path.Combine(parent, "keep.txt");
        await File.WriteAllTextAsync(marker, "caller-owned", TestContext.Current.CancellationToken);
        using var input = new MediaProcessInputTestStream(new byte[limit + 97], canSeek: seekable);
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
    /// <param name="seekable">Whether the source supports seeking and length queries.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task MidCopyCancellationCleansOwnedPathsAndPreservesToken(bool throwForeignToken, bool seekable)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var cancellation = new CancellationTokenSource();
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: seekable);
        input.AfterRead = () =>
        {
            Assert.Single(Directory.GetDirectories(parent));
            if (input.BytesRead < 6)
            {
                return;
            }

            cancellation.Cancel();
            if (throwForeignToken)
            {
                throw new OperationCanceledException(CancellationToken.None);
            }
        };
        try
        {
            var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                MediaProcessInputFile.CreateAsync(input, 17, parent, cancellation.Token).AsTask());
            Assert.Equal(cancellation.Token, error.CancellationToken);
            Assert.Equal(6, input.BytesRead);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>A source failure retains its original exception and cleans its unpublished temporary child.</summary>
    /// <param name="seekable">Whether the source supports seeking and length queries.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadFailureIsNotReplacedAndBorrowedSourceRemainsOpen(bool seekable)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-input-test-").FullName;
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: seekable);
        var expected = new IOException("Synthetic source failure.");
        input.AfterRead = () =>
        {
            if (input.BytesRead >= 6)
            {
                throw expected;
            }
        };
        try
        {
            var actual = await Assert.ThrowsAsync<IOException>(() => MediaProcessInputFile.CreateAsync(input, 17,
                parent, TestContext.Current.CancellationToken).AsTask());
            Assert.Same(expected, actual);
            Assert.Equal(6, input.BytesRead);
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
            var first = GetDisposalTask(owner);
            var second = GetDisposalTask(owner);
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
            var first = GetDisposalTask(owner);
            await Assert.ThrowsAnyAsync<IOException>(() => first);
            var retry = GetDisposalTask(owner);
            Assert.NotSame(first, retry);
            await Assert.ThrowsAnyAsync<IOException>(() => retry);
            Assert.False(File.Exists(owner.Path));
            Assert.Equal("unexpected", await File.ReadAllTextAsync(sibling, TestContext.Current.CancellationToken));
            File.Delete(sibling);
            await owner.DisposeAsync();
            Assert.False(Directory.Exists(directory));
        }
        finally
        {
            if (File.Exists(sibling))
            {
                File.Delete(sibling);
            }

            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, false);
            }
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
    [InlineData(false, false, 1L)]
    [InlineData(true, true, -1L)]
    [InlineData(true, false, -1L)]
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
        await cancellation.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateLegacyAsync(null!, -1, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            CreateLegacyAsync(null!, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Typed inputs preserve exact bounded bytes and sharing protection inside a caller-owned output area.</summary>
    /// <param name="extension">The supported filename hint, preserved verbatim.</param>
    [Theory]
    [InlineData(".mp3")]
    [InlineData(".fsb")]
    [InlineData(".XMA")]
    public async Task TypedInputLivesInCallerAreaAndPreservesParent(string extension)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-typed-input-test-").FullName;
        var marker = Path.Combine(parent, "keep.txt");
        await File.WriteAllTextAsync(marker, "caller-owned", TestContext.Current.CancellationToken);
        var bytes = Enumerable.Range(0, 2 * 65536 + 31).Select(value => (byte)(value * 73)).ToArray();
        using var input = new MediaProcessInputTestStream(bytes, 1001, canSeek: false);
        var owner = await MediaProcessInputFile.CreateWithExtensionAsync(input, bytes.Length, extension, parent,
            TestContext.Current.CancellationToken);
        var directory = Path.GetDirectoryName(owner.Path)!;
        try
        {
            Assert.Equal(parent, Path.GetDirectoryName(directory));
            Assert.Equal("input" + extension, Path.GetFileName(owner.Path));
            Assert.Equal(bytes.Length, owner.Length);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(owner.Path, TestContext.Current.CancellationToken));
            Assert.Equal(65536, input.MaximumRequested);
            Assert.False(input.WasDisposed);
            using var reader = new FileStream(owner.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.Equal(owner.Length - 1, reader.Seek(-1, SeekOrigin.End));
            Assert.Equal(bytes[^1], reader.ReadByte());
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(owner.Path));
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                    File.GetUnixFileMode(directory));
            }
        }
        finally
        {
            await owner.DisposeAsync();
            Assert.False(Directory.Exists(directory));
            Assert.Equal(new[] { marker }, Directory.GetFileSystemEntries(parent));
            File.Delete(marker);
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Unsafe filename hints fail without reading input or allocating a private child.</summary>
    /// <param name="extension">An invalid extension that must not become a path.</param>
    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("../mp3")]
    [InlineData(".mp3/other")]
    [InlineData(".x-ma")]
    public async Task InvalidTypedExtensionFailsBeforeInputOrStorage(string extension)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-typed-input-test-").FullName;
        using var input = new MediaProcessInputTestStream([1]);
        try
        {
            await Assert.ThrowsAnyAsync<ArgumentException>(() => CreateTypedAsync(input, 1, extension, parent,
                TestContext.Current.CancellationToken));
            Assert.Equal(0, input.BytesRead);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Typed pre-cancellation preserves old precedence even when input and extension declarations are invalid.</summary>
    [Fact]
    public async Task TypedPreCancellationWinsBeforeNewArgumentValidation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var actual = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateTypedAsync(null!, -1, "invalid", null, cancellation.Token));
        Assert.Equal(cancellation.Token, actual.CancellationToken);
    }

    /// <summary>
    ///     Real partial-copy cleanup failure preserves source identity or cancellation data and retains only its exact
    ///     child.
    /// </summary>
    /// <param name="cancel">Whether interruption uses a foreign-token cancellation after canceling the caller.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PartialCopyCleanupFailureRetainsRetryOwnerAndOriginalFailure(bool cancel)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-partial-input-test-").FullName;
        using var cancellation = new CancellationTokenSource();
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: false);
        var failure = new IOException("Original process-input copy failure.");
        string? child = null;
        string? path = null;
        string? sibling = null;
        input.AfterRead = () =>
        {
            if (input.BytesRead < 6)
            {
                return;
            }

            child = Assert.Single(Directory.GetDirectories(parent));
            path = Assert.Single(Directory.GetFiles(child));
            sibling = Path.Combine(child, "keep.txt");
            File.WriteAllText(sibling, "unexpected");
            InterruptCopy(cancel, cancellation, failure);
        };
        try
        {
            var actual = await Assert.ThrowsAnyAsync<Exception>(() =>
                CreateTypedAsync(input, 17, ".mp3", parent, cancellation.Token));
            if (cancel)
            {
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(actual).CancellationToken);
            }
            else
            {
                Assert.Same(failure, actual);
            }

            Assert.IsAssignableFrom<IOException>(actual.Data["MediaProcessInputFile.CleanupFailure"]);
            Assert.Equal(path, actual.Data[MediaProcessInputFile.PreparedInputPathDataKey]);
            var retirement =
                Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.NotNull(child);
            Assert.NotNull(sibling);
            Assert.False(File.Exists(path));
            Assert.True(Directory.Exists(child));
            Assert.Equal("unexpected", await File.ReadAllTextAsync(sibling, TestContext.Current.CancellationToken));
            Assert.False(input.WasDisposed);
            File.Delete(sibling);
            await retirement.DisposeAsync();
            Assert.False(Directory.Exists(child));
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            if (sibling is not null && File.Exists(sibling))
            {
                File.Delete(sibling);
            }

            if (child is not null && Directory.Exists(child))
            {
                Directory.Delete(child, false);
            }

            Directory.Delete(parent, false);
        }
    }

    /// <summary>Marked source failure keeps a partial writer and file until the existing upstream owner actually retires.</summary>
    [Fact]
    public async Task ExistingUpstreamOwnerRetiresBeforePartialWriterAndStorage()
    {
        var parent = Directory.CreateTempSubdirectory("multitool-marked-input-test-").FullName;
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: false);
        string? child = null;
        string? path = null;
        var upstream = new StreamingMediaProcessTestLease(() =>
        {
            Assert.True(File.Exists(path));
            Assert.True(Directory.Exists(child));
        });
        var failure = new IOException("Marked source is still draining.");
        failure.Data[StreamingMediaProcess.RetirementDataKey] = upstream;
        input.AfterRead = () =>
        {
            if (input.BytesRead < 6)
            {
                return;
            }

            child = Assert.Single(Directory.GetDirectories(parent));
            path = Assert.Single(Directory.GetFiles(child));
            throw failure;
        };
        IAsyncDisposable? retained = null;
        try
        {
            var actual = await Assert.ThrowsAsync<IOException>(() =>
                CreateTypedAsync(input, 17, ".fsb", parent, TestContext.Current.CancellationToken));
            Assert.Same(failure, actual);
            Assert.Equal(path, actual.Data[MediaProcessInputFile.PreparedInputPathDataKey]);
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.NotSame(upstream, retained);
            Assert.Equal(0, upstream.Disposals);
            Assert.True(File.Exists(path));
            Assert.True(Directory.Exists(child));
            Assert.False(input.WasDisposed);
            await retained.DisposeAsync();
            Assert.Equal(1, upstream.Disposals);
            Assert.False(File.Exists(path));
            Assert.False(Directory.Exists(child));
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }

            Directory.Delete(parent, false);
        }
    }

    /// <summary>
    ///     A real child reader can delay exact file deletion; retry closes only remaining storage and preserves its
    ///     caller parent.
    /// </summary>
    [Fact]
    public async Task ChildSharingFailureRetainsFileUntilExplicitRetry()
    {
        Assert.SkipWhen(!OperatingSystem.IsWindows(), "This fixture requires Windows sharing-denial semantics.");
        var parent = Directory.CreateTempSubdirectory("multitool-sharing-input-test-").FullName;
        using var input = new MemoryStream([1, 2, 3]);
        var owner = await MediaProcessInputFile.CreateWithExtensionAsync(input, 3, ".xma", parent,
            TestContext.Current.CancellationToken);
        var path = owner.Path;
        var directory = Path.GetDirectoryName(path)!;
        FileStream? held = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            var first = GetDisposalTask(owner);
            await Assert.ThrowsAsync<IOException>(() => first);
            Assert.True(File.Exists(path));
            Assert.True(Directory.Exists(directory));
            await held.DisposeAsync();
            held = null;
            var retry = GetDisposalTask(owner);
            Assert.NotSame(first, retry);
            await retry;
            Assert.False(File.Exists(path));
            Assert.False(Directory.Exists(directory));
            Assert.True(input.CanRead);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
        }
        finally
        {
            if (held is not null)
            {
                await held.DisposeAsync();
            }

            await owner.DisposeAsync();
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Named inputs preserve decoder-significant spelling, bounded bytes, sharing and borrowed source ownership.</summary>
    /// <param name="fileName">An original VID1-style, mixed-case, Unicode or extensionless leaf.</param>
    [Theory]
    [InlineData("intro.vid")]
    [InlineData("atvi.vid")]
    [InlineData("Original.Movies.STR")]
    [InlineData("voice stream")]
    [InlineData("Caf\u00E9.VID")]
    [InlineData("Actor-\uD801\uDC00.VID")]
    public async Task NamedInputPreservesExactLeafAndBorrowedBytes(string fileName)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-named-input-test-").FullName;
        var marker = Path.Combine(parent, "keep.txt");
        await File.WriteAllTextAsync(marker, "caller-owned", TestContext.Current.CancellationToken);
        var bytes = Enumerable.Range(0, 2 * 65536 + 31).Select(value => (byte)(value * 73)).ToArray();
        using var input = new MediaProcessInputTestStream(bytes, 1001, canSeek: false);
        var owner = await MediaProcessInputFile.CreateWithFileNameAsync(input, bytes.Length, fileName, parent,
            TestContext.Current.CancellationToken);
        var directory = Path.GetDirectoryName(owner.Path)!;
        try
        {
            Assert.Equal(parent, Path.GetDirectoryName(directory));
            Assert.Equal(fileName, Path.GetFileName(owner.Path));
            Assert.Equal(bytes.Length, owner.Length);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(owner.Path, TestContext.Current.CancellationToken));
            Assert.Equal(bytes.Length, input.BytesRead);
            Assert.Equal(65536, input.MaximumRequested);
            Assert.False(input.WasDisposed);
            using var reader = new FileStream(owner.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Assert.Equal(owner.Length - 1, reader.Seek(-1, SeekOrigin.End));
            Assert.Equal(bytes[^1], reader.ReadByte());
        }
        finally
        {
            await owner.DisposeAsync();
            Assert.False(Directory.Exists(directory));
            Assert.Equal(new[] { marker }, Directory.GetFileSystemEntries(parent));
            File.Delete(marker);
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Unsafe original leaves are rejected before reading input or allocating a private child on every platform.</summary>
    /// <param name="fileName">A blank, path-like, control-containing or Windows-reserved original name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../intro.vid")]
    [InlineData("nested\\intro.vid")]
    [InlineData("C:intro.vid")]
    [InlineData("intro.vid/")]
    [InlineData("bad?.vid")]
    [InlineData("intro.vid.")]
    [InlineData("intro.vid ")]
    [InlineData("nul.vid")]
    [InlineData("CON")]
    [InlineData("PrN.mov")]
    [InlineData("Aux .vid")]
    [InlineData("CLOCK$.vid")]
    [InlineData("CONIN$.vid")]
    [InlineData("conout$.vid")]
    [InlineData("COM1.vid")]
    [InlineData("lpt9.vid")]
    [InlineData("COM\u00B2.vid")]
    [InlineData("LPT\u00B3.vid")]
    [InlineData("intro\0.vid")]
    [InlineData("intro\u001F.vid")]
    public async Task UnsafeNamedInputFailsBeforeReadingOrStorage(string? fileName)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-named-input-test-").FullName;
        using var input = new MediaProcessInputTestStream([1]);
        try
        {
            var error = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
                CreateNamedAsync(input, 1, fileName!, parent, TestContext.Current.CancellationToken));
            Assert.Equal("fileName", error.ParamName);
            Assert.Equal(0, input.BytesRead);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Unpaired UTF-16 code units cannot be silently replaced by a platform's filename encoding.</summary>
    /// <param name="surrogate">A high or low surrogate constructed at runtime instead of encoded in attribute metadata.</param>
    [Theory]
    [InlineData(0xD800)]
    [InlineData(0xDC00)]
    public async Task MalformedUnicodeNamedInputFailsBeforeReadingOrStorage(int surrogate)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-named-input-test-").FullName;
        using var input = new MediaProcessInputTestStream([1]);
        var fileName = new string((char)surrogate, 1) + ".vid";
        try
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                CreateNamedAsync(input, 1, fileName, parent, TestContext.Current.CancellationToken));
            Assert.Equal("fileName", error.ParamName);
            Assert.Equal(0, input.BytesRead);
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            Directory.Delete(parent, false);
        }
    }

    /// <summary>Named preparation retains cancellation, source, byte-limit and readability precedence before leaf validation.</summary>
    [Fact]
    public async Task NamedInputPreflightPreservesExistingValidationOrder()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateNamedAsync(null!, -1, null!, null, cancellation.Token));
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        var missing = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            CreateNamedAsync(null!, -1, "../intro.vid", null, TestContext.Current.CancellationToken));
        Assert.Equal("borrowedInput", missing.ParamName);
        using var input = new MediaProcessInputTestStream([1], canRead: false);
        var limit = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            CreateNamedAsync(input, -1, "../intro.vid", null, TestContext.Current.CancellationToken));
        Assert.Equal("maximumBytes", limit.ParamName);
        var unreadable = await Assert.ThrowsAsync<ArgumentException>(() =>
            CreateNamedAsync(input, 1, "../intro.vid", null, TestContext.Current.CancellationToken));
        Assert.Equal("borrowedInput", unreadable.ParamName);
        Assert.Equal(0, input.BytesRead);
        Assert.False(input.WasDisposed);
    }

    /// <summary>An overflowing named stream consumes only the existing overflow witness and removes its exact partial stage.</summary>
    [Fact]
    public async Task NamedInputOverflowRetainsBoundAndCallerParent()
    {
        var parent = Directory.CreateTempSubdirectory("multitool-named-input-test-").FullName;
        var marker = Path.Combine(parent, "keep.txt");
        await File.WriteAllTextAsync(marker, "caller-owned", TestContext.Current.CancellationToken);
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: false);
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                CreateNamedAsync(input, 7, "atvi.vid", parent, TestContext.Current.CancellationToken));
            Assert.Equal(8, input.BytesRead);
            Assert.InRange(input.MaximumRequested, 1, 65536);
            Assert.Equal(new[] { marker }, Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            File.Delete(marker);
            Directory.Delete(parent, false);
        }
    }

    /// <summary>
    ///     Named partial inputs remain behind failed upstream cleanup until an explicit retry, without owning their
    ///     source.
    /// </summary>
    /// <param name="cancel">Whether the exact upstream failure cancels the caller with a foreign-token exception.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NamedInputRetainsExactLeafBehindFailedUpstreamRetry(bool cancel)
    {
        var parent = Directory.CreateTempSubdirectory("multitool-named-input-test-").FullName;
        using var cancellation = new CancellationTokenSource();
        using var input = new MediaProcessInputTestStream(new byte[17], 3, canSeek: false);
        string? child = null;
        string? path = null;
        var cleanup = new IOException("Upstream input still owns the partial named file.");
        var attempts = 0;
        var upstream = new StreamingMediaProcessTestLease(() =>
        {
            Assert.True(File.Exists(path));
            Assert.True(Directory.Exists(child));
            if (++attempts == 1)
            {
                throw cleanup;
            }
        });
        Exception failure = cancel
            ? new OperationCanceledException(CancellationToken.None)
            : new IOException("Original named-input read failed.");
        failure.Data[StreamingMediaProcess.RetirementDataKey] = upstream;
        input.AfterRead = () =>
        {
            if (input.BytesRead < 6)
            {
                return;
            }

            child = Assert.Single(Directory.GetDirectories(parent));
            path = Assert.Single(Directory.GetFiles(child));
            if (cancel)
            {
                cancellation.Cancel();
            }

            throw failure;
        };
        IAsyncDisposable? retained = null;
        try
        {
            var actual = await Assert.ThrowsAnyAsync<Exception>(() =>
                CreateNamedAsync(input, 17, "atvi.VID", parent, cancellation.Token));
            if (cancel)
            {
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(actual).CancellationToken);
                Assert.Same(failure, actual.InnerException);
            }
            else
            {
                Assert.Same(failure, actual);
            }

            Assert.Equal("atvi.VID", Path.GetFileName(path));
            Assert.Equal(path, actual.Data[MediaProcessInputFile.PreparedInputPathDataKey]);
            retained = Assert.IsAssignableFrom<IAsyncDisposable>(actual.Data[StreamingMediaProcess.RetirementDataKey]);
            Assert.True(File.Exists(path));
            Assert.Equal(0, upstream.Disposals);
            Assert.Same(cleanup, await Assert.ThrowsAsync<IOException>(() => retained.DisposeAsync().AsTask()));
            Assert.True(File.Exists(path));
            Assert.True(Directory.Exists(child));
            Assert.Equal(0, upstream.Disposals);
            Assert.False(input.WasDisposed);
            await retained.DisposeAsync();
            Assert.Equal(2, attempts);
            Assert.Equal(1, upstream.Disposals);
            Assert.False(File.Exists(path));
            Assert.False(Directory.Exists(child));
            Assert.Empty(Directory.GetFileSystemEntries(parent));
            Assert.False(input.WasDisposed);
        }
        finally
        {
            if (retained is not null)
            {
                await retained.DisposeAsync();
            }

            Directory.Delete(parent, false);
        }
    }

    /// <summary>Awaits one named preparation without reusing a consumed ValueTask in failure assertions.</summary>
    /// <param name="input">The borrowed fixture source.</param>
    /// <param name="limit">The inclusive copied-byte cap.</param>
    /// <param name="fileName">The exact original leaf declaration.</param>
    /// <param name="parent">The optional existing caller-owned parent.</param>
    /// <param name="token">The original request token.</param>
    /// <returns>The actual existing input owner or its unchanged failure.</returns>
    private static async Task<MediaProcessInputFile> CreateNamedAsync(Stream input, long limit, string fileName,
        string? parent, CancellationToken token)
    {
        return await MediaProcessInputFile.CreateWithFileNameAsync(input, limit, fileName, parent, token);
    }

    /// <summary>Consumes one fresh disposal ValueTask and preserves its underlying Task for identity assertions.</summary>
    /// <param name="owner">The input owner whose current retirement attempt is requested.</param>
    /// <returns>The actual retirement task without an asynchronous wrapper.</returns>
    private static Task GetDisposalTask(MediaProcessInputFile owner)
    {
        return owner.DisposeAsync().AsTask();
    }

    /// <summary>Awaits one fresh legacy preparation to preserve cancellation and argument-failure precedence.</summary>
    /// <param name="input">The borrowed test source.</param>
    /// <param name="limit">The inclusive cap.</param>
    /// <param name="token">The original test request token.</param>
    /// <returns>The actual factory owner, or its unchanged failure.</returns>
    private static async Task<MediaProcessInputFile> CreateLegacyAsync(Stream input, long limit,
        CancellationToken token)
    {
        return await MediaProcessInputFile.CreateAsync(input, limit, token);
    }

    /// <summary>Awaits a fresh typed preparation to keep test failure assertions from reusing a consumed ValueTask.</summary>
    /// <param name="input">The borrowed test source.</param>
    /// <param name="limit">The inclusive cap.</param>
    /// <param name="extension">The native filename hint.</param>
    /// <param name="parent">The optional existing caller directory.</param>
    /// <param name="token">The original test request token.</param>
    /// <returns>The actual factory owner, or its unchanged failure.</returns>
    private static async Task<MediaProcessInputFile> CreateTypedAsync(Stream input, long limit, string extension,
        string? parent, CancellationToken token)
    {
        return await MediaProcessInputFile.CreateWithExtensionAsync(input, limit, extension, parent, token);
    }

    /// <summary>Interrupts the synchronous source callback with controlled original or foreign-token cancellation behavior.</summary>
    /// <param name="cancel">Whether to cancel the caller and throw a foreign-token exception.</param>
    /// <param name="cancellation">The original caller's cancellation source.</param>
    /// <param name="failure">The exact original I/O failure used by the other case.</param>
    private static void InterruptCopy(bool cancel, CancellationTokenSource cancellation, IOException failure)
    {
        if (cancel)
        {
            cancellation.Cancel();
            throw new OperationCanceledException(CancellationToken.None);
        }

        throw failure;
    }
}
