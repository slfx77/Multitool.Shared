using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>How a tile's sound picture is drawn: its color and how finely its outline follows the sound.</summary>
/// <param name="Red">The shape's red.</param>
/// <param name="Green">The shape's green.</param>
/// <param name="Blue">The shape's blue.</param>
/// <param name="PointPixels">The room between two points of the outline in the picture's pixels, at least one.</param>
public readonly record struct AudioWaveformPictureStyle(byte Red, byte Green, byte Blue, int PointPixels)
{
    /// <summary>The designs' light blue with a point at every pixel, for a host that states no accent.</summary>
    public static AudioWaveformPictureStyle Default { get; } = new(96, 205, 255, 1);
}

/// <summary>Draws a sound as a small picture for a file tile, as the designs draw sounds in a gallery.</summary>
/// <remarks>
///     The sound is one filled shape between the highest and the lowest sample of every channel together, its outline
///     a smooth curve through every column's peak (<see cref="AudioWaveformOutline" />), in one color over a clear
///     background, so the tile's own color shows around it. Silence leaves a thin line through the middle. The host
///     states the color, as the player's waveform takes the accent.
/// </remarks>
public static class AudioWaveformPicture
{
    /// <summary>The places across one pixel at which the outline is read, to soften a steep edge.</summary>
    private const int EdgeSamples = 4;

    /// <summary>Reads a whole sound and draws it.</summary>
    /// <param name="openSource">Opens an independent decoder; the reading disposes it.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="style">The shape's color and fineness, or null for <see cref="AudioWaveformPictureStyle.Default" />.</param>
    /// <param name="cancellationToken">Cancels opening and reading.</param>
    /// <returns>The picture, its pixels in RGBA order.</returns>
    public static async ValueTask<DecodedImage> DrawAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        int width, int height, AudioWaveformPictureStyle? style = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        CheckSize(width, height);
        AudioWaveformEnvelope? envelope = null;
        await foreach (var snapshot in AudioWaveformGenerator.GenerateAsync(openSource, null, cancellationToken)
                           .ConfigureAwait(false))
        {
            envelope = snapshot;
        }

        return Draw(envelope ?? throw new InvalidDataException("The sound produced no waveform."), width, height, style);
    }

    /// <summary>Draws an envelope already read.</summary>
    /// <param name="envelope">The sound's peaks.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="style">The shape's color and fineness, or null for <see cref="AudioWaveformPictureStyle.Default" />.</param>
    /// <returns>The picture, its pixels in RGBA order.</returns>
    public static DecodedImage Draw(AudioWaveformEnvelope envelope, int width, int height,
        AudioWaveformPictureStyle? style = null)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        CheckSize(width, height);
        var look = style ?? AudioWaveformPictureStyle.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(look.PointPixels, 1);
        var pixels = new byte[checked(width * height * 4)];
        if (envelope.BinCount == 0)
        {
            return new DecodedImage(width, height, pixels);
        }

        var columns = new AudioWaveformColumns(envelope,
            Math.Clamp((int)Math.Ceiling(width / (double)look.PointPixels), 1, AudioWaveformColumns.MaximumColumns));
        var count = columns.Count;
        var middle = height / 2.0;
        // Silence stays a line half as thick as the points are apart.
        var least = Math.Min(middle, Math.Max(0.5, look.PointPixels / 4.0));
        var positions = new double[count];
        var top = new double[count];
        var bottom = new double[count];
        for (var column = 0; column < count; column++)
        {
            var low = 0f;
            var high = 0f;
            for (var channel = 0; channel < columns.Channels; channel++)
            {
                var peak = columns.GetPeak(column, channel);
                low = Math.Min(low, peak.Minimum);
                high = Math.Max(high, peak.Maximum);
            }

            positions[column] = (column + 0.5) * width / count;
            top[column] = middle - Math.Max(least, Math.Clamp(high, 0f, 1f) * middle);
            bottom[column] = middle + Math.Max(least, -Math.Clamp(low, -1f, 0f) * middle);
        }

        var topSlopes = new double[count];
        var bottomSlopes = new double[count];
        AudioWaveformOutline.Slopes(positions, top, topSlopes);
        AudioWaveformOutline.Slopes(positions, bottom, bottomSlopes);
        var cover = new double[height];
        var segment = 0;
        for (var x = 0; x < width; x++)
        {
            Array.Clear(cover);
            for (var sample = 0; sample < EdgeSamples; sample++)
            {
                var position = x + ((sample + 0.5) / EdgeSamples);
                while (segment < count - 2 && position > positions[segment + 1])
                {
                    segment++;
                }

                var next = Math.Min(segment + 1, count - 1);
                var upper = AudioWaveformOutline.At(positions[segment], positions[next], top[segment], top[next],
                    topSlopes[segment], topSlopes[next], position);
                var lower = AudioWaveformOutline.At(positions[segment], positions[next], bottom[segment], bottom[next],
                    bottomSlopes[segment], bottomSlopes[next], position);
                var last = Math.Min(height - 1, (int)Math.Ceiling(lower) - 1);
                for (var y = Math.Max(0, (int)Math.Floor(upper)); y <= last; y++)
                {
                    cover[y] += Math.Clamp(Math.Min(lower, y + 1) - Math.Max(upper, y), 0, 1);
                }
            }

            for (var y = 0; y < height; y++)
            {
                var alpha = (byte)Math.Round(cover[y] * 255 / EdgeSamples);
                if (alpha == 0)
                {
                    continue;
                }

                var index = 4 * ((y * width) + x);
                pixels[index] = look.Red;
                pixels[index + 1] = look.Green;
                pixels[index + 2] = look.Blue;
                pixels[index + 3] = alpha;
            }
        }

        return new DecodedImage(width, height, pixels);
    }

    private static void CheckSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    }
}
