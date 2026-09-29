namespace Slfx77.Multitool.Media.Playback;

/// <summary>Bounds independent retained samples rather than relying on a decoder's buffer size.</summary>
public sealed record DecodedMediaSessionLimits
{
    /// <summary>Maximum logical RGBA bytes in one decoded frame.</summary>
    public int MaximumVideoSampleBytes { get; init; } = 64 * 1024 * 1024;

    /// <summary>Maximum complete PCM frames requested in one read.</summary>
    public int MaximumAudioFrames { get; init; } = 65536;

    /// <summary>Maximum logical float PCM bytes in one decoded segment.</summary>
    public int MaximumAudioSampleBytes { get; init; } = 4 * 1024 * 1024;

    /// <summary>Maximum outstanding video samples, including samples borrowed by native playback.</summary>
    public int MaximumRetainedVideoSamples { get; init; } = 4;

    /// <summary>Maximum outstanding audio samples, including samples borrowed by native playback.</summary>
    public int MaximumRetainedAudioSamples { get; init; } = 8;

    /// <summary>Rejects limits that cannot admit even one normalized sample.</summary>
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumVideoSampleBytes, 4);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumAudioFrames);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumAudioSampleBytes, sizeof(float));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumRetainedVideoSamples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumRetainedAudioSamples);
    }
}
