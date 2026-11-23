using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Identifies normalized FFmpeg video pixels using the same bounded executable evidence as audio analysis.</summary>
/// <remarks>
///     Only NUT currently has self-contained video admission. MOV/MP4 may use external data references;
///     AVI and Matroska require their own reference review before inclusion. Incomplete identity leaves poster
///     generation available without persistence. Decoder, filter and encoder thread counts match the shared command.
/// </remarks>
internal static class FfmpegVideoAnalysisIdentity
{
    private const string Recipe =
        "ffmpeg-rawvideo-rgba-autorotate-default-swscale-default-copyts-negative-ts-retained-fps-passthrough-enc-time-base-demux-framehash-sha256-first-decode-encode-filter-threads1-v1";

    private static readonly string[] RequiredLibraries =
        ["libavutil", "libavcodec", "libavformat", "libavfilter", "libswscale"];

    /// <summary>Fingerprints the actual static decoder executable and complete pixel-conversion runtime evidence.</summary>
    /// <param name="executable">The executable used to admit the selected video track.</param>
    /// <param name="formatName">Exact ffprobe demuxer evidence.</param>
    /// <param name="admittedStamp">Executable evidence captured before decoder admission.</param>
    /// <param name="cancellationToken">Cancels bounded hashing and version inspection.</param>
    /// <returns>A complete implementation key, or null for unknown dependencies, changes or unsupported cache admission.</returns>
    internal static async ValueTask<ThumbnailCacheKey?> ReadAsync(string executable, string? formatName,
        (long Length, long WriteTicks)? admittedStamp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsSelfContained(formatName))
        {
            return null;
        }

        var bytes = await FfmpegAnalysisIdentity.ReadAsync(executable, Recipe, RequiredLibraries,
            admittedStamp, cancellationToken).ConfigureAwait(false);
        return bytes is null ? null : new ThumbnailCacheKey(bytes);
    }

    /// <summary>Admits only exact self-contained demuxer evidence; extensions and unreviewed containers are insufficient.</summary>
    internal static bool IsSelfContained(string? formatName)
    {
        return formatName == "nut";
    }

    /// <summary>Builds a pixel-decoder key with mandatory libswscale evidence and a distinct video conversion recipe.</summary>
    /// <param name="executableHash">Exact executable SHA-256.</param>
    /// <param name="versionOutput">Complete bounded UTF-8 runtime output.</param>
    /// <param name="processArchitecture">Managed process architecture.</param>
    /// <param name="osArchitecture">Native host architecture.</param>
    /// <param name="operatingSystem">Host runtime and system-library revision.</param>
    /// <returns>The optional video implementation key.</returns>
    internal static ThumbnailCacheKey? CreateKey(ReadOnlySpan<byte> executableHash, ReadOnlySpan<byte> versionOutput,
        string processArchitecture, string osArchitecture, string operatingSystem)
    {
        var bytes = FfmpegAnalysisIdentity.CreateCanonicalBytes(executableHash, versionOutput, processArchitecture,
            osArchitecture, operatingSystem, Recipe, RequiredLibraries);
        return bytes is null ? null : new ThumbnailCacheKey(bytes);
    }
}
