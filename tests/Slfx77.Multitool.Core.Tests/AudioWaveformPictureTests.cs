using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the tile picture of a sound: one bar per column over a clear background.</summary>
public sealed class AudioWaveformPictureTests
{
    /// <summary>A full-scale column fills its height, a quiet one stays near the middle, and the rest stays clear.</summary>
    [Fact]
    public void BarsSpanEachColumnsPeaksOverAClearBackground()
    {
        var envelope = new AudioWaveformEnvelope(100, 1, null, 4, 2, true, 0, 0,
            [new AudioWaveformPeak(-1, 1), new AudioWaveformPeak(-.5f, .5f)]);
        var picture = AudioWaveformPicture.Draw(envelope, 2, 9);
        Assert.Equal(2, picture.Width);
        Assert.Equal(9, picture.Height);
        var pixels = picture.Pixels.Span;
        for (var y = 0; y < 9; y++)
        {
            Assert.Equal(255, pixels[4 * (y * 2) + 3]);
            Assert.Equal(y is >= 2 and <= 6, pixels[4 * ((y * 2) + 1) + 3] == 255);
        }

        Assert.Equal(new byte[] { 125, 138, 144, 255 }, pixels[..4].ToArray());
    }

    /// <summary>Opposite channels draw together as one bar, and a sound with no samples draws nothing.</summary>
    [Fact]
    public void ChannelsDrawTogetherAndAnEmptySoundStaysClear()
    {
        var stereo = new AudioWaveformEnvelope(100, 2, null, 2, 2, true, 0, 0,
            [new AudioWaveformPeak(0, 1), new AudioWaveformPeak(-1, 0)]);
        var both = AudioWaveformPicture.Draw(stereo, 1, 5).Pixels.Span;
        for (var y = 0; y < 5; y++)
        {
            Assert.Equal(255, both[4 * y + 3]);
        }

        var empty = new AudioWaveformEnvelope(100, 1, null, 0, 1, true, 0, 0, []);
        Assert.All(AudioWaveformPicture.Draw(empty, 3, 3).Pixels.ToArray(), static value => Assert.Equal(0, value));
    }
}
