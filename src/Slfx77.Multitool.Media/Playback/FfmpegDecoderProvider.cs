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
            throw new ArgumentException("Provide both FFmpeg executable paths or neither.");
        if (ffmpegPath is not null &&
            (!Path.IsPathFullyQualified(ffmpegPath) || !Path.IsPathFullyQualified(ffprobePath!)))
            throw new ArgumentException("FFmpeg executable paths must be fully qualified.");
        _ffmpeg = ffmpegPath;
        _ffprobe = ffprobePath;
    }

    /// <inheritdoc />
    public string Id => "ffmpeg";

    /// <inheritdoc />
    public async ValueTask<IDecodedMediaDecoder?> TryOpenAsync(MediaDecoderInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        var paths = _ffmpeg is null ? FindInstalledTools() : (_ffmpeg, _ffprobe!);
        if (paths is not { } available) return null;
        // A configured missing tool is unavailable; an existing tool's launch/access failure remains an error.
        if (!File.Exists(available.Item1) || !File.Exists(available.Item2)) return null;
        var probe = await FfmpegMediaProbe.TryReadAsync(available.Item2, input.PreparedPath, cancellationToken)
            .ConfigureAwait(false);
        if (probe is null) return null;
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
            if (!Path.IsPathFullyQualified(directory)) continue;
            var ffmpeg = Path.Combine(directory, "ffmpeg" + suffix);
            var ffprobe = Path.Combine(directory, "ffprobe" + suffix);
            if (File.Exists(ffmpeg) && File.Exists(ffprobe)) return (ffmpeg, ffprobe);
        }

        return null;
    }
}
