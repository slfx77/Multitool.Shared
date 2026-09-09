namespace Slfx77.Multitool.Core.Media;

/// <summary>A sequential stream of normalized interleaved floating-point PCM samples.</summary>
public interface IAudioSource : IAsyncDisposable
{
    /// <summary>The PCM sample rate in frames per second.</summary>
    int SampleRate { get; }

    /// <summary>The number of interleaved channels.</summary>
    int Channels { get; }

    /// <summary>The known frame count, or null for an unknown duration.</summary>
    long? FrameCount { get; }

    /// <summary>Reads complete interleaved frames into caller-owned memory.</summary>
    /// <param name="samples">A buffer whose length is a positive multiple of Channels.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The number of samples written, a multiple of Channels; zero denotes end of stream.</returns>
    ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default);
}
