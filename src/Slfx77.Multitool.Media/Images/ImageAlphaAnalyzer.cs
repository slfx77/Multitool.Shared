// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Measures root-frame or borrowed RGBA transparency through one cancellable pixel scan.</summary>
/// <remarks>
///     Certified eight-bit static PNGs use the existing native pixel decoder within its shared workspace allowance.
///     Other inputs retain the complete ImageSharp decode, including later-frame validation and metadata. Only
///     root-frame pixels contribute alpha facts; this is not an all-frame animation summary. No caller-owned bytes
///     are modified. Native output is scanned directly; the compatibility path does not create a decoded-frame copy.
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
            throw new ArgumentException("Alpha analysis requires complete RGBA pixels.", nameof(rgba));
        var any = false;
        var soft = false;
        for (var offset = 0; offset < rgba.Length && !soft; offset += 4)
        {
            if ((offset & 16383) == 0) cancellationToken.ThrowIfCancellationRequested();
            var alpha = rgba[offset + 3];
            if (alpha == 255) continue;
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
    /// <exception cref="ImageFormatException">The image or any decoded frame is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public static ImageAlphaFacts AnalyzeEncoded(byte[] encoded, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new MemoryStream(encoded, false);
        return AnalyzeEncoded(source, cancellationToken);
    }

    /// <summary>Runs the same encoded scan over a borrowed source without closing it or creating an encoded-payload copy.</summary>
    /// <param name="source">Readable encoded input at its first byte, consumed by the decoder and left open.</param>
    /// <param name="cancellationToken">Cancels source reads, full decoding and root-frame scans.</param>
    /// <returns>Measured root-frame facts; the source cursor is not restored.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ImageFormatException">The encoded image cannot be fully decoded.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    internal static ImageAlphaFacts AnalyzeEncoded(Stream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (TryAnalyzeStaticPng(source, cancellationToken) is { } nativeFacts)
        {
            return nativeFacts;
        }
        using var image = Image.LoadAsync<Rgba32>(source, cancellationToken).GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        var any = false;
        var soft = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && !soft; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = Analyze(MemoryMarshal.AsBytes(accessor.GetRowSpan(y)), cancellationToken);
                any |= row.HasTransparency;
                soft |= row.HasSoftAlpha;
            }
        });
        cancellationToken.ThrowIfCancellationRequested();
        return new ImageAlphaFacts(any, soft);
    }

    /// <summary>Measures certified static PNG pixels without changing compatibility admission for other sources.</summary>
    /// <param name="source">Borrowed input; nonseekable sources are not probed and declines restore the initial position.</param>
    /// <param name="cancellationToken">Cancels structural reads, native decoding and the final alpha scan.</param>
    /// <returns>Measured facts, or null when the original complete-image decoder must retain ownership of validation.</returns>
    /// <remarks>
    ///     The existing first-frame workspace policy bounds this optional native path. Larger images, sixteen-bit
    ///     samples, animation and uncertified metadata keep the original decoder without a new acceptance limit.
    ///     Source, cancellation and native decode failures propagate rather than triggering another decode attempt.
    /// </remarks>
    private static ImageAlphaFacts? TryAnalyzeStaticPng(Stream source, CancellationToken cancellationToken)
    {
        if (!source.CanSeek)
        {
            return null;
        }
        var origin = source.Position;
        var header = ImageHeaderAdmission.TryRead(source, requireCompleteStaticPng: true, cancellationToken);
        source.Position = origin;
        cancellationToken.ThrowIfCancellationRequested();
        if (header is not { } info ||
            !ImageFrameDecoder.FitsDimensions(info.Width, info.Height, Array.MaxLength / 4, int.MaxValue))
        {
            return null;
        }
        var allowance = (long)ImageFrameDecoder.AllocationLimitMegabytes(info.Width, info.Height) * 1024 * 1024;
        if (!StaticImagePixels.Fits(info.Width, info.Height, 4, source.Length - origin, allowance) ||
            !StaticImagePixels.Supports(source, "PNG", cancellationToken))
        {
            return null;
        }
        var decoded = StaticImagePixels.Decode(source, "PNG", info.Width, info.Height, allowance, cancellationToken);
        return Analyze(decoded.Pixels.Span, cancellationToken);
    }
}
