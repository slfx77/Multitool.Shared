using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks bounded split-line parsing, exact source timing and strict header/packet admission without a process.</summary>
public sealed class FfmpegFrameHashParserTests
{
    /// <summary>Arbitrary chunk boundaries preserve the final 700 ms GIF hold that the NUT transport loses.</summary>
    [Fact]
    public async Task SingleCharacterChunksPreserveExactFinalDurationAndPayloadAssociation()
    {
        var headers = new List<FfmpegFrameHashHeader>();
        var packets = new List<FfmpegFrameHashPacket>();
        var parser = Create(headers, packets);
        var transcript = "Ordinary native diagnostic\n" +
                         FfmpegFrameHashFixture.VideoHeader.Replace("\n", "\r\n", StringComparison.Ordinal) +
                         FfmpegFrameHashFixture.RedPacket + "[decoder @ 123] diagnostic retained by process owner\n" +
                         FfmpegFrameHashFixture.BluePacket;
        for (var index = 0; index < transcript.Length; index++)
        {
            await parser.AppendAsync(transcript.AsMemory(index, 1), TestContext.Current.CancellationToken);
        }

        parser.Complete();
        var header = Assert.Single(headers);
        Assert.Equal(1, header.TimeBaseNumerator);
        Assert.Equal(100, header.TimeBaseDenominator);
        Assert.Equal("video", header.MediaType);
        Assert.Equal("rawvideo", header.CodecId);
        Assert.Equal(4, header.Width);
        Assert.Equal(4, header.Height);
        Assert.Equal(2, packets.Count);
        Assert.Equal(TimeSpan.Zero, packets[0].GetPresentationTime());
        Assert.Equal(TimeSpan.FromMilliseconds(100), packets[0].GetDuration());
        Assert.Equal(10, packets[1].PresentationTimestamp);
        Assert.Equal(70, packets[1].Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(100), packets[1].GetPresentationTime());
        Assert.Equal(TimeSpan.FromMilliseconds(700), packets[1].GetDuration());
        Assert.Equal(TimeSpan.FromMilliseconds(800), packets[1].GetEndTime());
        packets[0].VerifyPayload(FfmpegFrameHashFixture.Pixels(true));
        packets[1].VerifyPayload(FfmpegFrameHashFixture.Pixels(false));
    }

    /// <summary>Float PCM metadata retains its sample rate and layout without guessing a channel count.</summary>
    [Fact]
    public async Task AudioHeaderAndPacketRetainExactSampleUnits()
    {
        var headers = new List<FfmpegFrameHashHeader>();
        var packets = new List<FfmpegFrameHashPacket>();
        var parser = Create(headers, packets);
        await parser.AppendAsync((FfmpegFrameHashFixture.AudioHeader +
                                  "0, 0, 0, 80, 320, 66c5914575c08cc81b12ffc5b113274cad436b7dc188f40d3fa2be26715310bc\n")
            .AsMemory(),
            TestContext.Current.CancellationToken);
        parser.Complete();
        var header = Assert.Single(headers);
        Assert.Equal(8000, header.SampleRate);
        Assert.Equal("mono", header.ChannelLayout);
        Assert.Null(header.Width);
        Assert.Null(header.Height);
        var packet = Assert.Single(packets);
        Assert.Equal(320, packet.ByteCount);
        Assert.Equal(TimeSpan.FromMilliseconds(10), packet.GetDuration());
    }

    /// <summary>Required header semantics cannot be silently ignored or overwritten by another stream.</summary>
    /// <param name="original">The known valid header fragment.</param>
    /// <param name="replacement">The malformed or unsupported replacement.</param>
    [Theory]
    [InlineData("#version: 2", "#version: 3")]
    [InlineData("#hash: SHA256", "#hash: MD5")]
    [InlineData("#tb 0: 1/100", "#tb 1: 1/100")]
    [InlineData("#tb 0: 1/100", "#tb 0: 0/100")]
    [InlineData("#tb 0: 1/100", "#tb 0: 1/0")]
    [InlineData("#tb 0: 1/100", "#tb 0: 1/100\n#tb 0: 1/100")]
    [InlineData("#codec_id 0: rawvideo", "#codec_id 0: h264")]
    [InlineData("#dimensions 0: 4x4", "#dimensions 0: 2147483647x2147483647")]
    [InlineData("#dimensions 0: 4x4", "#dimensions 0: 0x4")]
    [InlineData("#sar 0: 0/1", "#sample_rate 0: 8000")]
    [InlineData("#sar 0: 0/1", "#unknown_semantics 0: 1")]
    [InlineData("#hash: SHA256\n", "")]
    [InlineData("duration,     size, hash", "duration,     size, hash, extra")]
    public async Task InvalidHeadersFailBeforePublication(string original, string replacement)
    {
        var headers = new List<FfmpegFrameHashHeader>();
        var packets = new List<FfmpegFrameHashPacket>();
        var parser = Create(headers, packets);
        var input = FfmpegFrameHashFixture.VideoHeader.Replace(original, replacement, StringComparison.Ordinal);
        var failure = await Record.ExceptionAsync(async () =>
            await parser.AppendAsync(input.AsMemory(), TestContext.Current.CancellationToken));
        Assert.True(failure is InvalidDataException or NotSupportedException, failure?.ToString());
        Assert.Empty(headers);
        Assert.Empty(packets);
        Assert.Throws<InvalidOperationException>(parser.Complete);
    }

    /// <summary>Malformed timestamps, durations, hashes, raw shapes and future side data cannot become playable frames.</summary>
    /// <param name="record">One malformed packet line before its newline.</param>
    [Theory]
    [InlineData("1,0,0,10,64,hash")]
    [InlineData("0,N/A,0,10,64,hash")]
    [InlineData("0,0,9223372036854775808,10,64,hash")]
    [InlineData("0,0,0,0,64,hash")]
    [InlineData("0,0,0,-1,64,hash")]
    [InlineData("0,0,0,10,65,hash")]
    [InlineData("0,0,0,10,1048577,hash")]
    [InlineData("0,0,0,10,64,ff")]
    [InlineData("0,0,0,10,64,000000000000000000000000000000000000000000000000000000000000000g")]
    [InlineData("0,0,0,10,64,hash,S=1,4,ignored")]
    public async Task InvalidPacketMetadataIsRejected(string record)
    {
        var packets = new List<FfmpegFrameHashPacket>();
        var parser = Create([], packets);
        await parser.AppendAsync(FfmpegFrameHashFixture.VideoHeader.AsMemory(), TestContext.Current.CancellationToken);
        var input = record.Replace("hash", FfmpegFrameHashFixture.RedHash, StringComparison.Ordinal) + "\n";
        var failure = await Record.ExceptionAsync(async () =>
            await parser.AppendAsync(input.AsMemory(), TestContext.Current.CancellationToken));
        Assert.True(failure is InvalidDataException or NotSupportedException, failure?.ToString());
        Assert.Empty(packets);
    }

    /// <summary>Line limits apply across split chunks and cannot be bypassed with a large diagnostic or unterminated packet.</summary>
    [Fact]
    public async Task OversizedAndIncompleteLinesFailWithoutPublication()
    {
        var parser = Create([], [], 128);
        await parser.AppendAsync(new string('x', 128).AsMemory(), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await parser.AppendAsync("x".AsMemory(), TestContext.Current.CancellationToken));
        var missing = Create([], []);
        Assert.Throws<InvalidDataException>(missing.Complete);
        var truncated = Create([], []);
        await truncated.AppendAsync((FfmpegFrameHashFixture.VideoHeader + "0,0").AsMemory(),
            TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(truncated.Complete);
    }

    /// <summary>Backpressure is awaited, concurrent calls are rejected and caller cancellation releases a blocked publication.</summary>
    [Fact]
    public async Task BlockedPacketCallbackObservesCancellationAndDisallowsConcurrentInput()
    {
        using var cancellation = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var never = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var parser = new FfmpegFrameHashParser(1024, (_, _) => ValueTask.CompletedTask, async (_, token) =>
        {
            calls++;
            entered.SetResult();
            await never.Task.WaitAsync(token);
        });
        await parser.AppendAsync(FfmpegFrameHashFixture.VideoHeader.AsMemory(), TestContext.Current.CancellationToken);
        var pending = parser
            .AppendAsync((FfmpegFrameHashFixture.RedPacket + FfmpegFrameHashFixture.BluePacket).AsMemory(),
                cancellation.Token).AsTask();
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(pending.IsCompleted);
            Assert.Equal(1, calls);
            Assert.Throws<InvalidOperationException>(parser.Complete);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await parser.AppendAsync(ReadOnlyMemory<char>.Empty, TestContext.Current.CancellationToken));
        }
        finally
        {
            cancellation.Cancel();
        }

        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(1, calls);
        Assert.Throws<InvalidOperationException>(parser.Complete);
    }

    /// <summary>Packet input before the header, repeated metadata and post-EOF reuse remain explicit failures.</summary>
    [Fact]
    public async Task ProtocolOrderAndTerminalStateAreEnforced()
    {
        var early = Create([], []);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await early.AppendAsync(FfmpegFrameHashFixture.RedPacket.AsMemory(),
                TestContext.Current.CancellationToken));
        var repeated = Create([], []);
        await repeated.AppendAsync(FfmpegFrameHashFixture.VideoHeader.AsMemory(),
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await repeated.AppendAsync("#hash: SHA256\n".AsMemory(), TestContext.Current.CancellationToken));
        var done = Create([], []);
        await done.AppendAsync(FfmpegFrameHashFixture.VideoHeader.AsMemory(), TestContext.Current.CancellationToken);
        done.Complete();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await done.AppendAsync(FfmpegFrameHashFixture.RedPacket.AsMemory(), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates bounded synchronous collectors without replacing the production parser.</summary>
    /// <param name="headers">Receives the admitted header.</param>
    /// <param name="packets">Receives packet associations.</param>
    /// <param name="maximumLineCharacters">The fixed parser line bound.</param>
    /// <returns>A new production parser with no external process.</returns>
    private static FfmpegFrameHashParser Create(List<FfmpegFrameHashHeader> headers,
        List<FfmpegFrameHashPacket> packets,
        int maximumLineCharacters = 4096)
    {
        return new FfmpegFrameHashParser(1024 * 1024,
            (header, _) =>
            {
                headers.Add(header);
                return ValueTask.CompletedTask;
            },
            (packet, _) =>
            {
                packets.Add(packet);
                return ValueTask.CompletedTask;
            }, maximumLineCharacters);
    }
}
