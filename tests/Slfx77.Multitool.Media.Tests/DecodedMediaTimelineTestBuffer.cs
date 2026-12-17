using System.Buffers;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Records a synthetic sample's release without native or pooled resources.</summary>
internal sealed class DecodedMediaTimelineTestBuffer<T>(int length, Action released) : IMemoryOwner<T>
{
    private T[]? _values = new T[length];

    /// <summary>The independently owned sample storage until disposal.</summary>
    public Memory<T> Memory => _values ?? throw new ObjectDisposedException(nameof(DecodedMediaTimelineTestBuffer<T>));

    /// <summary>Releases this sample's accounting exactly once.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _values, null) is not null)
        {
            released();
        }
    }
}
