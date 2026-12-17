using System.Buffers;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Returns copied sample memory before releasing session capacity and retirement ownership.</summary>
internal sealed class DecodedMediaSampleMemory<T> : IMemoryOwner<T>
{
    private readonly Action _released;
    private IMemoryOwner<T>? _owner;

    /// <summary>Takes an allocated buffer and its already registered session sample claim.</summary>
    internal DecodedMediaSampleMemory(IMemoryOwner<T> owner, Action released)
    {
        _owner = owner;
        _released = released;
    }

    /// <summary>The retained memory, rejected after disposal.</summary>
    public Memory<T> Memory =>
        (_owner ?? throw new ObjectDisposedException(nameof(DecodedMediaSampleMemory<T>))).Memory;

    /// <summary>Returns the buffer and its session claim exactly once, even if returning memory fails.</summary>
    public void Dispose()
    {
        var owner = Interlocked.Exchange(ref _owner, null);
        if (owner is null)
        {
            return;
        }

        try
        {
            owner.Dispose();
        }
        finally
        {
            _released();
        }
    }
}
