// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>
///     Retains the thumbnail API while delegating first-frame admission and decoding to the shared image
///     implementation.
/// </summary>
/// <remarks>
///     The caller supplies its existing thumbnail pixel and edge policy. The shared decoder preserves the
///     borrowed source position and ownership, reads only the first frame, and returns unresized RGBA pixels.
///     Thumbnail sizing remains the responsibility of <see cref="ImageThumbnailFitter" />.
/// </remarks>
public static class ImageThumbnailDecoder
{
    /// <summary>Checks first-frame metadata through <see cref="ImageFrameDecoder.Fits" /> without decoding pixels.</summary>
    /// <param name="input">Borrowed readable, seekable encoded image; its incoming position is restored.</param>
    /// <param name="maximumPixels">Positive inclusive thumbnail pixel-count ceiling.</param>
    /// <param name="maximumEdge">Positive inclusive thumbnail dimension ceiling.</param>
    /// <param name="cancellationToken">Cancels identification and prevents stale admission.</param>
    /// <returns>Whether the dimensions satisfy the supplied policy and managed RGBA-array limits.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    /// <exception cref="NotSupportedException">The input is not readable and seekable.</exception>
    /// <exception cref="ImageFormatException">The image cannot be identified.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both image work and cursor restoration fail.</exception>
    public static bool Fits(Stream input, int maximumPixels, int maximumEdge,
        CancellationToken cancellationToken = default)
    {
        return ImageFrameDecoder.Fits(input, maximumPixels, maximumEdge, cancellationToken);
    }

    /// <summary>Decodes one admitted first frame through <see cref="ImageFrameDecoder.Decode" />.</summary>
    /// <param name="input">Borrowed readable, seekable encoded image; its incoming position is restored.</param>
    /// <param name="maximumPixels">Positive inclusive thumbnail pixel-count ceiling.</param>
    /// <param name="maximumEdge">Positive inclusive thumbnail dimension ceiling.</param>
    /// <param name="cancellationToken">Cancels metadata reads, decoding and bounded pixel-copy segments.</param>
    /// <returns>Independent, straight-alpha, top-left RGBA pixels with their original dimensions.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    /// <exception cref="NotSupportedException">The stream cannot read/seek or dimensions exceed the supplied policy.</exception>
    /// <exception cref="ImageFormatException">The image or first frame is malformed or unsupported.</exception>
    /// <exception cref="InvalidDataException">Decoded dimensions differ from admitted metadata.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both image work and cursor restoration fail.</exception>
    public static DecodedImage Decode(Stream input, int maximumPixels, int maximumEdge,
        CancellationToken cancellationToken = default)
    {
        return ImageFrameDecoder.Decode(input, maximumPixels, maximumEdge, cancellationToken);
    }

    /// <summary>Applies shared dimension admission to metadata from application-specific image adapters.</summary>
    /// <param name="width">The declared first-frame width.</param>
    /// <param name="height">The declared first-frame height.</param>
    /// <param name="maximumPixels">Positive inclusive thumbnail pixel-count ceiling.</param>
    /// <param name="maximumEdge">Positive inclusive thumbnail dimension ceiling.</param>
    /// <returns>False for invalid, oversized or unrepresentable dimensions; otherwise true.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    public static bool FitsDimensions(int width, int height, int maximumPixels, int maximumEdge)
    {
        return ImageFrameDecoder.FitsDimensions(width, height, maximumPixels, maximumEdge);
    }
}
