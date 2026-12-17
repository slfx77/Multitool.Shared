// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>
///     Reads over bytes in RAM: inside, short at the end, zero at the length, offsets outside rejected, and
///     cancellation and disposal honored. The bytes are 0x10 to 0x19, so every expected value is read off the array.
/// </summary>
public sealed class MemoryByteSourceTests
{
    private static readonly byte[] Bytes = [0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19];

    /// <summary>A read inside the source copies exactly the requested bytes.</summary>
    [Fact]
    public async Task ReadInsideCopiesTheRequestedBytes()
    {
        await using var source = new MemoryByteSource(Bytes);
        var destination = new byte[4];

        var read = await source.ReadAsync(3, destination, TestContext.Current.CancellationToken);

        Assert.Equal(4, read);
        Assert.Equal(new byte[] { 0x13, 0x14, 0x15, 0x16 }, destination);
        Assert.Equal(10, source.Length);
        Assert.Equal(ByteSourceAccess.RandomAccess, source.Access);
        Assert.False(source.SourceCancellation.CanBeCanceled);
    }

    /// <summary>A read that reaches past the end is short and leaves the rest of the destination alone.</summary>
    [Fact]
    public async Task ReadAtTheEndIsShort()
    {
        await using var source = new MemoryByteSource(Bytes);
        byte[] destination = [0xEE, 0xEE, 0xEE, 0xEE, 0xEE];

        var read = await source.ReadAsync(8, destination, TestContext.Current.CancellationToken);

        Assert.Equal(2, read);
        Assert.Equal(new byte[] { 0x18, 0x19, 0xEE, 0xEE, 0xEE }, destination);
    }

    /// <summary>A read at the length, or into an empty destination, returns zero and copies nothing.</summary>
    [Fact]
    public async Task ReadAtTheLengthReturnsZero()
    {
        await using var source = new MemoryByteSource(Bytes);
        byte[] destination = [0xEE, 0xEE];

        Assert.Equal(0, await source.ReadAsync(10, destination, TestContext.Current.CancellationToken));
        Assert.Equal(0, await source.ReadAsync(0, Memory<byte>.Empty, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0xEE, 0xEE }, destination);
    }

    /// <summary>A negative offset and an offset past the length are rejected.</summary>
    [Fact]
    public async Task OffsetsOutsideTheSourceAreRejected()
    {
        await using var source = new MemoryByteSource(Bytes);
        var destination = new byte[1];

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.ReadAsync(-1, destination, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await source.ReadAsync(11, destination, TestContext.Current.CancellationToken));
    }

    /// <summary>A window of a larger array starts at its own zero and ends at its own length.</summary>
    [Fact]
    public async Task AWindowOfAnArrayReadsFromItsOwnStart()
    {
        await using var source = new MemoryByteSource(Bytes.AsMemory(2, 5));
        var destination = new byte[8];

        var read = await source.ReadAsync(1, destination, TestContext.Current.CancellationToken);

        Assert.Equal(5, source.Length);
        Assert.Equal(4, read);
        Assert.Equal(new byte[] { 0x13, 0x14, 0x15, 0x16 }, destination[..4]);
    }

    /// <summary>A canceled call reads nothing; a retired source reads nothing; otherwise reads go on.</summary>
    [Fact]
    public async Task CanceledCallsAndARetiredSourceReadNothing()
    {
        using var retirement = new CancellationTokenSource();
        using var call = new CancellationTokenSource();
        await using var source = new MemoryByteSource(Bytes, retirement.Token);
        byte[] destination = [0xEE, 0xEE];
        await call.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(0, destination, call.Token));
        Assert.Equal(new byte[] { 0xEE, 0xEE }, destination);
        Assert.Equal(2, await source.ReadAsync(0, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0x10, 0x11 }, destination);

        await retirement.CancelAsync();
        Assert.Equal(retirement.Token, source.SourceCancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(4, destination, TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0x10, 0x11 }, destination);
    }

    /// <summary>A disposed source rejects reads but keeps its length; disposing twice does no harm.</summary>
    [Fact]
    public async Task ADisposedSourceRejectsReads()
    {
        await using var source = new MemoryByteSource(Bytes);

        await source.DisposeAsync();
        await source.DisposeAsync();

        Assert.Equal(10, source.Length);
        await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await source.ReadAsync(0, new byte[1], TestContext.Current.CancellationToken));
    }
}
