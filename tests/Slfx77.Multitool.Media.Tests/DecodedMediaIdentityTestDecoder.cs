using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Adds a controllable analysis identity operation to the existing decoder ownership fixture.</summary>
internal sealed class DecodedMediaIdentityTestDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider,
    IVideoAnalysisIdentityProvider
{
    private readonly DecodedMediaTestDecoder _inner = new();
    private int _activeIdentities;

    /// <summary>The identity operation under test, including deliberate noncooperation with cancellation.</summary>
    internal required Func<CancellationToken, ValueTask<AudioWaveformCacheKey?>> Identity { get; init; }

    /// <summary>Optional pixel-decoder identity work using the same observed retirement boundary.</summary>
    internal Func<CancellationToken, ValueTask<ThumbnailCacheKey?>>? VideoIdentity { get; init; }

    /// <summary>The number of video identity calls that actually reached the adapter.</summary>
    internal int VideoIdentityCalls { get; private set; }

    /// <summary>The last video identity token, including source and generation cancellation.</summary>
    internal CancellationToken VideoIdentityToken { get; private set; }

    /// <summary>The number of actual identity-provider calls forwarded by the session.</summary>
    internal int IdentityCalls { get; private set; }

    /// <summary>The last token supplied to identity work, for observing cancellation without completing the work.</summary>
    internal CancellationToken IdentityToken { get; private set; }

    /// <summary>Whether decoder disposal happened before identity work had drained.</summary>
    internal bool DisposedDuringIdentity { get; private set; }

    /// <summary>The exact underlying decoder disposal count.</summary>
    internal int Disposals => _inner.Disposals;

    /// <summary>The underlying PCM reads; identity work must never require decoding.</summary>
    internal int AudioReads => _inner.AudioReads;

    /// <summary>The underlying video reads; identity work must never require decoding.</summary>
    internal int VideoReads => _inner.VideoReads;

    /// <inheritdoc />
    /// <summary>Gets the inner fixture's current audio/video metadata and nonzero source timeline without probing or decoding.</summary>
    public DecodedMediaDescription Description => _inner.Description;

    /// <inheritdoc />
    /// <summary>Gets the inner fixture's current track selection, including any selection accepted by a delegated seek.</summary>
    public DecodedMediaTrackSelection Selection => _inner.Selection;

    /// <summary>Tracks the complete identity call, including time spent ignoring a canceled token.</summary>
    public async ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _activeIdentities);
        try
        {
            IdentityCalls++;
            IdentityToken = cancellationToken;
            return await Identity(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _activeIdentities);
        }
    }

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

    /// <summary>Records premature input release before forwarding ordinary decoder disposal.</summary>
    public ValueTask DisposeAsync()
    {
        DisposedDuringIdentity |= Volatile.Read(ref _activeIdentities) != 0;
        return _inner.DisposeAsync();
    }

    /// <summary>Observes complete video identity work without making the test adapter serialize concurrent calls itself.</summary>
    public async ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _activeIdentities);
        try
        {
            VideoIdentityCalls++;
            VideoIdentityToken = cancellationToken;
            return VideoIdentity is null ? null : await VideoIdentity(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _activeIdentities);
        }
    }
}
