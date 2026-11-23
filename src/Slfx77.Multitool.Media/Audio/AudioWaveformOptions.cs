using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Immutable memory and resolution limits for progressive waveform processing.</summary>
public sealed class AudioWaveformOptions
{
    /// <summary>The min/max, clipping and adaptive-bin recipe revision required in persistent cache identities.</summary>
    public const int RecipeVersion = 1;

    /// <summary>Validates fixed bin and read-buffer limits before opening a PCM source.</summary>
    /// <param name="maximumBins">An even bin capacity between two and 16,384; default 4,096.</param>
    /// <param name="readBufferFrames">Complete PCM frames per read, between one and 65,536; default 4,096.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size exceeds its bounds or the bin capacity is odd.</exception>
    public AudioWaveformOptions(int maximumBins = 4096, int readBufferFrames = 4096)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBins, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBins, AudioWaveformEnvelope.MaximumBins);
        if ((maximumBins & 1) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBins), "Bin capacity must be even.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(readBufferFrames, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readBufferFrames, 65536);
        MaximumBins = maximumBins;
        ReadBufferFrames = readBufferFrames;
    }

    /// <summary>The fixed maximum occupied-bin count, independent of source length.</summary>
    public int MaximumBins { get; }

    /// <summary>The fixed maximum frames requested from one PCM decoder read.</summary>
    public int ReadBufferFrames { get; }
}
