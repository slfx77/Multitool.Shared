using System.Buffers;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Records the exact release of one synthetic decoded sample.</summary>
internal sealed class DecodedMediaAudioTestBuffer(float[] samples, Action released) : IMemoryOwner<float>
{
    private float[]? _samples = samples;

    /// <summary>The owned synthetic PCM until its sample retires.</summary>
    public Memory<float> Memory => _samples ?? throw new ObjectDisposedException(nameof(DecodedMediaAudioTestBuffer));

    /// <summary>Records one release even when cleanup is repeated.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _samples, null) is not null)
        {
            released();
        }
    }
}
