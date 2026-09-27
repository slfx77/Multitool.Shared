// SPDX-License-Identifier: 0BSD
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Identifies and decodes an ordinary image's first frame under an explicit caller pixel policy.</summary>
/// <remarks>
/// Calls borrow one readable, seekable stream and restore its incoming position without closing it.
/// The owner must serialize access and keep its bytes unchanged through each call. Encoded input is not
/// copied in full. ImageSharp uses one worker, skips metadata, decodes at most one frame and retains no
/// allocator pool. Identification uses a 128 MiB allocation-group ceiling; decoding raises that ceiling
/// when needed to hold the admitted RGBA frame, rounded up to whole MiB. These are allocation-group
/// limits, not a total process-memory guarantee. The caller's pixel policy bounds each decoded frame
/// and the independent returned RGBA array. No resizing occurs. Calls are synchronous and should run
/// on the existing media worker rather than a UI thread.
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
            var info = Image.IdentifyAsync(IdentificationOptions, input, cancellationToken).GetAwaiter().GetResult();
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
            var start = input.Position;
            var info = Image.IdentifyAsync(IdentificationOptions, input, cancellationToken).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            if (!FitsDimensions(info.Width, info.Height, maximumPixels, maximumEdge))
                throw new NotSupportedException("The image dimensions exceed the image decoding policy.");

            input.Position = start;
            using var image = Image.LoadAsync<Rgba32>(DecodeOptions(info.Width, info.Height), input, cancellationToken).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Width != info.Width || image.Height != info.Height)
                throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
            var pixels = new byte[checked(image.Width * image.Height * 4)];
            image.ProcessPixelRows(accessor =>
            {
                for (var y = 0; y < accessor.Height; y++)
                {
                    var row = MemoryMarshal.AsBytes(accessor.GetRowSpan(y));
                    var destination = pixels.AsSpan(y * image.Width * 4, row.Length);
                    for (var offset = 0; offset < row.Length; offset += 65536)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var count = Math.Min(65536, row.Length - offset);
                        row.Slice(offset, count).CopyTo(destination.Slice(offset, count));
                    }
                }
            });
            cancellationToken.ThrowIfCancellationRequested();
            return new DecodedImage(image.Width, image.Height, pixels);
        });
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
        try { result = read(); }
        catch (Exception error) { failure = error; }
        try { input.Position = start; }
        catch (Exception restoration)
        {
            failure = failure is null ? restoration :
                new AggregateException("Image decoding and source position restoration both failed.", failure, restoration);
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

    /// <summary>Creates private, single-frame decoder settings without mutating the application's ImageSharp defaults.</summary>
    /// <param name="allocationLimitMegabytes">The positive, admitted allocation-group ceiling in whole MiB.</param>
    /// <returns>One-worker, metadata-free options with the supplied allocation-group ceiling and no retained pool.</returns>
    private static DecoderOptions CreateOptions(int allocationLimitMegabytes)
    {
        var configuration = Configuration.Default.Clone();
        configuration.MaxDegreeOfParallelism = 1;
        configuration.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = allocationLimitMegabytes,
            MaximumPoolSizeMegabytes = 0
        });
        return new DecoderOptions { Configuration = configuration, MaxFrames = 1, SkipMetadata = true };
    }
}
