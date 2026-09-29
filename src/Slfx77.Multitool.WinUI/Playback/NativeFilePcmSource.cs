using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback.MediaFoundation;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Opens independent bounded Windows PCM for the exact selected native audio occurrence.</summary>
/// <remarks>
///     The native reader supplies timestamps to the shared decoded PCM cursor. Gaps, preroll and overlap
///     use its existing timeline rules. This source has no player or playback clock and never transcodes a file.
/// </remarks>
public sealed class NativeFilePcmSource : IAudioSource, IAudioAnalysisIdentityProvider
{
    private readonly DecodedMediaAudioSource _source;

    /// <summary>Takes the completed waveform cursor and immutable native identity evidence.</summary>
    private NativeFilePcmSource(DecodedMediaAudioSource source, NativeFilePcmTrack track,
        DecodedMediaDescription description)
    {
        _source = source;
        SourceTrack = track;
        Description = description;
    }

    /// <summary>The actual Media Foundation source descriptor bound through complete, unambiguous catalog correspondence.</summary>
    public NativeFilePcmTrack SourceTrack { get; }

    /// <summary>The exact independent reader timeline and source-track metadata used for waveform identity.</summary>
    public DecodedMediaDescription Description { get; }

    /// <inheritdoc />
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        return _source.GetAnalysisIdentityAsync(cancellationToken);
    }

    /// <inheritdoc />
    public int SampleRate => _source.SampleRate;

    /// <inheritdoc />
    public int Channels => _source.Channels;

    /// <inheritdoc />
    public long? FrameCount => _source.FrameCount;

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
    {
        return _source.ReadAsync(samples, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return _source.DisposeAsync();
    }

    /// <summary>Opens an independent native reader while retaining the exact prepared file and its source prerequisites.</summary>
    /// <param name="preparedPath">Fully qualified path to immutable prepared bytes, not a network URL.</param>
    /// <param name="selectedAudio">Selected audio occurrence from the complete Windows playback catalog.</param>
    /// <param name="nativeCatalog">
    ///     Complete playback catalog over these same immutable bytes; independent reader IDs are bound
    ///     explicitly.
    /// </param>
    /// <param name="inputOwner">Ownership transfers at entry and includes preparation failure and cancellation.</param>
    /// <param name="cancellationToken">Cancels preparation or later caller reads; opening is drained before failure returns.</param>
    /// <returns>An independently owned PCM cursor whose frame count uses the native declared duration, or remains unknown.</returns>
    /// <exception cref="NotSupportedException">
    ///     Catalog correspondence is incomplete or ambiguous, metadata disagrees, or
    ///     Windows cannot negotiate PCM.
    /// </exception>
    /// <remarks>
    ///     A cleanup failure preserves the original exception and attaches the retained owner as
    ///     Data["NativeFilePcmSource.Retirement"] and the cleanup exception as Data["NativeFilePcmSource.CleanupFailure"].
    ///     Identity failures also include immutable descriptor evidence in Data["NativeFilePcmSource.SourceTracks"].
    /// </remarks>
    public static async ValueTask<IAudioSource> OpenAsync(string preparedPath, DecodedMediaTrack selectedAudio,
        IReadOnlyList<DecodedMediaTrack> nativeCatalog, IAsyncDisposable inputOwner,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputOwner);
        var decoder = new MfPcmDecoder(inputOwner);
        IAsyncDisposable retirement = decoder;
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(preparedPath);
            ArgumentNullException.ThrowIfNull(selectedAudio);
            ArgumentNullException.ThrowIfNull(nativeCatalog);
            var audioCatalog = nativeCatalog.Where(track => track.Kind == DecodedMediaKind.Audio).ToArray();
            if (!Path.IsPathFullyQualified(preparedPath))
                throw new ArgumentException("Native PCM input requires a fully qualified immutable file path.",
                    nameof(preparedPath));
            if (selectedAudio.Kind != DecodedMediaKind.Audio || string.IsNullOrWhiteSpace(selectedAudio.NativeId))
                throw new NotSupportedException(
                    "The selected native audio occurrence has no usable source identifier.");
            cancellationToken.ThrowIfCancellationRequested();
            // Local source resolution is synchronous. Never cancel its Task while Windows still owns the file.
            await Task.Run(() => decoder.Open(preparedPath, selectedAudio, audioCatalog, cancellationToken),
                CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var session = new DecodedMediaSession(decoder);
            retirement = session;
            var source = new DecodedMediaAudioSource(session);
            retirement = source;
            cancellationToken.ThrowIfCancellationRequested();
            return new NativeFilePcmSource(source, decoder.Track, decoder.Description);
        }
        catch (Exception error)
        {
            try
            {
                await retirement.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception cleanup)
            {
                error.Data["NativeFilePcmSource.Retirement"] = retirement;
                error.Data["NativeFilePcmSource.CleanupFailure"] = cleanup;
            }

            throw;
        }
    }
}
