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
    /// <summary>Gets the inner fixture's current audio/video metadata and nonzero source timeline without probing or decoding.</summary>
    public DecodedMediaDescription Description => _inner.Description;

    /// <inheritdoc />
    /// <summary>Gets the inner fixture's current track selection, including any selection accepted by a delegated seek.</summary>
    public DecodedMediaTrackSelection Selection => _inner.Selection;

    /// <inheritdoc />
    /// <summary>
    ///     Forwards video reading to the existing fixture without copying its reusable pixel storage or adding
    ///     serialization.
    /// </summary>
    /// <param name="cancellationToken">The token passed unchanged to the inner video operation.</param>
    /// <returns>The underlying frame operation; later reads may reuse its pixel storage.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        return _inner.ReadVideoAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Delegates PCM generation into the caller's memory without changing the inner fixture's frame accounting.</summary>
    /// <param name="samples">Caller-owned writable sample memory retained until the delegated operation completes.</param>
    /// <param name="cancellationToken">The token passed unchanged to the inner audio operation.</param>
    /// <returns>The inner frame-index, frame-count and timestamp result.</returns>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        return _inner.ReadAudioAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>
    ///     Forwards the requested position and selection to the existing fixture without adding its own cancellation
    ///     check.
    /// </summary>
    /// <param name="request">The requested position and coordinated track selection.</param>
    /// <param name="cancellationToken">The token forwarded unchanged for the inner fixture to interpret.</param>
    /// <returns>The delegated actual position and selection result.</returns>
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        return _inner.SeekAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Counts the retirement attempt and invokes its configured callback before returning completed cleanup.</summary>
    /// <returns>Completed cleanup only when the callback returns normally; callback failures propagate synchronously.</returns>
    /// <remarks>This fixture observes retry attempts through the callback and does not invoke the inner decoder's disposal.</remarks>
    public ValueTask DisposeAsync()
    {
        _retire(++Attempts);
        return ValueTask.CompletedTask;
    }
}
