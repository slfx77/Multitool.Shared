using System.Buffers;

namespace Slfx77.Multitool.Core.Media;

/// <summary>Owns normalized pixels independently of mutable decoder storage.</summary>
public sealed class DecodedVideoSample : IAsyncDisposable
{
    private IMemoryOwner<byte>? _owner;

    /// <summary>Takes memory ownership only after validating the complete frame.</summary>
    /// <param name="owner">Pixel memory retained until sample disposal.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="timestamp">Presentation timestamp on the common timeline.</param>
    /// <param name="duration">Positive presentation duration.</param>
    /// <param name="generation">Session generation producing this frame.</param>
    public DecodedVideoSample(IMemoryOwner<byte> owner, int width, int height,
        TimeSpan timestamp, TimeSpan duration, long generation)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        Image = new DecodedImage(width, height, owner.Memory[..checked(width * height * 4)]);
        Timestamp = timestamp;
        Duration = duration;
        Generation = generation;
        _owner = owner;
    }

    /// <summary>Pixels borrowed until this sample is disposed.</summary>
    public DecodedImage Image { get; }
    /// <summary>The presentation timestamp.</summary>
    public TimeSpan Timestamp { get; }
    /// <summary>The actual presentation duration, including repeated displays.</summary>
    public TimeSpan Duration { get; }
    /// <summary>The producing session generation.</summary>
    public long Generation { get; }

    /// <summary>Returns retained memory and buffer capacity exactly once.</summary>
    public ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref _owner, null)?.Dispose();
        return ValueTask.CompletedTask;
    }
}
