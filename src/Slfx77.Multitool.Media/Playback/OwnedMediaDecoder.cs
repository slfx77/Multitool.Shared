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
    private Task? _retirement;
    private bool _retirementStarted;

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

    /// <inheritdoc />
    /// <summary>Returns the underlying decoder's source and track description without copying it.</summary>
    public DecodedMediaDescription Description => _decoder.Description;

    /// <inheritdoc />
    /// <summary>Returns the underlying decoder's currently aligned track selection.</summary>
    public DecodedMediaTrackSelection Selection => _decoder.Selection;

    /// <inheritdoc />
    /// <summary>Forwards optional audio identity inspection while decoder retirement has not started.</summary>
    /// <param name="cancellationToken">Checked before delegation and passed to the identity provider.</param>
    /// <returns>The underlying provider's identity result, or null when the decoder exposes no audio identity provider.</returns>
    /// <exception cref="ObjectDisposedException">Retirement has started, including after an unsuccessful retirement attempt.</exception>
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        cancellationToken.ThrowIfCancellationRequested();
        return _decoder is IAudioAnalysisIdentityProvider identity
            ? identity.GetAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<AudioWaveformCacheKey?>(null);
    }

    /// <inheritdoc />
    /// <summary>Forwards a video read to the decoder after rejecting work once retirement starts.</summary>
    /// <param name="cancellationToken">Passed unchanged to the decoder's read operation.</param>
    /// <returns>The decoder's borrowed frame, valid until its next call, or null when no frame is available.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        return _decoder.ReadVideoAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Forwards a bounded PCM read after rejecting work once retirement starts.</summary>
    /// <param name="samples">Caller-owned interleaved output memory aligned to the selected channel count.</param>
    /// <param name="cancellationToken">Passed unchanged to the decoder's read operation.</param>
    /// <returns>The decoder's actual frame range and timestamp; a zero count denotes no decoded frames.</returns>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        return _decoder.ReadAudioAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Forwards coordinated track selection and repositioning while retirement has not started.</summary>
    /// <param name="request">The requested tracks and common timeline position.</param>
    /// <param name="cancellationToken">Passed unchanged to the decoder's seek operation.</param>
    /// <returns>The decoder's actual aligned position and selection.</returns>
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
            {
                _retirement = RetireAsync();
            }

            return new ValueTask(_retirement);
        }
    }

    /// <inheritdoc />
    /// <summary>Forwards optional video identity inspection while decoder retirement has not started.</summary>
    /// <param name="cancellationToken">Checked before delegation and passed to the identity provider.</param>
    /// <returns>The underlying provider's identity result, or null when the decoder exposes no video identity provider.</returns>
    /// <exception cref="ObjectDisposedException">Retirement has started, including after an unsuccessful retirement attempt.</exception>
    public ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfRetiring();
        cancellationToken.ThrowIfCancellationRequested();
        return _decoder is IVideoAnalysisIdentityProvider identity
            ? identity.GetVideoAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<ThumbnailCacheKey?>(null);
    }

    /// <summary>Retains owners after an already failed decoder drain, permitting only explicit retirement retries.</summary>
    /// <param name="decoder">The decoder whose earlier disposal did not complete.</param>
    /// <param name="inputOwner">The input that must remain retained until decoder disposal succeeds.</param>
    /// <returns>An owning retirement handle that rejects further decoding without retrying disposal here.</returns>
    internal static OwnedMediaDecoder RetainForRetirement(IDecodedMediaDecoder decoder, IAsyncDisposable inputOwner)
    {
        return new OwnedMediaDecoder(decoder, inputOwner) { _retirementStarted = true };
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
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_retirementStarted, this);
        }
    }
}
