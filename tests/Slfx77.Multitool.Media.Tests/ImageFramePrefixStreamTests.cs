// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks relative image origins and read-only TIFF pointer masking across decoder read boundaries.</summary>
public sealed class ImageFramePrefixStreamTests
{
    /// <summary>Split reads replace only the four selected pointer bytes and never mutate the original stream.</summary>
    /// <param name="readSize">The decoder's requested read size across the pointer boundary.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(32)]
    public void MaskIsStableAcrossReadBoundaries(int readSize)
    {
        byte[] bytes = [90, 91, 92, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        using var input = new MemoryStream(bytes, false);
        using (var view = new ImageFramePrefixStream(input, 3, 2, TestContext.Current.CancellationToken))
        {
            Assert.Equal(0, view.Position);
            Assert.Equal(10, view.Length);
            var buffer = new byte[readSize];
            using var output = new MemoryStream();
            int count;
            while ((count = view.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, count);
            }

            Assert.Equal(new byte[] { 1, 2, 0, 0, 0, 0, 7, 8, 9, 10 }, output.ToArray());
            Assert.Equal(10, view.Position);
            Assert.Equal(-1, view.ReadByte());
        }

        Assert.True(input.CanRead);
        Assert.Equal(bytes, input.ToArray());
    }

    /// <summary>Byte, span and asynchronous array/memory reads share relative seeking and overlap masking.</summary>
    [Fact]
    public async Task SeekAndAsyncReadsKeepEncodedOrigin()
    {
        using var input = new MemoryStream([90, 91, 1, 2, 3, 4, 5, 6]);
        using var view = new ImageFramePrefixStream(input, 2, 1, TestContext.Current.CancellationToken);
        Assert.Equal(1, view.ReadByte());
        Assert.Equal(0, view.ReadByte());
        Assert.Equal(4, view.Seek(-2, SeekOrigin.End));
        var result = new byte[4];
        Assert.Equal(2, await view.ReadAsync(result.AsMemory(), TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 0, 6, 0, 0 }, result);
        Assert.Equal(0, view.Seek(-6, SeekOrigin.Current));
#pragma warning disable CA1835 // Exercise the array overload itself; the preceding assertion covers Memory<byte>.
        Assert.Equal(4, await view.ReadAsync(result, 0, 4, TestContext.Current.CancellationToken));
#pragma warning restore CA1835
        Assert.Equal(new byte[] { 1, 0, 0, 0 }, result);
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Seek(-1, SeekOrigin.Begin));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Position = 7);
    }

    /// <summary>A plain relative view preserves bytes and disposing it cannot close the borrowed input.</summary>
    [Fact]
    public void UnmaskedViewBorrowsItsInput()
    {
        using var input = new MemoryStream([7, 8, 9, 10]);
        var view = new ImageFramePrefixStream(input, 1, null, TestContext.Current.CancellationToken);
        Span<byte> bytes = stackalloc byte[3];
        view.ReadExactly(bytes);
        Assert.Equal(new byte[] { 8, 9, 10 }, bytes.ToArray());
        Assert.Throws<NotSupportedException>(() => view.SetLength(0));
        view.Dispose();
        Assert.False(view.CanRead);
        Assert.Throws<ObjectDisposedException>(() => view.ReadByte());
        Assert.True(input.CanRead);
    }

    /// <summary>Cancellation prevents a new physical read through both synchronous and asynchronous entry points.</summary>
    [Fact]
    public async Task CanceledReadLeavesBorrowedCursorUnchanged()
    {
        using var input = new MemoryStream([7, 8, 9, 10]);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var view = new ImageFramePrefixStream(input, 1, null, lifetime.Token);
        await lifetime.CancelAsync();
        Assert.ThrowsAny<OperationCanceledException>(() => view.ReadByte());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            Assert.Equal(0, await view.ReadAsync(new byte[3].AsMemory(), TestContext.Current.CancellationToken)));
        Assert.Equal(1, input.Position);
        Assert.Equal(0, view.Position);
    }

    /// <summary>Invalid origins and partial pointer ranges are rejected before moving the caller's cursor.</summary>
    [Fact]
    public void InvalidSliceCannotMoveInput()
    {
        using var input = new MemoryStream([1, 2, 3, 4, 5]);
        input.Position = 2;
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageFramePrefixStream(input, -1, null, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageFramePrefixStream(input, 6, null, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageFramePrefixStream(input, 2, 0, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ImageFramePrefixStream(input, 0, 2, default));
        Assert.Equal(2, input.Position);
    }
}
