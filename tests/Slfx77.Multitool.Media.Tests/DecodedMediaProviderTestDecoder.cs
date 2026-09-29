using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Adds controllable failed retirement to the existing decoded-media fixture.</summary>
internal sealed class DecodedMediaProviderTestDecoder : IDecodedMediaDecoder
{
    private readonly DecodedMediaTestDecoder _inner = new();
    private readonly Action<int> _retire;

    /// <summary>Retains a per-attempt retirement callback.</summary>
    /// <param name="retire">May fail before the decoder has drained.</param>
    internal DecodedMediaProviderTestDecoder(Action<int> retire)
    {
        _retire = retire;
    }

    /// <summary>The number of retirement attempts.</summary>
    internal int Attempts { get; private set; }

    /// <inheritdoc />
    public DecodedMediaDescription Description => _inner.Description;

    /// <inheritdoc />
    public DecodedMediaTrackSelection Selection => _inner.Selection;

    /// <inheritdoc />
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        return _inner.ReadVideoAsync(cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        return _inner.ReadAudioAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        return _inner.SeekAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _retire(++Attempts);
        return ValueTask.CompletedTask;
    }
}
