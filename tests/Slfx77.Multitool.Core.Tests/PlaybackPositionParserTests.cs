using Slfx77.Multitool.Core.Playback;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies bounded absolute timestamps, exact tick precision, and rejection of ambiguous or overflowing input.</summary>
public sealed class PlaybackPositionParserTests
{
    /// <summary>Accepts explicit elapsed positions without reducing them to a clip period or losing tick precision.</summary>
    /// <param name="text">An invariant seconds or timestamp entry.</param>
    /// <param name="ticks">The independently specified expected absolute tick count.</param>
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("2.5", 25_000_000L)]
    [InlineData("150.25", 1_502_500_000L)]
    [InlineData(" 1:02.125 ", 621_250_000L)]
    [InlineData("90:00", 54_000_000_000L)]
    [InlineData("1:02:03.0000001", 37_230_000_001L)]
    [InlineData("0.0000001", 1L)]
    [InlineData("922337203685.4775807", long.MaxValue)]
    [InlineData("256204778:48:05.4775807", long.MaxValue)]
    public void ParsesExactNonnegativePositions(string text, long ticks)
    {
        Assert.True(PlaybackPositionParser.TryParse(text, out var result));
        Assert.Equal(ticks, result.Ticks);
    }

    /// <summary>Rejects incomplete, culture-dependent, nonfinite, negative, and unrepresentable positions locally.</summary>
    /// <param name="text">An invalid position entry.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e2")]
    [InlineData("1,5")]
    [InlineData("1 000")]
    [InlineData("١")]
    [InlineData(".5")]
    [InlineData("1.")]
    [InlineData("1:60")]
    [InlineData("1:60:00")]
    [InlineData("1::00")]
    [InlineData(":00")]
    [InlineData("1:00:")]
    [InlineData("1:00:00:00")]
    [InlineData("1:2.5:03")]
    [InlineData("0.00000001")]
    [InlineData("922337203685.4775808")]
    [InlineData("256204778:48:05.4775808")]
    [InlineData("99999999999999999999999999999999")]
    public void RejectsInvalidPositions(string text)
    {
        Assert.False(PlaybackPositionParser.TryParse(text, out var result));
        Assert.Equal(TimeSpan.Zero, result);
    }

    /// <summary>Enforces the same input bound used by the native entry before trimming or parsing.</summary>
    [Fact]
    public void InputLengthIsBoundedIncludingWhitespace()
    {
        Assert.True(PlaybackPositionParser.TryParse(new string('0', PlaybackPositionParser.MaximumTextLength),
            out var result));
        Assert.Equal(TimeSpan.Zero, result);
        Assert.False(PlaybackPositionParser.TryParse(new string('0', PlaybackPositionParser.MaximumTextLength + 1),
            out _));
        Assert.False(PlaybackPositionParser.TryParse(new string(' ', PlaybackPositionParser.MaximumTextLength) + "1",
            out _));
    }
}
