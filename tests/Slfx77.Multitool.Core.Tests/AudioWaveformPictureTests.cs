using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the tile picture of a sound: one shape with a smooth outline over a clear background.</summary>
public sealed class AudioWaveformPictureTests
{
    /// <summary>A full-scale sound fills the picture's height in the stated color.</summary>
    [Fact]
    public void AFullScaleSoundFillsTheHeightInTheStatedColor()
    {
        var envelope = new AudioWaveformEnvelope(100, 1, null, 2, 2, true, 0, 0, [new AudioWaveformPeak(-1, 1)]);
        var picture = AudioWaveformPicture.Draw(envelope, 4, 8, new AudioWaveformPictureStyle(10, 20, 30, 2));
        Assert.Equal(4, picture.Width);
        Assert.Equal(8, picture.Height);
        var pixels = picture.Pixels.Span;
        for (var index = 0; index < pixels.Length; index += 4)
        {
            Assert.Equal(new byte[] { 10, 20, 30, 255 }, pixels.Slice(index, 4).ToArray());
        }
    }

    /// <summary>From a loud part to a quiet one the shape narrows steadily: no column is taller than the one before.</summary>
    [Fact]
    public void TheOutlineFallsSteadilyFromALoudPartToAQuietOne()
    {
        var envelope = new AudioWaveformEnvelope(100, 1, null, 4, 2, true, 0, 0,
            [new AudioWaveformPeak(-1, 1), new AudioWaveformPeak(-.25f, .25f)]);
        var pixels = AudioWaveformPicture.Draw(envelope, 8, 16, new AudioWaveformPictureStyle(125, 138, 144, 4)).Pixels.Span;
        var covered = new int[8];
        for (var x = 0; x < 8; x++)
        {
            for (var y = 0; y < 16; y++)
            {
                covered[x] += pixels[4 * ((y * 8) + x) + 3];
            }
        }

        // The points stand at the middles of the two halves: full height before the first, a quarter after the second.
        Assert.Equal(16 * 255, covered[0]);
        Assert.Equal(16 * 255, covered[1]);
        Assert.Equal(4 * 255, covered[6]);
        Assert.Equal(4 * 255, covered[7]);
        for (var x = 1; x < 8; x++)
        {
            Assert.True(covered[x] <= covered[x - 1], $"Column {x} is taller than the one before it.");
        }

        Assert.InRange(covered[4], (4 * 255) + 1, (16 * 255) - 1);
        Assert.Equal(0, pixels[4 * 7 + 3]);
        Assert.Equal(255, pixels[4 * ((8 * 8) + 7) + 3]);
    }

    /// <summary>Silence leaves a thin line through the middle.</summary>
    [Fact]
    public void SilenceLeavesALine()
    {
        var envelope = new AudioWaveformEnvelope(100, 1, null, 2, 2, true, 0, 0, [new AudioWaveformPeak(0, 0)]);
        var pixels = AudioWaveformPicture.Draw(envelope, 3, 9).Pixels.Span;
        for (var x = 0; x < 3; x++)
        {
            Assert.Equal(255, pixels[4 * ((4 * 3) + x) + 3]);
            Assert.Equal(0, pixels[4 * ((3 * 3) + x) + 3]);
            Assert.Equal(0, pixels[4 * ((5 * 3) + x) + 3]);
        }
    }

    /// <summary>Opposite channels draw together as one shape, and a sound with no samples draws nothing.</summary>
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
