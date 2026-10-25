// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Identifies and decodes ordinary image pixels under explicit first-frame or indexed-frame policies.</summary>
/// <remarks>
///     Calls borrow one readable, seekable stream and restore its incoming position without closing it.
///     The owner must serialize access and keep its bytes unchanged through each call. Calls read seekable
///     input directly through a cancellable borrowed view, avoiding ImageSharp's asynchronous input staging.
///     Static first-frame pixels use a private Magick.NET Q16 decoder when its conservative buffer allowance fits
///     the existing allocation ceiling. The prior decoder remains responsible for larger frames, animation/multipage
///     containers and caller-supplied options. Metadata admission and indexed selection remain unchanged.
///     ImageSharp compatibility calls use one worker, skip metadata and retain no
///     allocator pool. Identification uses a 128 MiB allocation-group ceiling; decoding raises that ceiling
///     when needed to hold the admitted RGBA frame, rounded up to whole MiB. These are allocation-group
///     limits, not a total process-memory guarantee. The caller's pixel policy bounds each decoded frame
///     and the independent returned RGBA array. No resizing occurs. Calls are synchronous and should run
///     on the existing media worker rather than a UI thread. Fits and Decode retain their tolerant single-frame
///     behavior. Indexed selection separately preflights bounded GIF, PNG/APNG, WebP and uniform classic TIFF
///     prefixes, then delegates pixel decoding and compositing to pinned ImageSharp 3.1.12. Its pixel budget
///     includes retained prefix frames, one scratch canvas and the copied result; codec working memory and
///     metadata remain additional allocations subject to the separate allocation-group ceiling.
///     Cancellation is checked at source reads, metadata steps and pixel-copy segments; synchronous codec
///     computation between source reads cannot be interrupted through the public ImageSharp API.
///     DecodeFirstFrame instead retains the caller's explicit decoder and options without adding identification,
///     dimension limits or allocator settings; its caller retains responsibility for those existing policies.
/// </remarks>
public static class ImageFrameDecoder
{
    private static readonly DecoderOptions IdentificationOptions = CreateOptions(128);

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
            var info = ImageHeaderAdmission.Read(borrowed, IdentificationOptions, cancellationToken);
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
            var info = ImageHeaderAdmission.Read(borrowed, IdentificationOptions, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!FitsDimensions(info.Width, info.Height, maximumPixels, maximumEdge))
                throw new NotSupportedException("The image dimensions exceed the image decoding policy.");

            borrowed.Position = 0;
            var allowance = (long)AllocationLimitMegabytes(info.Width, info.Height) * 1024 * 1024;
            var format = info.Format;
            // CMYK/YCCK conversion remains the original decoder's contract, not an inferred native colorspace transform.
            var colorSupported = info.StaticJpegColorSupported;
            if (colorSupported && StaticImagePixels.Fits(info.Width, info.Height, 4, borrowed.Length, allowance) &&
                StaticImagePixels.Supports(borrowed, format, cancellationToken))
                return StaticImagePixels.Decode(borrowed, format!, info.Width, info.Height, allowance, cancellationToken);

            using var image = Image.Load<Rgba32>(DecodeOptions(info.Width, info.Height), borrowed);
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Width != info.Width || image.Height != info.Height)
                throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
            return CopyFramePixels(image.Frames.RootFrame, cancellationToken);
        });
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
            return ImageFrameCensus.Read(borrowed, policy, null, IdentificationOptions, cancellationToken).Inspection;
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
                census = ImageFrameCensus.Read(borrowed, policy, frameIndex + 1, IdentificationOptions,
                    cancellationToken);
            var info = census.Inspection;
            if (info.FrameCount <= frameIndex)
            {
                if (!info.IsComplete) throw new NotSupportedException(info.Diagnostic);
                throw new ArgumentOutOfRangeException(nameof(frameIndex), "The requested image frame does not exist.");
            }

            using var selected =
                new ImageFramePrefixStream(input, origin, census.TiffNextPointerOffset, cancellationToken);
            // ImageSharp's asynchronous decoder stages custom streams even when they can seek.
            // This synchronous worker API instead reads the cancellable borrowed view directly.
            using var image = Image.Load<Rgba32>(CreateOptions(AllocationLimitMegabytes(info.Width, info.Height),
                census.DecoderFrameLimit), selected);
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Width != info.Width || image.Height != info.Height || image.Frames.Count != frameIndex + 1)
                throw new InvalidDataException("Decoded image frames differ from the admitted prefix.");
            return CopyFramePixels(image.Frames[frameIndex], cancellationToken);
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

    /// <summary>Reuses small-frame settings or prepares a larger private allocator for one admitted full-size frame.</summary>
    /// <param name="width">The admitted frame width.</param>
    /// <param name="height">The admitted frame height.</param>
    /// <returns>First-frame options whose allocation-group ceiling is sufficient for the requested RGBA frame.</returns>
    private static DecoderOptions DecodeOptions(int width, int height)
    {
        var limit = AllocationLimitMegabytes(width, height);
        return limit == 128 ? IdentificationOptions : CreateOptions(limit);
    }

    /// <summary>Creates private decoder settings without mutating the application's ImageSharp defaults.</summary>
    /// <param name="allocationLimitMegabytes">The positive, admitted allocation-group ceiling in whole MiB.</param>
    /// <param name="maximumFrames">The explicit decoder iteration limit; existing first-frame calls use one.</param>
    /// <returns>One-worker, metadata-free options with bounded iterations, allocation groups and no retained pool.</returns>
    private static DecoderOptions CreateOptions(int allocationLimitMegabytes, uint maximumFrames = 1)
    {
        var configuration = Configuration.Default.Clone();
        configuration.MaxDegreeOfParallelism = 1;
        configuration.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = allocationLimitMegabytes,
            MaximumPoolSizeMegabytes = 0
        });
        return new DecoderOptions { Configuration = configuration, MaxFrames = maximumFrames, SkipMetadata = true };
    }
}
