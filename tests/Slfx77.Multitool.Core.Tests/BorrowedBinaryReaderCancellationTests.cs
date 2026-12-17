// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks cancellation ownership across borrowed input slices and subsequent processing.</summary>
public sealed class BorrowedBinaryReaderCancellationTests
{
    /// <summary>A token obtained after nested metadata reads still cancels downstream work when its original owner cancels.</summary>
    /// <param name="streamBacked">Whether the bounded source is a borrowed stream rather than a span.</param>
    /// <returns>Completion after observing the exact original cancellation token on the downstream task.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedReadersCarryOriginalTokenIntoDownstreamWork(bool streamBacked)
    {
        using var cancellation = new CancellationTokenSource();
        var bytes = "prefix0123456789tail"u8.ToArray();
        using var stream = new MemoryStream(bytes, false);
        stream.Position = 6;
        var destination = new byte[3];
        var captured = ReadAndCaptureToken(bytes, stream, streamBacked, destination, cancellation.Token);
        Assert.Equal("345"u8.ToArray(), destination);
        Assert.Equal(cancellation.Token, captured);
        Assert.False(captured.IsCancellationRequested);

        // Processing starts after the parser has returned; it must remain attached to the original source lifetime.
        var downstream = Task.Delay(Timeout.InfiniteTimeSpan, captured);
        await cancellation.CancelAsync();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => downstream);

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(captured.IsCancellationRequested);
        Assert.Equal("prefix0123456789tail"u8.ToArray(), bytes);
        Assert.True(stream.CanRead);
    }

    /// <summary>Cancellation precedes span copying and slicing, leaving both borrowed bytes and a caller's output untouched.</summary>
    /// <param name="slice">Whether the canceled operation requests another slice rather than reading into a buffer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanceledSpanOperationDoesNotTouchBorrowedBuffers(bool slice)
    {
        using var cancellation = new CancellationTokenSource();
        var source = "prefixpayloadtail"u8.ToArray();
        byte[] destination = [0x81, 0x82, 0x83];

        var failure = Assert.Throws<OperationCanceledException>(() =>
            CancelAndUseSpanReader(source, destination, cancellation, slice));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal("prefixpayloadtail"u8.ToArray(), source);
        Assert.Equal(new byte[] { 0x81, 0x82, 0x83 }, destination);
    }

    /// <summary>The original span constructor and its descendants retain their noncancelable behavior.</summary>
    [Fact]
    public void LegacySpanConstructorRemainsNoncancelable()
    {
        var root = new BorrowedBinaryReader("prefixpayloadtail"u8);
        var nested = root.Slice(6, 7).Slice(2, 3);
        Assert.Equal(CancellationToken.None, root.CancellationToken);
        Assert.Equal(CancellationToken.None, nested.CancellationToken);
        Assert.False(nested.CancellationToken.CanBeCanceled);
        Span<byte> destination = stackalloc byte[3];
        nested.Read(0, destination);
        Assert.Equal("ylo"u8.ToArray(), destination.ToArray());
    }

    /// <summary>Reads a nested view and returns only its token, allowing work after the stack-only reader retires.</summary>
    /// <param name="bytes">The complete borrowed span, including a six-byte prefix.</param>
    /// <param name="stream">The same bytes with its cursor positioned after the prefix.</param>
    /// <param name="streamBacked">Selects the stream or span constructor.</param>
    /// <param name="destination">Receives three source bytes.</param>
    /// <param name="token">The source owner's cancellation token.</param>
    /// <returns>The original token exposed by the second nested slice.</returns>
    private static CancellationToken ReadAndCaptureToken(byte[] bytes, Stream stream, bool streamBacked,
        byte[] destination, CancellationToken token)
    {
        var root = streamBacked
            ? new BorrowedBinaryReader(stream, token)
            : new BorrowedBinaryReader(bytes.AsSpan(6), token);
        var nested = root.Slice(2, 6).Slice(1, 3);
        Assert.Equal(token, root.CancellationToken);
        Assert.Equal(token, nested.CancellationToken);
        nested.Read(0, destination);
        return nested.CancellationToken;
    }

    /// <summary>Cancels after existing slices are created, then attempts a bounded read or a further slice.</summary>
    /// <param name="source">Caller-owned bytes that neither operation may modify.</param>
    /// <param name="destination">Caller-owned bytes that a canceled read must leave unchanged.</param>
    /// <param name="cancellation">The source owner canceled after reader construction.</param>
    /// <param name="slice">Selects slicing or reading as the canceled operation.</param>
    /// <exception cref="OperationCanceledException">The original source cancellation is observed before either operation.</exception>
    private static void CancelAndUseSpanReader(byte[] source, byte[] destination,
        CancellationTokenSource cancellation, bool slice)
    {
        var reader = new BorrowedBinaryReader(source, cancellation.Token).Slice(6, 7).Slice(2, 3);
        cancellation.Cancel();
        if (slice)
        {
            reader.Slice(0, 1);
        }
        else
        {
            reader.Read(0, destination);
        }
    }
}
