using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Retains prepared input until its decoder has successfully drained and disposed.</summary>
/// <remarks>
///     The surrounding <see cref="DecodedMediaSession" /> serializes decoder calls and drains them before disposal.
///     This adapter adds ordered ownership only, without introducing another playback clock or decode queue.
///     Failed retirement is retryable and never releases input while decoder disposal remains incomplete.
/// </remarks>
public sealed class OwnedMediaDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider,
    IVideoAnalysisIdentityProvider
{
    private readonly IDecodedMediaDecoder _decoder;
    private readonly Lock _gate = new();
    private readonly IAsyncDisposable _inputOwner;
    private bool _decoderRetired;
    private bool _inputRetired;
    private bool _retirementStarted;
    private Task? _retirement;

    /// <summary>Takes ownership of an admitted decoder and the prepared input it borrows.</summary>
    /// <param name="decoder">The successfully opened decoder.</param>
    /// <param name="inputOwner">Its exclusive retained input owner.</param>
    /// <exception cref="ArgumentNullException">An owner is missing; ownership transfers only after validation.</exception>
    public OwnedMediaDecoder(IDecodedMediaDecoder decoder, IAsyncDisposable inputOwner)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        ArgumentNullException.ThrowIfNull(inputOwner);
        _decoder = decoder;
        _inputOwner = inputOwner;
    }

    /// <summary>Retains owners after an already failed decoder drain, permitting only explicit retirement retries.</summary>
    /// <param name="decoder">The decoder whose earlier disposal did not complete.</param>
    /// <param name="inputOwner">The input that must remain retained until decoder disposal succeeds.</param>
    /// <returns>An owning retirement handle that rejects further decoding without retrying disposal here.</returns>
    internal static OwnedMediaDecoder RetainForRetirement(IDecodedMediaDecoder decoder, IAsyncDisposable inputOwner)
    {
        return new OwnedMediaDecoder(decoder, inputOwner) { _retirementStarted = true };
    }

    /// <inheritdoc />
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        cancellationToken.ThrowIfCancellationRequested();
        return _decoder is IAudioAnalysisIdentityProvider identity
            ? identity.GetAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<AudioWaveformCacheKey?>(null);
    }

    /// <inheritdoc />
    public DecodedMediaDescription Description => _decoder.Description;

    /// <inheritdoc />
    public DecodedMediaTrackSelection Selection => _decoder.Selection;

    /// <inheritdoc />
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        return _decoder.ReadVideoAsync(cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        return _decoder.ReadAudioAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        return _decoder.SeekAsync(request, cancellationToken);
    }

    /// <summary>Drains the decoder first, then releases its input; concurrent calls share the current attempt.</summary>
    /// <returns>Successful ordered release, or the original retirement error with both owners retained as needed.</returns>
    /// <remarks>
    ///     A failed attempt can be retried. A successfully retired decoder is not disposed again when input release
    ///     fails.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _retirementStarted = true;
            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
                _retirement = RetireAsync();
            return new ValueTask(_retirement);
        }
    }

    /// <inheritdoc />
    public ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        cancellationToken.ThrowIfCancellationRequested();
        return _decoder is IVideoAnalysisIdentityProvider identity
            ? identity.GetVideoAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<ThumbnailCacheKey?>(null);
    }

    /// <summary>Remembers each successful retirement step so retries preserve input safety and do not repeat completed work.</summary>
    private async Task RetireAsync()
    {
        // Publish the attempt before a decoder callback can reenter the owner.
        await Task.Yield();
        if (!_decoderRetired)
        {
            await _decoder.DisposeAsync().ConfigureAwait(false);
            _decoderRetired = true;
        }

        if (!_inputRetired)
        {
            await _inputOwner.DisposeAsync().ConfigureAwait(false);
            _inputRetired = true;
        }
    }

    /// <summary>Rejects new decoding once retirement starts, including between failed cleanup attempts.</summary>
    private void ThrowIfRetiring()
    {
        lock (_gate) ObjectDisposedException.ThrowIf(_retirementStarted, this);
    }
}
