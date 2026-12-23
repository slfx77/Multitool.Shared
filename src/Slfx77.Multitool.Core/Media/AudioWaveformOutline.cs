// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Media;

/// <summary>
///     The smooth outline of a drawn waveform: a curve through every column's peak. Between two neighbouring peaks the
///     curve stays between their heights, so smoothing neither hides a peak nor invents one, and a highest or lowest
///     point keeps a level top.
/// </summary>
public static class AudioWaveformOutline
{
    /// <summary>Finds the curve's slope at each point (the monotone cubic of Fritsch and Carlson).</summary>
    /// <param name="positions">Each point's place along the sound, rising.</param>
    /// <param name="values">Each point's height.</param>
    /// <param name="slopes">Receives each point's slope, height per place.</param>
    /// <exception cref="ArgumentException">The three lists differ in length.</exception>
    public static void Slopes(ReadOnlySpan<double> positions, ReadOnlySpan<double> values, Span<double> slopes)
    {
        if (positions.Length != values.Length || slopes.Length != values.Length)
        {
            throw new ArgumentException("Positions, values and slopes must be equally long.", nameof(slopes));
        }

        var last = values.Length - 1;
        if (last < 1)
        {
            slopes.Clear();
            return;
        }

        slopes[0] = Rise(positions, values, 0);
        slopes[last] = Rise(positions, values, last - 1);
        for (var index = 1; index < last; index++)
        {
            var before = Rise(positions, values, index - 1);
            var after = Rise(positions, values, index);
            if (before * after <= 0)
            {
                // A highest or lowest point, or a level stretch beside it.
                slopes[index] = 0;
                continue;
            }

            var left = positions[index] - positions[index - 1];
            var right = positions[index + 1] - positions[index];
            var first = (2 * right) + left;
            var second = right + (2 * left);
            slopes[index] = (first + second) / ((first / before) + (second / after));
        }
    }

    /// <summary>The curve's height at a place between two neighbouring points.</summary>
    /// <param name="startPosition">The earlier point's place.</param>
    /// <param name="endPosition">The later point's place.</param>
    /// <param name="startValue">The earlier point's height.</param>
    /// <param name="endValue">The later point's height.</param>
    /// <param name="startSlope">The earlier point's slope from <see cref="Slopes" />.</param>
    /// <param name="endSlope">The later point's slope from <see cref="Slopes" />.</param>
    /// <param name="position">A place from the earlier point to the later one.</param>
    /// <returns>The height there; the nearer point's height outside the two.</returns>
    public static double At(double startPosition, double endPosition, double startValue, double endValue,
        double startSlope, double endSlope, double position)
    {
        var span = endPosition - startPosition;
        if (span <= 0 || position <= startPosition)
        {
            return startValue;
        }

        if (position >= endPosition)
        {
            return endValue;
        }

        var part = (position - startPosition) / span;
        var square = part * part;
        var cube = square * part;
        return (((2 * cube) - (3 * square) + 1) * startValue) + ((cube - (2 * square) + part) * span * startSlope) +
               (((3 * square) - (2 * cube)) * endValue) + ((cube - square) * span * endSlope);
    }

    private static double Rise(ReadOnlySpan<double> positions, ReadOnlySpan<double> values, int index)
    {
        var span = positions[index + 1] - positions[index];
        return span > 0 ? (values[index + 1] - values[index]) / span : 0;
    }
}
