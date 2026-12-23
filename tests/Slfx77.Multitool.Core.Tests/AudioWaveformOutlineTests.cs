using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies the smooth outline of a drawn waveform: through every peak, never beyond two neighbours.</summary>
public sealed class AudioWaveformOutlineTests
{
    /// <summary>The curve meets every point and stays between each pair of neighbours, so no peak is hidden or made.</summary>
    [Fact]
    public void TheCurveMeetsEveryPointAndStaysBetweenNeighbours()
    {
        double[] positions = [0, 1, 2.5, 3, 5];
        double[] values = [0, 1, 0.2, 0.2, 0.9];
        var slopes = new double[values.Length];
        AudioWaveformOutline.Slopes(positions, values, slopes);
        for (var index = 0; index < values.Length - 1; index++)
        {
            var low = Math.Min(values[index], values[index + 1]);
            var high = Math.Max(values[index], values[index + 1]);
            for (var step = 0; step <= 20; step++)
            {
                var position = positions[index] + ((positions[index + 1] - positions[index]) * step / 20);
                var value = AudioWaveformOutline.At(positions[index], positions[index + 1], values[index], values[index + 1],
                    slopes[index], slopes[index + 1], position);
                Assert.InRange(value, low - 1e-9, high + 1e-9);
            }

            Assert.Equal(values[index], AudioWaveformOutline.At(positions[index], positions[index + 1], values[index],
                values[index + 1], slopes[index], slopes[index + 1], positions[index]), 9);
            Assert.Equal(values[index + 1], AudioWaveformOutline.At(positions[index], positions[index + 1], values[index],
                values[index + 1], slopes[index], slopes[index + 1], positions[index + 1]), 9);
        }
    }

    /// <summary>A highest point and a level stretch keep a level outline; a steady rise keeps its slope.</summary>
    [Fact]
    public void PeaksAndLevelStretchesAreLevelAndARiseKeepsItsSlope()
    {
        double[] positions = [0, 1, 2, 3, 4];
        var slopes = new double[5];
        AudioWaveformOutline.Slopes(positions, [0, 1, 0, 0, 0], slopes);
        Assert.Equal(0, slopes[1]);
        Assert.Equal(0, slopes[2]);
        Assert.Equal(0, slopes[3]);
        AudioWaveformOutline.Slopes(positions, [0, 2, 4, 6, 8], slopes);
        Assert.All(slopes, static slope => Assert.Equal(2, slope, 9));
    }

    /// <summary>One point has no slope, and lists of different lengths are refused.</summary>
    [Fact]
    public void OnePointIsLevelAndUnequalListsAreRefused()
    {
        var slope = new double[] { 5 };
        AudioWaveformOutline.Slopes([1], [3], slope);
        Assert.Equal(0, slope[0]);
        Assert.Throws<ArgumentException>(static () => AudioWaveformOutline.Slopes([0, 1], [0, 1], new double[1]));
    }
}
