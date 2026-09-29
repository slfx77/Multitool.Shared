using System.Text;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Video;

/// <summary>Exercises bounded first-video metadata parsing without a probe executable or private source.</summary>
public sealed class FfmpegVideoProbeTests
{
    /// <summary>Retains absolute stream identity, the inclusive source-area boundary and exact sub-tick truncation.</summary>
    [Fact]
    public void SelectedStreamIdentityDimensionsAndDurationRemainExact()
    {
        var bytes = Encoding.UTF8.GetBytes("""
                                           {"streams":[{"index":3,"width":4096,"height":4096,"duration":"1.23456789"}],
                                            "format":{"duration":"99.0"}}
                                           """);
        var result = FfmpegVideoProbe.Parse(bytes);
        Assert.NotNull(result);
        Assert.Equal(3, result.StreamIndex);
        Assert.Equal(4096, result.Width);
        Assert.Equal(4096, result.Height);
        Assert.Equal(TimeSpan.FromTicks(12_345_678), result.Duration);
    }

    /// <summary>Uses container duration only when stream duration is explicitly unavailable.</summary>
    /// <param name="streamDuration">An absent, null or N/A stream field.</param>
    [Theory]
    [InlineData("")]
    [InlineData("\"duration\":null")]
    [InlineData("\"duration\":\"N/A\"")]
    public void UnknownStreamDurationUsesContainerFallback(string streamDuration)
    {
        var result = FfmpegVideoProbe.Parse(Metadata(streamDuration, "\"duration\":1.25"));
        Assert.Equal(TimeSpan.FromTicks(12_500_000), Assert.IsType<FfmpegVideoProbeResult>(result).Duration);
        var unknown = FfmpegVideoProbe.Parse(Metadata(streamDuration, "\"duration\":\"N/A\""));
        Assert.Null(Assert.IsType<FfmpegVideoProbeResult>(unknown).Duration);
    }

    /// <summary>Preserves known zero rather than replacing it with a positive container duration.</summary>
    [Fact]
    public void KnownZeroDoesNotBecomeAnUnknownDuration()
    {
        var result = FfmpegVideoProbe.Parse(Metadata("\"duration\":0", "\"duration\":50"));
        Assert.Equal(TimeSpan.Zero, Assert.IsType<FfmpegVideoProbeResult>(result).Duration);
    }

    /// <summary>Parses decimal and exponent seconds without rounding ordinary sub-tick fractions upward.</summary>
    /// <param name="duration">An independently written JSON duration value.</param>
    /// <param name="ticks">Expected floor-to-tick duration.</param>
    [Theory]
    [InlineData("\"1e-7\"", 1L)]
    [InlineData("0.000000099", 0L)]
    [InlineData("\"0.00000009999999999999999999999999999\"", 0L)]
    [InlineData("\"1e-100\"", 0L)]
    [InlineData("\"0e999999999999999999999999\"", 0L)]
    [InlineData("\"922337203685.4775807\"", long.MaxValue)]
    [InlineData("\"922337203685.47758079\"", long.MaxValue)]
    public void DurationUsesExactTickBounds(string duration, long ticks)
    {
        var result = FfmpegVideoProbe.Parse(Metadata("\"duration\":" + duration));
        Assert.Equal(TimeSpan.FromTicks(ticks), Assert.IsType<FfmpegVideoProbeResult>(result).Duration);
    }

    /// <summary>Rejects malformed envelopes, duplicate identities, invalid field types and oversized dimensions.</summary>
    /// <param name="json">An independently malformed probe result.</param>
    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"streams\":{}}")]
    [InlineData("{\"streams\":[null]}")]
    [InlineData("{\"streams\":[{},{}]}")]
    [InlineData("{\"streams\":[],\"streams\":[]}")]
    [InlineData("{\"streams\":[{\"index\":-1,\"width\":1,\"height\":1}]}")]
    [InlineData("{\"streams\":[{\"index\":\"1\",\"width\":1,\"height\":1}]}")]
    [InlineData("{\"streams\":[{\"index\":1,\"index\":2,\"width\":1,\"height\":1}]}")]
    [InlineData("{\"streams\":[{\"index\":1,\"width\":0,\"height\":1}]}")]
    [InlineData("{\"streams\":[{\"index\":1,\"width\":1.5,\"height\":1}]}")]
    [InlineData("{\"streams\":[{\"index\":1,\"width\":4096,\"height\":4097}]}")]
    [InlineData("{\"streams\":[{\"index\":1,\"width\":2147483648,\"height\":1}]}")]
    public void InvalidEnvelopeOrSelectedStreamIsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(Encoding.UTF8.GetBytes(json)));
    }

    /// <summary>Rejects invalid or ambiguous durations instead of converting them to unavailable metadata.</summary>
    /// <param name="fields">Malformed duration fields in an otherwise admitted stream.</param>
    [Theory]
    [InlineData("\"duration\":true")]
    [InlineData("\"duration\":-0.0000001")]
    [InlineData("\"duration\":\"-1e-100\"")]
    [InlineData("\"duration\":\"1e100\"")]
    [InlineData("\"duration\":\"1e+\"")]
    [InlineData("\"duration\":\"NaN\"")]
    [InlineData("\"duration\":\"1,25\"")]
    [InlineData("\"duration\":\"922337203685.4775808\"")]
    [InlineData("\"duration\":1,\"duration\":2")]
    public void InvalidDurationIsRejected(string fields)
    {
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(Metadata(fields)));
    }

    /// <summary>Enforces the numeric text budget independently of a harmless all-zero magnitude.</summary>
    [Fact]
    public void DurationTextBudgetRejectsExcessEvenWhenMagnitudeIsZero()
    {
        var exact = FfmpegVideoProbe.Parse(Metadata("\"duration\":\"" + new string('0', 64) + "\""));
        Assert.Equal(TimeSpan.Zero, Assert.IsType<FfmpegVideoProbeResult>(exact).Duration);
        Assert.Throws<InvalidDataException>(() =>
            FfmpegVideoProbe.Parse(Metadata("\"duration\":\"" + new string('0', 65) + "\"")));
    }

    /// <summary>Validates supplied container fields even when the selected stream already has a known duration.</summary>
    [Fact]
    public void MalformedContainerDurationDoesNotHideBehindStreamPriority()
    {
        Assert.Throws<InvalidDataException>(() =>
            FfmpegVideoProbe.Parse(Metadata("\"duration\":1", "\"duration\":-1")));
        Assert.Throws<InvalidDataException>(() =>
            FfmpegVideoProbe.Parse(Metadata("\"duration\":1", "\"duration\":1,\"duration\":2")));
        var invalidType =
            Encoding.UTF8.GetBytes("{\"streams\":[{\"index\":1,\"width\":1,\"height\":1}],\"format\":[]}");
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(invalidType));
    }

    /// <summary>Admits exact byte/depth ceilings and rejects one-byte or one-container excess before returning metadata.</summary>
    [Fact]
    public void JsonByteAndDepthBudgetsAreInclusive()
    {
        var bounded = Encoding.UTF8.GetBytes("{\"streams\":[]}".PadRight(64 * 1024));
        Assert.Null(FfmpegVideoProbe.Parse(bounded));
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(new byte[64 * 1024 + 1]));
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(ReadOnlyMemory<byte>.Empty));
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(new byte[] { 0xff }));
        var depthEight = "{\"streams\":[],\"ignored\":" + new string('[', 7) + "0" + new string(']', 7) + "}";
        var depthNine = "{\"streams\":[],\"ignored\":" + new string('[', 8) + "0" + new string(']', 8) + "}";
        Assert.Null(FfmpegVideoProbe.Parse(Encoding.UTF8.GetBytes(depthEight)));
        Assert.Throws<InvalidDataException>(() => FfmpegVideoProbe.Parse(Encoding.UTF8.GetBytes(depthNine)));
    }

    /// <summary>Observes caller cancellation before input access and when the borrowed JSON memory is first accessed.</summary>
    [Fact]
    public void CancellationPreservesTheCallerIdentity()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var before = Assert.ThrowsAny<OperationCanceledException>(() =>
            FfmpegVideoProbe.Parse(ReadOnlyMemory<byte>.Empty, canceled.Token));
        Assert.Equal(canceled.Token, before.CancellationToken);

        using var during = new CancellationTokenSource();
        var bytes = Metadata("");
        using var memory = new VideoPosterTestMemory(bytes.Length, bytes, during.Cancel);
        var afterAccess =
            Assert.ThrowsAny<OperationCanceledException>(() => FfmpegVideoProbe.Parse(memory.Pixels, during.Token));
        Assert.Equal(during.Token, afterAccess.CancellationToken);
        Assert.True(memory.AccessCount > 0);
    }

    /// <summary>Creates a small synthetic response without a serializer or any production metadata construction.</summary>
    /// <param name="streamFields">Optional independently authored stream fields.</param>
    /// <param name="formatFields">Optional independently authored container fields.</param>
    /// <returns>The complete UTF-8 envelope.</returns>
    private static byte[] Metadata(string streamFields, string? formatFields = null)
    {
        var streamSuffix = streamFields.Length == 0 ? "" : "," + streamFields;
        var container = formatFields is null ? "" : ",\"format\":{" + formatFields + "}";
        return Encoding.UTF8.GetBytes("{\"streams\":[{\"index\":3,\"width\":640,\"height\":360" + streamSuffix + "}]" +
                                      container + "}");
    }
}
