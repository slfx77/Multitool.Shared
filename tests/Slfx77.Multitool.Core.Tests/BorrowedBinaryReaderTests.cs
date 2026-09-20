using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks borrowed ownership and nested payload isolation for shared binary readers.</summary>
public sealed class BorrowedBinaryReaderTests
{
    /// <summary>Nested stream origins remain independent of the stream's current cursor.</summary>
    [Fact]
    public void NestedRangesUseCapturedOriginsWithoutTakingOwnership()
    {
        using var stream = new MemoryStream("prefix0123456789tail"u8.ToArray());
        stream.Position = 6;
        var reader = new BorrowedBinaryReader(stream).Slice(2, 6).Slice(1, 3);
        Assert.Equal(6, stream.Position);
        stream.Position = stream.Length;
        Span<byte> bytes = stackalloc byte[3];
        reader.Read(0, bytes);
        Assert.Equal("345"u8.ToArray(), bytes.ToArray());
        Assert.Equal(3, reader.Length);
        Assert.True(stream.CanRead);
    }

    /// <summary>Span slices use the same relative offsets and cannot expose their neighbors.</summary>
    [Fact]
    public void SpanSlicesHaveIndependentBounds()
    {
        var reader = new BorrowedBinaryReader("prefixpayloadtail"u8).Slice(6, 7).Slice(2, 3);
        Span<byte> bytes = stackalloc byte[3];
        reader.Read(0, bytes);
        Assert.Equal("ylo"u8.ToArray(), bytes.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            var isolated = new BorrowedBinaryReader("prefixpayloadtail"u8).Slice(6, 7);
            isolated.Read(6, new byte[2]);
        });
    }

    /// <summary>Invalid nested ranges fail before touching a borrowed stream.</summary>
    [Theory]
    [InlineData(-1L, 1L)]
    [InlineData(0L, -1L)]
    [InlineData(3L, 2L)]
    [InlineData(long.MaxValue, long.MaxValue)]
    public void InvalidSlicesDoNotMoveTheSource(long offset, long length)
    {
        using var stream = new MemoryStream(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            var reader = new BorrowedBinaryReader(stream);
            reader.Slice(offset, length);
        });
        Assert.Equal(0, stream.Position);
    }

    /// <summary>Cancellation reaches nested readers even when their first read has not started.</summary>
    [Fact]
    public void CancellationPropagatesToExistingSlices()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new MemoryStream(new byte[8]);
        Assert.Throws<OperationCanceledException>(() =>
        {
            var reader = new BorrowedBinaryReader(stream, cancellation.Token).Slice(2, 4);
            cancellation.Cancel();
            reader.Read(0, new byte[1]);
        });
        Assert.Equal(0, stream.Position);
        Assert.True(stream.CanRead);
    }

    /// <summary>Truncating a stream after its extent is captured produces a read failure.</summary>
    [Fact]
    public void CapturedRangeDetectsTruncation()
    {
        using var stream = new MemoryStream(new byte[8]);
        Assert.Throws<EndOfStreamException>(() =>
        {
            var reader = new BorrowedBinaryReader(stream).Slice(2, 4);
            stream.SetLength(3);
            reader.Read(0, new byte[4]);
        });
        Assert.True(stream.CanRead);
    }
}
