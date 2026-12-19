using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Draws a sound as a small picture for a file tile, as the designs draw sounds in a gallery.</summary>
/// <remarks>
///     Each column is one bar from the lowest to the highest sample of every channel together, in one grey blue over a
///     clear background, so the tile's own colour shows around it. Silence leaves a thin line through the middle.
/// </remarks>
public static class AudioWaveformPicture
{
    private const byte Red = 125;
    private const byte Green = 138;
    private const byte Blue = 144;

    /// <summary>Reads a whole sound and draws it.</summary>
    /// <param name="openSource">Opens an independent decoder; the reading disposes it.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="cancellationToken">Cancels opening and reading.</param>
    /// <returns>The picture, its pixels in RGBA order.</returns>
    public static async ValueTask<DecodedImage> DrawAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        int width, int height, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        CheckSize(width, height);
        AudioWaveformEnvelope? envelope = null;
        await foreach (var snapshot in AudioWaveformGenerator.GenerateAsync(openSource, null, cancellationToken)
                           .ConfigureAwait(false))
        {
            envelope = snapshot;
        }

        return Draw(envelope ?? throw new InvalidDataException("The sound produced no waveform."), width, height);
    }

    /// <summary>Draws an envelope already read.</summary>
    /// <param name="envelope">The sound's peaks.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <returns>The picture, its pixels in RGBA order.</returns>
    public static DecodedImage Draw(AudioWaveformEnvelope envelope, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        CheckSize(width, height);
        var pixels = new byte[checked(width * height * 4)];
        if (envelope.BinCount == 0)
        {
            return new DecodedImage(width, height, pixels);
        }

        var columns = new AudioWaveformColumns(envelope, Math.Min(width, AudioWaveformColumns.MaximumColumns));
        var middle = (height - 1) / 2.0;
        for (var x = 0; x < width; x++)
        {
            var column = (int)((long)x * columns.Count / width);
            var low = 0f;
            var high = 0f;
            for (var channel = 0; channel < columns.Channels; channel++)
            {
                var peak = columns.GetPeak(column, channel);
                low = Math.Min(low, peak.Minimum);
                high = Math.Max(high, peak.Maximum);
            }

            var top = (int)Math.Floor(middle - (Math.Clamp(high, 0f, 1f) * middle));
            var bottom = (int)Math.Ceiling(middle - (Math.Clamp(low, -1f, 0f) * middle));
            for (var y = top; y <= bottom; y++)
            {
                var index = 4 * ((y * width) + x);
                pixels[index] = Red;
                pixels[index + 1] = Green;
                pixels[index + 2] = Blue;
                pixels[index + 3] = 255;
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
