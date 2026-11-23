using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Optionally supplies FFmpeg decoding after the platform player declines an input.</summary>
/// <remarks>
///     Nothing is downloaded, installed or launched by construction. The default searches absolute PATH
///     entries only when invoked. Register application providers after this provider in the shared fallback chain.
/// </remarks>
public sealed class FfmpegDecoderProvider : IMediaDecoderProvider
{
    private readonly string? _ffmpeg;
    private readonly string? _ffprobe;

    /// <summary>Uses an explicit tool pair or defers discovery of an already installed pair until fallback is needed.</summary>
    /// <param name="ffmpegPath">Fully qualified executable, or null with ffprobePath to use PATH.</param>
    /// <param name="ffprobePath">Fully qualified probe executable, or null with ffmpegPath.</param>
    /// <exception cref="ArgumentException">Only one path is supplied, or an explicit path is relative.</exception>
    public FfmpegDecoderProvider(string? ffmpegPath = null, string? ffprobePath = null)
    {
        if (ffmpegPath is null != ffprobePath is null)
        {
            throw new ArgumentException("Provide both FFmpeg executable paths or neither.");
        }

        if (ffmpegPath is not null &&
            (!Path.IsPathFullyQualified(ffmpegPath) || !Path.IsPathFullyQualified(ffprobePath!)))
        {
            throw new ArgumentException("FFmpeg executable paths must be fully qualified.");
        }

        _ffmpeg = ffmpegPath;
        _ffprobe = ffprobePath;
    }

    /// <inheritdoc />
    /// <summary>Returns the invariant provider registration identifier, ffmpeg.</summary>
    public string Id => "ffmpeg";

    /// <inheritdoc />
    /// <summary>Probes both audio and video tracks and admits their supported decoding paths using an installed FFmpeg pair.</summary>
    /// <param name="input">The immutable prepared source borrowed until the returned decoder finishes retirement.</param>
    /// <param name="cancellationToken">Cancels dependency admission, probing and decoder preparation.</param>
    /// <returns>An owned decoder, or null for absent tools, unrecognized media or unavailable required decoding support.</returns>
    /// <remarks>
    ///     Ordinary I/O and malformed-media errors propagate; this provider neither installs tools nor owns the prepared
    ///     input.
    /// </remarks>
    public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default)
    {
        return TryOpenCoreAsync(input, null, cancellationToken);
    }

    /// <summary>Opens only the explicitly requested component for composition with an application-supplied codec.</summary>
    /// <param name="input">The borrowed immutable prepared source, retained until the returned decoder retires.</param>
    /// <param name="mediaKind">The audio or video component this decoder must deliver.</param>
    /// <param name="cancellationToken">Cancels the single probe, component admission and process preparation.</param>
    /// <returns>An owning component decoder, or null when that kind or its required decoder is unavailable.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The requested component kind is not audio or video.</exception>
    /// <remarks>
    ///     This is an explicit component factory, not complete-source admission. The caller must supply any other
    ///     required source tracks through its owning composition and normal admission checks. Absolute stream indices,
    ///     native identities and source timestamps are retained; unsupported occurrences of the requested kind remain
    ///     described. Ordinary provider admission continues to inspect both media kinds.
    /// </remarks>
    public ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input, DecodedMediaKind mediaKind,
        CancellationToken cancellationToken = default)
    {
        if (mediaKind is not (DecodedMediaKind.Audio or DecodedMediaKind.Video))
        {
            throw new ArgumentOutOfRangeException(nameof(mediaKind));
        }

        return TryOpenCoreAsync(input, mediaKind, cancellationToken);
    }

    /// <summary>Probes once and narrows only an explicitly requested component before existing decoder admission.</summary>
    /// <param name="input">The unchanged borrowed prepared input and original source identity.</param>
    /// <param name="mediaKind">An explicit component, or null for unchanged complete-source admission.</param>
    /// <param name="cancellationToken">Cancels dependency discovery, probing and admitted decoder work.</param>
    /// <returns>The existing owning decoder, or null for absent dependencies, media or decoder support.</returns>
    private async ValueTask<IDecodedMediaDecoder?> TryOpenCoreAsync(MediaDecoderInput input,
        DecodedMediaKind? mediaKind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = _ffmpeg is null ? FindInstalledTools() : (_ffmpeg, _ffprobe!);
        if (paths is not { } available)
        {
            return null;
        }

        // A configured missing tool is unavailable; an existing tool's launch/access failure remains an error.
        if (!File.Exists(available.Item1) || !File.Exists(available.Item2))
        {
            return null;
        }

        var probe = await FfmpegMediaProbe.TryReadAsync(available.Item2, input.PreparedPath, cancellationToken)
            .ConfigureAwait(false);
        if (probe is null)
        {
            return null;
        }

        if (mediaKind is not null)
        {
            var componentTracks = probe.Tracks.Where(track => track.Kind == mediaKind).ToArray();
            if (componentTracks.Length == 0)
            {
                return null;
            }

            // A complete container span can include an omitted soundtrack or video tail. Exact retained-track
            // endpoints may still establish this component's duration; the container fallback cannot do so.
            var duration = probe.Tracks.Any(track => track.Kind is not null && track.Kind != mediaKind)
                ? null
                : probe.Duration;
            probe = new FfmpegMediaProbeResult(componentTracks, probe.StartTime, duration, probe.FormatName);
        }

        return await FfmpegMediaDecoder.TryOpenAsync(available.Item1, input.PreparedPath, probe, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Finds an installed pair without launching tools, consulting current-directory search or probing the network.</summary>
    /// <returns>The first complete pair in an absolute PATH directory, or null.</returns>
    private static (string, string)? FindInstalledTools()
    {
        var suffix = OperatingSystem.IsWindows() ? ".exe" : string.Empty;
        foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory))
            {
                continue;
            }

            var ffmpeg = Path.Combine(directory, "ffmpeg" + suffix);
            var ffprobe = Path.Combine(directory, "ffprobe" + suffix);
            if (File.Exists(ffmpeg) && File.Exists(ffprobe))
            {
                return (ffmpeg, ffprobe);
            }
        }

        return null;
    }
}
