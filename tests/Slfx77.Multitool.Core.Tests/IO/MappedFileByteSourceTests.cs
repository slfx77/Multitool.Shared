// SPDX-License-Identifier: 0BSD

using System.IO.MemoryMappedFiles;
using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>
///     Memory-mapped reads over a five-byte temporary file ("ABCDE"): the exact length, never the page-rounded view
///     capacity; readers, in-place writers and renames admitted while the file is open; borrowed accessors and mappings left
///     usable; an owned mapping closed on disposal.
/// </summary>
public sealed class MappedFileByteSourceTests
{
    private static readonly byte[] FiveBytes = [0x41, 0x42, 0x43, 0x44, 0x45];

    /// <summary>A five-byte file reports length 5, and a 16-byte read returns its 5 bytes and no more.</summary>
    [Fact]
    public async Task AnOpenedFileHasItsExactLength()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        await using var source = MappedFileByteSource.Open(file.FilePath);
        var destination = Enumerable.Repeat((byte)0xEE, 16).ToArray();

        var read = await source.ReadAsync(0, destination, TestContext.Current.CancellationToken);

        Assert.Equal(5, source.Length);
        Assert.Equal(5, read);
        Assert.Equal(FiveBytes, destination[..5]);
        Assert.All(destination[5..], value => Assert.Equal((byte)0xEE, value));
        Assert.Equal(ByteSourceAccess.RandomAccess, source.Access);
        Assert.False(source.SourceCancellation.CanBeCanceled);
    }

    /// <summary>Reads inside, at the end and at the length; offsets outside are rejected.</summary>
    [Fact]
    public async Task ReadsStopAtTheFileLength()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        await using var source = MappedFileByteSource.Open(file.FilePath);
        var destination = new byte[2];

        Assert.Equal(2, await source.ReadAsync(2, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0x43, 0x44 }, destination);
        Assert.Equal(1, await source.ReadAsync(4, destination, TestContext.Current.CancellationToken));
        Assert.Equal((byte)0x45, destination[0]);
        Assert.Equal(0, await source.ReadAsync(5, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.ReadAsync(6, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.ReadAsync(-1, destination, TestContext.Current.CancellationToken));
    }

    /// <summary>Each cached file preview can be retired without affecting other readers, even for an empty file.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OwnedMappingHonorsSourceRetirement(bool empty)
    {
        using var file = new MappedFileTestFile(empty ? [] : FiveBytes);
        using var lifetime = new CancellationTokenSource();
        await using var preview = MappedFileByteSource.Open(file.FilePath, lifetime.Token);
        await using var independent = MappedFileByteSource.Open(file.FilePath);
        var buffer = new byte[5];
        var token = TestContext.Current.CancellationToken;
        lifetime.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => preview.ReadAsync(0, buffer, token).AsTask());
        Assert.Equal(empty ? 0 : 5, await independent.ReadAsync(0, buffer, token));
        Assert.Throws<OperationCanceledException>(() => MappedFileByteSource.Open(file.FilePath, lifetime.Token));
    }

    /// <summary>An empty file, which Windows cannot map, opens with length zero and reads nothing.</summary>
    [Fact]
    public async Task AnEmptyFileOpensWithLengthZero()
    {
        using var file = new MappedFileTestFile([]);
        await using var source = MappedFileByteSource.Open(file.FilePath);

        Assert.Equal(0, source.Length);
        Assert.Equal(0, await source.ReadAsync(0, new byte[4], TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.ReadAsync(1, new byte[4], TestContext.Current.CancellationToken));
    }

    /// <summary>A missing file is reported as missing.</summary>
    [Fact]
    public void AMissingFileIsNotFound()
    {
        using var file = new MappedFileTestFile(FiveBytes);

        Assert.Throws<FileNotFoundException>(() =>
            MappedFileByteSource.Open(Path.Combine(file.DirectoryPath, "missing.bin")));
    }

    /// <summary>
    ///     Disposing an opened source closes its mapping: before, the file cannot be opened for writing without
    ///     sharing; after, it can, and the source rejects reads.
    /// </summary>
    [Fact]
    public async Task DisposingAnOpenedSourceClosesItsMapping()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        await using var source = MappedFileByteSource.Open(file.FilePath);

        Assert.ThrowsAny<IOException>(() => OpenForWriting(file.FilePath).Dispose());
        await source.DisposeAsync();

        using (var writer = OpenForWriting(file.FilePath))
        {
            Assert.Equal(5, writer.Length);
        }

        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     While an opened source holds the file, other programs may read it, write it in place and rename it: a viewer
    ///     never locks the user's file. Windows refuses to shrink a mapped file, so the source's length stays true, and
    ///     an in-place write shows through the view.
    /// </summary>
    [Fact]
    public async Task AnOpenedSourceLetsOtherProgramsWriteAndRenameTheFile()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        await using var source = MappedFileByteSource.Open(file.FilePath);

        using (var reader = new FileStream(file.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.Equal(5, reader.Length);
        }

        using (var writer = new FileStream(file.FilePath, FileMode.Open, FileAccess.Write,
                   FileShare.ReadWrite | FileShare.Delete))
        {
            writer.WriteByte(0x5A);
            writer.Flush();
            Assert.ThrowsAny<IOException>(() => writer.SetLength(2));
        }

        var moved = file.FilePath + ".moved";
        File.Move(file.FilePath, moved);
        File.Move(moved, file.FilePath);
        var destination = new byte[5];
        Assert.Equal(5, await source.ReadAsync(0, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0x5A, 0x42, 0x43, 0x44, 0x45 }, destination);
    }

    /// <summary>
    ///     A view over the whole mapping has a page-rounded capacity. The borrowed source keeps the declared length,
    ///     and disposing it leaves the accessor open and readable.
    /// </summary>
    [Fact]
    public async Task DisposingABorrowedAccessorsSourceLeavesTheAccessorUsable()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        using var mapping = MemoryMappedFile.CreateFromFile(file.FilePath, FileMode.Open, null, 0,
            MemoryMappedFileAccess.Read);
        using var accessor = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        using var retirement = new CancellationTokenSource();
        Assert.True(accessor.Capacity > FiveBytes.Length, "The premise: a whole-mapping view is page-rounded.");

        await using (var source = MappedFileByteSource.Borrow(accessor, FiveBytes.Length, retirement.Token))
        {
            var destination = new byte[16];

            Assert.Equal(5, source.Length);
            Assert.Equal(5, await source.ReadAsync(0, destination, TestContext.Current.CancellationToken));
            Assert.Equal(FiveBytes, destination[..5]);
            Assert.Equal(retirement.Token, source.SourceCancellation);
        }

        Assert.True(accessor.CanRead);
        Assert.Equal((byte)0x45, accessor.ReadByte(4));
    }

    /// <summary>Disposing a borrowed mapping's source closes only its own view; the mapping still makes views.</summary>
    [Fact]
    public async Task DisposingABorrowedMappingsSourceLeavesTheMappingUsable()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        using var mapping = MemoryMappedFile.CreateFromFile(file.FilePath, FileMode.Open, null, 0,
            MemoryMappedFileAccess.Read);

        await using (var source = MappedFileByteSource.Borrow(mapping, 3))
        {
            var destination = new byte[8];

            Assert.Equal(3, source.Length);
            Assert.Equal(1, await source.ReadAsync(2, destination, TestContext.Current.CancellationToken));
            Assert.Equal((byte)0x43, destination[0]);
        }

        using var after = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        Assert.Equal((byte)0x42, after.ReadByte(1));
    }

    /// <summary>
    ///     A borrowed source rejects a length beyond the accessor, a negative length and an already retired session,
    ///     and stops reading when its session retires.
    /// </summary>
    [Fact]
    public async Task ABorrowedSourceHonorsItsSession()
    {
        using var file = new MappedFileTestFile(FiveBytes);
        using var mapping = MemoryMappedFile.CreateFromFile(file.FilePath, FileMode.Open, null, 0,
            MemoryMappedFileAccess.Read);
        using var accessor = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        using var retired = new CancellationTokenSource();
        await retired.CancelAsync();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MappedFileByteSource.Borrow(accessor, accessor.Capacity + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MappedFileByteSource.Borrow(accessor, -1));
        Assert.ThrowsAny<OperationCanceledException>(() => MappedFileByteSource.Borrow(accessor, 5, retired.Token));

        using var retirement = new CancellationTokenSource();
        await using var source = MappedFileByteSource.Borrow(accessor, 5, retirement.Token);
        var destination = new byte[1];
        Assert.Equal(1, await source.ReadAsync(0, destination, TestContext.Current.CancellationToken));
        await retirement.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(0, destination, TestContext.Current.CancellationToken));
    }

    /// <summary>Opens the file for writing with no sharing, which fails while any handle or mapping holds it.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The writer, which the caller disposes.</returns>
    private static FileStream OpenForWriting(string path) =>
        new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
}
