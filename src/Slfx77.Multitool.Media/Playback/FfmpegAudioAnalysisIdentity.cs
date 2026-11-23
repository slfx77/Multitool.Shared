using System.Diagnostics;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Applies the existing waveform recipe and self-contained audio admission to common FFmpeg identity evidence.</summary>
/// <remarks>
///     Canonical audio identity bytes remain unchanged. Shared separately identifies the primary content,
///     source occurrence, selected track, timeline and envelope options.
/// </remarks>
internal static class FfmpegAudioAnalysisIdentity
{
    private const string Recipe =
        "ffmpeg-pcm-f32le-original-rate-channels-copyts-negative-ts-retained-framehash-sha256-first-single-thread-v1";

    private static readonly string[] RequiredLibraries =
        ["libavutil", "libavcodec", "libavformat", "libavfilter", "libswresample"];

    /// <summary>Records the optional executable update stamp before decoder admission.</summary>
    internal static (long Length, long WriteTicks)? CaptureExecutableStamp(string path)
    {
        return FfmpegAnalysisIdentity.CaptureExecutableStamp(path);
    }

    /// <summary>Produces the unchanged audio key after common bounded executable and runtime validation.</summary>
    /// <param name="executable">The actual admitted executable.</param>
    /// <param name="formatName">The exact probed demuxer.</param>
    /// <param name="admittedStamp">Executable evidence captured before opening the decoder.</param>
    /// <param name="cancellationToken">Cancels identity work while its caller retains the decoder.</param>
    /// <returns>Complete optional decoder identity, or null when persistence cannot be established.</returns>
    internal static async ValueTask<AudioWaveformCacheKey?> ReadAsync(string executable, string? formatName,
        (long Length, long WriteTicks)? admittedStamp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsSelfContained(formatName))
        {
            return null;
        }

        var bytes = await FfmpegAnalysisIdentity.ReadAsync(executable, Recipe, RequiredLibraries,
            admittedStamp, cancellationToken).ConfigureAwait(false);
        return bytes is null ? null : new AudioWaveformCacheKey(bytes);
    }

    /// <summary>Admits only exact demuxers whose audio dependencies are contained in the retained primary file.</summary>
    internal static bool IsSelfContained(string? formatName)
    {
        return formatName is
            "wav" or "w64" or "aiff" or "au" or "flac" or "ogg" or "mp3" or "aac" or "ac3" or "eac3" or "dts" or "nut";
    }

    /// <summary>Recognizes the same bounded native-image evidence used by every FFmpeg analysis recipe.</summary>
    internal static bool IsNativeImage(ReadOnlySpan<byte> header)
    {
        return FfmpegAnalysisIdentity.IsNativeImage(header);
    }

    /// <summary>Rejects executable shims whose bytes do not identify the process performing decoding.</summary>
    internal static bool IsKnownShim(string executable)
    {
        return FfmpegAnalysisIdentity.IsKnownShim(executable);
    }

    /// <summary>Recognizes known package-manager shim metadata without following its configured target.</summary>
    internal static bool IsShimMetadata(string? value)
    {
        return FfmpegAnalysisIdentity.IsShimMetadata(value);
    }

    /// <summary>Builds the original audio canonical byte sequence through common static-build validation.</summary>
    /// <param name="executableHash">The verified executable SHA-256.</param>
    /// <param name="versionOutput">Complete bounded UTF-8 version output.</param>
    /// <param name="processArchitecture">Managed sample-conversion architecture.</param>
    /// <param name="osArchitecture">Native host architecture.</param>
    /// <param name="operatingSystem">Host runtime and system-library revision.</param>
    /// <returns>The unchanged optional waveform key.</returns>
    internal static AudioWaveformCacheKey? CreateKey(ReadOnlySpan<byte> executableHash,
        ReadOnlySpan<byte> versionOutput,
        string processArchitecture, string osArchitecture, string operatingSystem)
    {
        var bytes = FfmpegAnalysisIdentity.CreateCanonicalBytes(executableHash, versionOutput, processArchitecture,
            osArchitecture, operatingSystem, Recipe, RequiredLibraries);
        return bytes is null ? null : new AudioWaveformCacheKey(bytes);
    }

    /// <summary>Creates the common hidden version-only command without a source path or shell expansion.</summary>
    internal static ProcessStartInfo CreateStartInfo(string executable)
    {
        return FfmpegAnalysisIdentity.CreateStartInfo(executable);
    }
}
