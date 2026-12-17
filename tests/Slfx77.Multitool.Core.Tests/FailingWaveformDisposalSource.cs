using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Returns valid empty PCM while exposing a terminal resource-release failure.</summary>
internal sealed class FailingWaveformDisposalSource(Exception failure) : IAudioSource
{
    /// <summary>The observed number of terminal release attempts.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>A valid fixed PCM rate.</summary>
    public int SampleRate => 1000;

    /// <summary>A valid independent channel count.</summary>
    public int Channels => 1;

    /// <summary>The known empty duration.</summary>
    public long? FrameCount => 0;

    /// <summary>Completes without allocating source audio.</summary>
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(0);
    }

    /// <summary>Records the real cleanup attempt before failing.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        return ValueTask.FromException(failure);
    }
}
