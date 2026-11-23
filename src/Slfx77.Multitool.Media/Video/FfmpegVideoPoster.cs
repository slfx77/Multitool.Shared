using System.Diagnostics;
using System.Globalization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Obtains one bounded poster while FFmpeg applies source display transforms and sample-aspect normalization.</summary>
/// <remarks>
///     External executables and their native allocations remain caller-selected dependencies.
///     This component neither discovers tools nor assigns them a persistent cache identity.
/// </remarks>
public static class FfmpegVideoPoster
{
    /// <summary>The explicit first-video, timed-seek and square-pixel PAM decoding profile.</summary>
    public const string RecipeId =
        "ffmpeg-first-video-duration-tenth-cap-one-second-floor-us-decode-discard-autorotate-neighbor-square-pam-v1";

    /// <summary>Probes and decodes the default poster through shared owned-process and bounded-output helpers.</summary>
    /// <param name="ffmpegPath">The caller-resolved absolute FFmpeg executable path.</param>
    /// <param name="ffprobePath">The caller-resolved absolute ffprobe executable path.</param>
    /// <param name="input">A private caller-owned snapshot retained through both process lifetimes.</param>
    /// <param name="maximumWidth">The positive requested width bound, at most 2048.</param>
    /// <param name="maximumHeight">The positive requested height bound, at most 2048.</param>
    /// <param name="cancellationToken">Cancels probing, decoding, output validation and result copying.</param>
    /// <returns>Owned RGBA pixels, or null when the admitted input has no video stream.</returns>
    /// <exception cref="InvalidDataException">A process fails or the selected frame cannot be validated.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels; the original token is preserved.</exception>
    /// <remarks>
    ///     The source's first selected video stream is explicitly mapped by its absolute index.
    ///     Positive known duration uses the shared duration-tenth/one-second position by decoding and discarding
    ///     earlier frames. An absent selected frame does not fall back to another frame. The square-pixel scale
    ///     profile requires FFmpeg's reset_sar option; an unavailable filter capability remains a decode failure.
    ///     The requested position is floored to FFmpeg's microsecond precision and then quantized by its frame
    ///     time base. It uses the normalized container timeline; a video delayed behind audio retains that delay.
    ///     Frame choice follows this backend's timing policy.
    ///     Native decoder allocation is not bounded by the captured-output limit.
    /// </remarks>
    public static async ValueTask<DecodedImage?> ReadAsync(string ffmpegPath, string ffprobePath,
        MediaProcessInputFile input, int maximumWidth, int maximumHeight,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(input);
        ValidateBounds(maximumWidth, maximumHeight);
        _ = FfmpegVideoProbe.CreateStartInfo(ffmpegPath);
        var metadata = await FfmpegVideoProbe.ReadAsync(ffprobePath, input, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (metadata is null)
        {
            return null;
        }

        var start = CreateStartInfo(ffmpegPath, input.Path, metadata, maximumWidth, maximumHeight);
        var maximumBytes = checked(maximumWidth * maximumHeight * 4 + PamVideoPosterDecoder.MaximumHeaderBytes);
        var result = await MediaProcessRunner.RunAsync(start,
                new MediaProcessOptions(maximumBytes, diagnosticName: "Video poster"), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException(
                $"Video poster decoder exited with code {result.ExitCode}. {result.StandardError}");
        }

        return PamVideoPosterDecoder.Read(result.StandardOutput, maximumWidth, maximumHeight, cancellationToken);
    }

    /// <summary>Builds a literal-argument command that retains display behavior and yields exactly one self-describing frame.</summary>
    /// <param name="executablePath">The absolute decoder path.</param>
    /// <param name="inputPath">The owned snapshot path.</param>
    /// <param name="metadata">Validated metadata for exactly the first selected video stream.</param>
    /// <param name="maximumWidth">The admitted output width bound.</param>
    /// <param name="maximumHeight">The admitted height bound.</param>
    /// <returns>The binary-capture-compatible invocation, without shell expansion or output-file publication.</returns>
    internal static ProcessStartInfo CreateStartInfo(string executablePath, string inputPath,
        FfmpegVideoProbeResult metadata, int maximumWidth, int maximumHeight)
    {
        var start = FfmpegVideoProbe.CreateStartInfo(executablePath);
        foreach (var argument in new[]
                 {
                     "-hide_banner", "-loglevel", "error", "-nostdin", "-xerror", "-threads", "1",
                     "-i", inputPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        if (metadata.Duration > TimeSpan.Zero)
        {
            // Output-side -ss discards decoded frames; failed demuxer input seeks can otherwise continue silently.
            var position = VideoPosterPosition.GetDefaultPosition(metadata.Duration, true);
            var microseconds = position.Ticks / TimeSpan.TicksPerMicrosecond;
            start.ArgumentList.Add("-ss");
            start.ArgumentList.Add(
                ((decimal)microseconds / 1_000_000).ToString("0.######", CultureInfo.InvariantCulture));
        }

        var filter = FormattableString.Invariant(
            $"scale=w='min(iw,{maximumWidth})':h='min(ih,{maximumHeight})':flags=neighbor:force_original_aspect_ratio=decrease:reset_sar=1");
        foreach (var argument in new[]
                 {
                     "-map", "0:" + metadata.StreamIndex.ToString(CultureInfo.InvariantCulture),
                     "-an", "-sn", "-dn", "-frames:v", "1", "-filter_threads", "1", "-vf", filter,
                     "-pix_fmt", "rgba", "-c:v", "pam", "-f", "image2pipe", "pipe:1"
                 })
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    /// <summary>Checks the dimensions before probing, launching a decoder or allocating captured output.</summary>
    /// <param name="maximumWidth">The requested width.</param>
    /// <param name="maximumHeight">The requested height.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is outside the shared poster bounds.</exception>
    private static void ValidateBounds(int maximumWidth, int maximumHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWidth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumWidth, VideoPoster.MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumHeight);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumHeight, VideoPoster.MaximumDimension);
    }
}
