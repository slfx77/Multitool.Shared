using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Configures optional bounded waveform persistence without opening storage or delaying playback.</summary>
/// <remarks>
///     Persistence requires the independently opened decoder to identify its actual implementation and
///     external inputs. An unavailable identity leaves progressive waveform generation enabled and uncached.
/// </remarks>
public sealed class MediaWaveformCacheOptions
{
    private readonly string _directory;
    private readonly AudioWaveformOptions _options;

    /// <summary>Retains a dedicated cache location and immutable envelope limits without performing file access.</summary>
    /// <param name="directory">An absolute application-owned waveform directory, separate from source and export files.</param>
    /// <param name="options">Envelope resolution and read limits, also included in cache identity.</param>
    public MediaWaveformCacheOptions(string directory, AudioWaveformOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("Waveform storage requires an absolute dedicated directory.",
                nameof(directory));
        }

        _directory = Path.GetFullPath(directory);
        _options = options ?? new AudioWaveformOptions();
    }

    /// <summary>Resolves the platform's per-user waveform location without creating directories.</summary>
    /// <param name="applicationId">The invariant application identity used by its existing cache services.</param>
    /// <returns>Configuration, or null when the platform cannot supply usable per-user storage.</returns>
    /// <exception cref="ArgumentException">The application identifier is invalid.</exception>
    public static MediaWaveformCacheOptions? ForApplication(string applicationId)
    {
        ApplicationCacheLocation.ValidateApplicationId(applicationId);
        try
        {
            return new MediaWaveformCacheOptions(ApplicationCacheLocation.GetDirectory(applicationId, "Waveforms"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Uses the independently opened Windows reader's actual descriptor, never a playback catalog's unrelated ID.</summary>
    internal AudioWaveformCacheRequest? CreateNative(MediaDecoderInput input, IAudioSource source)
    {
        if (source is not NativeFilePcmSource native)
        {
            return null;
        }

        var audio = native.Description.Tracks.SingleOrDefault(track => track.Kind == DecodedMediaKind.Audio);
        return audio is null ? null : Create(input, native.Description, audio, source);
    }

    /// <summary>Creates persistence for the selected decoded occurrence without reading samples or changing its position.</summary>
    internal AudioWaveformCacheRequest? CreateDecoded(MediaDecoderInput input, DecodedMediaDescription description,
        DecodedMediaTrack selectedAudio, IAudioSource source)
    {
        return Create(input, description, selectedAudio, source);
    }

    /// <summary>Defers actual decoder fingerprinting and bounded input hashing until the owning waveform worker runs.</summary>
    private AudioWaveformCacheRequest? Create(MediaDecoderInput input, DecodedMediaDescription description,
        DecodedMediaTrack selectedAudio, IAudioSource source)
    {
        if (source is not IAudioAnalysisIdentityProvider identity)
        {
            return null;
        }

        return AudioWaveformCacheRequest.FromPreparedMediaFile(_directory, input.PreparedPath, selectedAudio,
            description, "shared.decoded-pcm-waveform.v1", async token =>
                await identity.GetAnalysisIdentityAsync(token).ConfigureAwait(false) ??
                throw new NotSupportedException("The complete waveform decoder identity is unavailable."),
            _options, input.AssetReference);
    }
}
