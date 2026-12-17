// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Measures root-frame or borrowed RGBA transparency through one cancellable pixel scan.</summary>
/// <remarks>
///     Certified eight-bit static PNGs use the existing native pixel decoder within its shared workspace allowance.
///     Other inputs use complete native decoding and bounded root-row scans; PNG animation patches are validated
///     separately through the existing framing reader. Only root-frame pixels contribute alpha facts. Seekable
///     inputs remain borrowed; forward inputs retain the original decoder's EOF consumption through a temporary
///     seekable snapshot. No second root-frame array or new aggregate pixel acceptance limit is introduced.
/// </remarks>
public static class ImageAlphaAnalyzer
{
    /// <summary>Measures any nonopaque and intermediate alpha values in borrowed straight RGBA pixels.</summary>
    /// <param name="rgba">Complete four-byte pixels, borrowed unchanged until the scan completes.</param>
    /// <param name="cancellationToken">Cancels before scanning, at most every 4096 pixels and before returning.</param>
    /// <returns>Measured alpha facts, both false for an empty span.</returns>
    /// <exception cref="ArgumentException">The byte length is not a multiple of four.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public static ImageAlphaFacts Analyze(ReadOnlySpan<byte> rgba, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((rgba.Length & 3) != 0)
        {
            throw new ArgumentException("Alpha analysis requires complete RGBA pixels.", nameof(rgba));
        }

        var any = false;
        var soft = false;
        for (var offset = 0; offset < rgba.Length && !soft; offset += 4)
        {
            if ((offset & 16383) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var alpha = rgba[offset + 3];
            if (alpha == 255)
            {
                continue;
            }

            any = true;
            soft = alpha != 0;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ImageAlphaFacts(any, soft);
    }

    /// <summary>Decodes the original encoded image and measures its root frame without changing caller-owned bytes.</summary>
    /// <param name="encoded">The complete original image, borrowed unchanged through decoding.</param>
    /// <param name="cancellationToken">Cancels decoding, row scans and return of obsolete facts.</param>
    /// <returns>Root-frame transparency, preserving the existing full-decode failure behavior.</returns>
    /// <exception cref="ArgumentNullException">The encoded array is null.</exception>
    /// <exception cref="InvalidDataException">The image or any decoded frame is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public static ImageAlphaFacts AnalyzeEncoded(byte[] encoded, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new MemoryStream(encoded, false);
        return AnalyzeEncoded(source, cancellationToken);
    }

    /// <summary>Runs the encoded scan without closing the source; only forward input needs a temporary seekable snapshot.</summary>
    /// <param name="source">Readable encoded input at its first byte, consumed by the decoder and left open.</param>
    /// <param name="cancellationToken">Cancels source reads, full decoding and root-frame scans.</param>
    /// <returns>Measured root-frame facts; the source cursor is not restored.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidDataException">The encoded image cannot be fully decoded.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    internal static ImageAlphaFacts AnalyzeEncoded(Stream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (TryAnalyzeStaticPng(source, cancellationToken) is { } nativeFacts)
        {
            return nativeFacts;
        }

        if (!source.CanSeek)
        {
            // ImageSharp's original WithSeekableStreamAsync copied forward input through EOF before decoding.
            // Reuse the existing bounded-memory snapshot rather than retaining the complete encoded payload in RAM.
            using var snapshot = SeekableInputSnapshot.Create(source, long.MaxValue, cancellationToken);
            return AnalyzeSeekable(snapshot.Stream, cancellationToken);
        }

        return AnalyzeSeekable(source, cancellationToken);
    }

    /// <summary>Forces an existing raster codec over the borrowed origin and preserves complete-image validation.</summary>
    private static ImageAlphaFacts AnalyzeSeekable(Stream source, CancellationToken token)
    {
        var format = ImageHeaderAdmission.DetectFrameFormat(source, token, true);
        if (format == "PNG")
        {
            return PngAnimationDecoder.ReadAlpha(source, token);
        }

        using var input = new ImageFramePrefixStream(source, source.Position, null, true, token);
        return NativeImageFrames.AnalyzeAlpha(input, format, token);
    }

    /// <summary>Measures certified static PNG pixels without changing compatibility admission for other sources.</summary>
    /// <param name="source">Borrowed input; nonseekable sources are not probed and declines restore the initial position.</param>
    /// <param name="cancellationToken">Cancels structural reads, native decoding and the final alpha scan.</param>
    /// <returns>Measured facts, or null when complete-image decoding must retain ownership of validation.</returns>
    /// <remarks>
    ///     The existing first-frame workspace policy bounds this optional native path. Larger images, sixteen-bit
    ///     samples, animation and uncertified metadata use complete decoding without a new acceptance limit.
    ///     Source, cancellation and native decode failures propagate rather than triggering another decode attempt.
    /// </remarks>
    private static ImageAlphaFacts? TryAnalyzeStaticPng(Stream source, CancellationToken cancellationToken)
    {
        if (!source.CanSeek)
        {
            return null;
        }

        var origin = source.Position;
        var header = ImageHeaderAdmission.TryRead(source, true, cancellationToken);
        source.Position = origin;
        cancellationToken.ThrowIfCancellationRequested();
        if (header is not { } info ||
            !ImageFramePolicy.FitsDimensions(info.Width, info.Height, Array.MaxLength / 4, int.MaxValue))
        {
            return null;
        }

        var allowance = (long)ImageFramePolicy.AllocationLimitMegabytes(info.Width, info.Height) * 1024 * 1024;
        if (!StaticImagePixels.Fits(info.Width, info.Height, 4, source.Length - origin, allowance) ||
            !StaticImagePixels.Supports(source, "PNG", cancellationToken))
        {
            return null;
        }

        var decoded = StaticImagePixels.Decode(source, "PNG", info.Width, info.Height, allowance, cancellationToken);
        return Analyze(decoded.Pixels.Span, cancellationToken);
    }
}
