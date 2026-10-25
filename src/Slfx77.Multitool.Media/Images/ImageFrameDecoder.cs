// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Identifies and decodes ordinary image pixels under explicit first-frame or indexed-frame policies.</summary>
/// <remarks>
///     Calls borrow one readable, seekable stream and restore its incoming position without closing it.
///     The owner must serialize access and keep its bytes unchanged through each call. Calls read seekable
///     input directly through cancellable borrowed views. Forced native raster codecs and the in-process PNG
///     compositor decode samples without normalization, resizing, orientation or ICC/gamma application.
///     Indexed selection preflights GIF, PNG/APNG, WebP and uniform classic TIFF prefixes. GIF/WebP views
///     hide unselected bytes; TIFF masks only the terminal next-directory pointer. Pixel budgets cover the
///     admitted RGBA canvases, scratch and result, not native codec workspace or total process memory.
///     CMYK/YCCK is necessarily converted to RGB by the native codec without an inferred device profile.
///     Calls are synchronous and belong on the existing media worker. Cancellation is checked at reads,
///     metadata steps and pixel copies; synchronous native work between callbacks is not always interruptible.
///     The original DecodeFirstFrame overload accepting a decoder and options remains a separate compatibility
///     boundary: exact supplied options, metadata, failure messages and decoder calls are unchanged.
/// </remarks>
public static class ImageFrameDecoder
{
    /// <summary>Checks first-frame dimensions without decoding its pixel data.</summary>
    /// <param name="input">Borrowed encoded image positioned at its first byte; its position is restored.</param>
    /// <param name="maximumPixels">Positive inclusive limit for the first frame's pixel count.</param>
    /// <param name="maximumEdge">Positive inclusive limit for either first-frame dimension.</param>
    /// <param name="cancellationToken">Cancels metadata reads and prevents a successful obsolete result.</param>
    /// <returns>Whether the identified dimensions satisfy both limits and permit a managed RGBA array.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    /// <exception cref="NotSupportedException">The input is not readable and seekable.</exception>
    /// <exception cref="ImageFormatException">The ordinary image cannot be identified.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both image work and restoration of the borrowed cursor fail.</exception>
    public static bool Fits(Stream input, int maximumPixels, int maximumEdge,
        CancellationToken cancellationToken = default)
    {
        ValidateInput(input, maximumPixels, maximumEdge, cancellationToken);
        return WithRestoredPosition(input, () =>
        {
            using var borrowed = new ImageFramePrefixStream(input, input.Position, null, cancellationToken);
            var info = ImageHeaderAdmission.ReadFrame(borrowed, null, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return FitsDimensions(info.Width, info.Height, maximumPixels, maximumEdge);
        });
    }

    /// <summary>Decodes only the admitted first frame to independent, straight-alpha, top-left RGBA pixels.</summary>
    /// <param name="input">Borrowed encoded image positioned at its first byte; its position is restored.</param>
    /// <param name="maximumPixels">Positive inclusive limit checked before pixel decoding.</param>
    /// <param name="maximumEdge">Positive inclusive limit for either first-frame dimension.</param>
    /// <param name="cancellationToken">Cancels identification, decoding and bounded pixel-copy segments.</param>
    /// <returns>Owned first-frame pixels that remain usable after the source closes.</returns>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    /// <exception cref="NotSupportedException">The stream cannot read/seek or dimensions exceed the caller policy.</exception>
    /// <exception cref="ImageFormatException">The image or its first frame is malformed or unsupported.</exception>
    /// <exception cref="InvalidDataException">Decoded dimensions differ from those admitted from the header.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both image work and restoration of the borrowed cursor fail.</exception>
    public static DecodedImage Decode(Stream input, int maximumPixels, int maximumEdge,
        CancellationToken cancellationToken = default)
    {
        ValidateInput(input, maximumPixels, maximumEdge, cancellationToken);
        return WithRestoredPosition(input, () =>
        {
            using var borrowed = new ImageFramePrefixStream(input, input.Position, null, cancellationToken);
            var info = ImageHeaderAdmission.ReadFrame(borrowed, null, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!FitsDimensions(info.Width, info.Height, maximumPixels, maximumEdge))
                throw new NotSupportedException("The image dimensions exceed the image decoding policy.");

            borrowed.Position = 0;
            return DecodeNeutral(borrowed, info.Format!, false, true, info.Width, info.Height, cancellationToken);
        });
    }

    /// <summary>Decodes a caller-selected ordinary raster without exposing a third-party decoder or options object.</summary>
    /// <param name="input">Borrowed readable, seekable encoded input; its incoming position is restored.</param>
    /// <param name="formatName">The exact forced format name: PNG, JPEG, GIF, BMP, TIFF, WEBP, PBM, QOI or TGA.</param>
    /// <param name="validateCompleteImage">Validates all supported animation/TIFF frames before returning frame zero; static formats expose one image.</param>
    /// <param name="skipMetadata">Skips optional metadata parsing; palette and transparency remain required.</param>
    /// <param name="cancellationToken">Cancels reads, copies and publication; original source failures retain identity.</param>
    /// <returns>Independent RGBA8 pixels, without resizing, orientation or ICC/gamma application.</returns>
    /// <exception cref="InvalidImageContentException">The forced codec rejects the image; codec-specific message text is not stable.</exception>
    /// <exception cref="UnknownImageFormatException">The image has no recognized ordinary raster signature.</exception>
    /// <exception cref="NotSupportedException">The source cannot seek/read or the managed decoded-pixel limit is exceeded.</exception>
    /// <exception cref="OperationCanceledException">The original request was canceled.</exception>
    /// <exception cref="AggregateException">Both image work and restoring the borrowed cursor fail.</exception>
    /// <remarks>
    /// CMYK/YCCK requires the native codec's unprofiled conversion into RGB; profiles are not applied or inferred.
    /// Complete animation/TIFF calls reserve all decoded canvases plus scratch against Array.MaxLength. This does not bound
    /// native/process memory. Caller-supplied decoder/options compatibility remains in the separate original overload.
    /// </remarks>
    public static DecodedImage DecodeFirstFrame(Stream input, string formatName, bool validateCompleteImage,
        bool skipMetadata, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(formatName);
        ValidateInput(input, int.MaxValue, int.MaxValue, cancellationToken);
        return WithRestoredPosition(input, () =>
        {
            using var borrowed = new ImageFramePrefixStream(input, input.Position, null, true, cancellationToken);
            var info = ImageHeaderAdmission.ReadFrame(borrowed, formatName, cancellationToken);
            if (!FitsDimensions(info.Width, info.Height, int.MaxValue, int.MaxValue))
            {
                throw new NotSupportedException("Decoded image pixels exceed the managed array limit.");
            }
            borrowed.Position = 0;
            return DecodeNeutral(borrowed, formatName, validateCompleteImage, skipMetadata,
                info.Width, info.Height, cancellationToken);
        });
    }

    /// <summary>Reuses the prefix census and native compositor without invoking complete PNG normalization.</summary>
    /// <param name="source">The relative borrowed input at its first byte.</param>
    /// <param name="formatName">The forced ordinary raster format.</param>
    /// <param name="complete">Whether all frames must be validated.</param>
    /// <param name="skipMetadata">Whether optional metadata is ignored.</param>
    /// <param name="width">The already admitted root width.</param>
    /// <param name="height">The already admitted root height.</param>
    /// <param name="token">The original request lifetime.</param>
    /// <returns>The independently owned first canvas.</returns>
    private static DecodedImage DecodeNeutral(Stream source, string formatName, bool complete, bool skipMetadata,
        int width, int height, CancellationToken token)
    {
        if (formatName == "PNG")
        {
            var sequence = PngAnimationDecoder.ReadFrames(source, complete ? null : 1, skipMetadata, token);
            if (sequence.Width != width || sequence.Height != height)
            {
                throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
            }
            return new DecodedImage(width, height, sequence.Frames[0].Pixels);
        }
        var policy = new ImageFramePolicy(int.MaxValue, int.MaxValue, int.MaxValue, Array.MaxLength);
        var census = ImageFrameCensus.Read(source, policy, complete ? null : 1, token);
        if (census.Inspection.FrameCount == 0 || (complete && !census.Inspection.IsComplete))
        {
            throw new NotSupportedException(census.Inspection.Diagnostic ?? "The image has no admitted frame.");
        }
        using var prefix = complete
            ? new ImageFramePrefixStream(source, 0, null, token)
            : new ImageFramePrefixStream(census, source, 0, token);
        return NativeImageFrames.Decode(prefix, formatName, 0, complete, skipMetadata, width, height, token);
    }

    /// <summary>Copies the first decoded frame using the caller's exact decoder and existing decode options.</summary>
    /// <param name="input">Borrowed readable, seekable encoded input at its first byte; its position is restored.</param>
    /// <param name="decoder">The caller's explicit format decoder; automatic format detection is not performed.</param>
    /// <param name="options">The unchanged caller options, including metadata, frame, sizing and allocator policies.</param>
    /// <param name="cancellationToken">Cancels source reads, pixel-copy segments and publication of obsolete pixels.</param>
    /// <returns>Independent straight-alpha RGBA pixels for the decoder's first frame.</returns>
    /// <exception cref="ArgumentNullException">The input, decoder or options is null.</exception>
    /// <exception cref="NotSupportedException">The input cannot read and seek.</exception>
    /// <exception cref="ImageFormatException">The supplied decoder rejects the input.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <exception cref="AggregateException">Both image work and restoring the borrowed cursor fail.</exception>
    /// <remarks>
    ///     No identification, format census or dimension admission is added before decoding, and the supplied
    ///     options are neither cloned nor changed. All frames requested by those options are decoded before the
    ///     first frame is copied. The caller retains its existing memory policy, serializes access and keeps the
    ///     source alive and unchanged until this synchronous call returns. The decoder image and borrowed view
    ///     are disposed; the original stream remains open. Original decoder failures are rethrown unchanged when
    ///     cursor restoration succeeds. Synchronous codec computation between reads cannot be interrupted.
    /// </remarks>
    public static DecodedImage DecodeFirstFrame(Stream input, IImageDecoder decoder, DecoderOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(decoder);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead || !input.CanSeek)
            throw new NotSupportedException("Image decoding requires a readable, seekable stream.");
        return WithRestoredPosition(input, () =>
        {
            // Ordinary decoders may skip malformed declared payloads past EOF before reporting their own error.
            using var borrowed = new ImageFramePrefixStream(input, input.Position, null, true, cancellationToken);
            using var image = decoder.Decode<Rgba32>(options, borrowed);
            cancellationToken.ThrowIfCancellationRequested();
            return CopyFramePixels(image.Frames.RootFrame, cancellationToken);
        });
    }

    /// <summary>Discovers a selectable image-frame prefix without decoding pixels or retaining the input.</summary>
    /// <param name="input">Borrowed readable, seekable image at its first byte; the incoming position is restored.</param>
    /// <param name="policy">Positive per-canvas, frame-count and aggregate decoded-pixel limits.</param>
    /// <param name="cancellationToken">Cancels fixed metadata reads, skips and return of an obsolete census.</param>
    /// <returns>A complete or explicitly limited structural census; compressed pixels are not validated.</returns>
    /// <exception cref="ArgumentNullException">The input or policy is null.</exception>
    /// <exception cref="NotSupportedException">The stream cannot read or seek.</exception>
    /// <exception cref="InvalidDataException">The inspected container headers are malformed.</exception>
    /// <exception cref="EndOfStreamException">An inspected container header or payload extent is truncated.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both inspection and cursor restoration fail.</exception>
    public static ImageFrameInspection InspectFrames(Stream input, ImageFramePolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ValidateInput(input, policy.MaximumPixels, policy.MaximumEdge, cancellationToken);
        return WithRestoredPosition(input, () =>
        {
            using var borrowed = new ImageFramePrefixStream(input, input.Position, null, cancellationToken);
            return ImageFrameCensus.Read(borrowed, policy, null, cancellationToken).Inspection;
        });
    }

    /// <summary>Decodes one indexed frame by replaying only its bounded, admitted prefix.</summary>
    /// <param name="input">Borrowed readable, seekable image at its first byte; the incoming position is restored.</param>
    /// <param name="frameIndex">Zero-based selected frame within the admitted prefix.</param>
    /// <param name="policy">Limits for one canvas and the prefix, scratch canvas and returned RGBA storage.</param>
    /// <param name="cancellationToken">Cancels preflight, decoder reads, pixel copying and publication.</param>
    /// <returns>Independent straight-alpha RGBA pixels with format-defined frame compositing already applied.</returns>
    /// <exception cref="ArgumentNullException">The input or policy is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative, exceeds the frame policy or does not exist.</exception>
    /// <exception cref="NotSupportedException">The selected prefix exceeds policy or has unsupported geometry.</exception>
    /// <exception cref="InvalidDataException">Preflight and decoded frame geometry or counts disagree.</exception>
    /// <exception cref="ImageFormatException">The selected frame or one of its predecessors cannot decode.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <exception cref="AggregateException">Both decoding and cursor restoration fail.</exception>
    /// <remarks>
    ///     No decoder or encoded copy survives the call. The owner serializes callers and keeps the
    ///     borrowed bytes unchanged throughout. TIFF directory traversal is cut at the selected page using a
    ///     borrowed read view that masks its next-directory pointer; the original bytes are never modified.
    /// </remarks>
    public static DecodedImage DecodeFrame(Stream input, int frameIndex, ImageFramePolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frameIndex, policy.MaximumFrames);
        ValidateInput(input, policy.MaximumPixels, policy.MaximumEdge, cancellationToken);
        return WithRestoredPosition(input, () =>
        {
            var origin = input.Position;
            ImageFrameCensus census;
            using (var borrowed = new ImageFramePrefixStream(input, origin, null, cancellationToken))
                census = ImageFrameCensus.Read(borrowed, policy, frameIndex + 1, cancellationToken);
            var info = census.Inspection;
            if (info.FrameCount <= frameIndex)
            {
                if (!info.IsComplete) throw new NotSupportedException(info.Diagnostic);
                throw new ArgumentOutOfRangeException(nameof(frameIndex), "The requested image frame does not exist.");
            }

            using var selected = new ImageFramePrefixStream(census, input, origin, cancellationToken);
            if (census.FormatName == "PNG")
            {
                var sequence = PngAnimationDecoder.ReadFrames(selected, frameIndex + 1, true, cancellationToken);
                if (sequence.Width != info.Width || sequence.Height != info.Height || sequence.Frames.Count != frameIndex + 1)
                {
                    throw new InvalidDataException("Decoded image frames differ from the admitted prefix.");
                }
                return new DecodedImage(info.Width, info.Height, sequence.Frames[frameIndex].Pixels);
            }
            return NativeImageFrames.Decode(selected, census.FormatName!, frameIndex, false, true,
                info.Width, info.Height, cancellationToken);
        });
    }

    /// <summary>Copies a decoded frame to independently owned RGBA with bounded cancellation intervals.</summary>
    /// <param name="frame">Borrowed decoded pixels, retained by the enclosing ImageSharp image.</param>
    /// <param name="cancellationToken">Cancels pixel-copy segments and result publication.</param>
    /// <returns>Owned pixels that remain usable after both the image and encoded source close.</returns>
    private static DecodedImage CopyFramePixels(ImageFrame<Rgba32> frame, CancellationToken cancellationToken)
    {
        var pixels = new byte[checked(frame.Width * frame.Height * 4)];
        frame.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = MemoryMarshal.AsBytes(accessor.GetRowSpan(y));
                var destination = pixels.AsSpan(y * frame.Width * 4, row.Length);
                for (var offset = 0; offset < row.Length; offset += 65536)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = Math.Min(65536, row.Length - offset);
                    row.Slice(offset, count).CopyTo(destination.Slice(offset, count));
                }
            }
        });
        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(frame.Width, frame.Height, pixels);
    }

    /// <summary>Applies the same dimension policy to metadata supplied by application-specific image readers.</summary>
    /// <param name="width">The declared first-frame width.</param>
    /// <param name="height">The declared first-frame height.</param>
    /// <param name="maximumPixels">Positive inclusive pixel-count limit.</param>
    /// <param name="maximumEdge">Positive inclusive limit for either dimension.</param>
    /// <returns>False for invalid, oversized or unrepresentable dimensions; otherwise true.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A policy limit is not positive.</exception>
    public static bool FitsDimensions(int width, int height, int maximumPixels, int maximumEdge)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEdge);
        return width > 0 && height > 0 && width <= maximumEdge && height <= maximumEdge &&
               (long)width * height <= Math.Min(maximumPixels, Array.MaxLength / 4);
    }

    /// <summary>Rejects invalid policy, unavailable sources and cancellation before reading metadata.</summary>
    /// <param name="input">The borrowed stream to validate.</param>
    /// <param name="maximumPixels">The required positive pixel ceiling.</param>
    /// <param name="maximumEdge">The required positive dimension ceiling.</param>
    /// <param name="cancellationToken">The request lifetime.</param>
    private static void ValidateInput(Stream input, int maximumPixels, int maximumEdge,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEdge);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead || !input.CanSeek)
            throw new NotSupportedException("Image identification requires a readable, seekable stream.");
    }

    /// <summary>Restores a borrowed cursor even after cancellation, retaining both failures if restoration also fails.</summary>
    /// <typeparam name="T">The independent metadata or pixel result.</typeparam>
    /// <param name="input">The borrowed source whose incoming cursor is preserved.</param>
    /// <param name="read">Synchronous work that must not close or retain the source.</param>
    /// <returns>The completed result only after the incoming position has been restored.</returns>
    private static T WithRestoredPosition<T>(Stream input, Func<T> read)
    {
        var start = input.Position;
        Exception? failure = null;
        T result = default!;
        try
        {
            result = read();
        }
        catch (Exception error)
        {
            failure = error;
        }

        try
        {
            input.Position = start;
        }
        catch (Exception restoration)
        {
            failure = failure is null
                ? restoration
                : new AggregateException("Image decoding and source position restoration both failed.", failure,
                    restoration);
        }

        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        return result;
    }

    /// <summary>Chooses an allocation-group ceiling from the admitted frame rather than the caller's possibly larger limits.</summary>
    /// <param name="width">The admitted positive first-frame width.</param>
    /// <param name="height">The admitted positive first-frame height.</param>
    /// <returns>Whole MiB sufficient for the RGBA frame, at least 128 and at most the rounded managed-array ceiling.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension is not positive.</exception>
    /// <exception cref="NotSupportedException">The RGBA frame cannot fit in a managed array.</exception>
    internal static int AllocationLimitMegabytes(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixelCount = (long)width * height;
        if (pixelCount > Array.MaxLength / 4)
            throw new NotSupportedException("Decoded image pixels exceed the managed array limit.");
        const int bytesPerMebibyte = 1024 * 1024;
        return Math.Max(128, (int)((pixelCount * 4 + bytesPerMebibyte - 1) / bytesPerMebibyte));
    }

}
