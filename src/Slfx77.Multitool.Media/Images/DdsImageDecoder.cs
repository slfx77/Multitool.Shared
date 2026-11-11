// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Images;

/// <summary>
///     Inspects authored DDS mip storage and decodes bounded images through shared block and packed-pixel
///     implementations.
/// </summary>
/// <remarks>
///     Supports one two-dimensional image. Signed BC5 has separate explicitly typed inspection and Float32 decoding;
///     the ordinary inspection and unsigned decode paths retain their unsigned-only format contract.
///     Cubes, volumes, arrays, other signed formats, typeless/floating-point formats,
///     BC6 and ambiguous numeric FourCC variants remain explicitly unsupported. sRGB samples are not linearized.
///     Header layout and flag tolerances follow Microsoft's DDS_HEADER, DDS_PIXELFORMAT, DDS_HEADER_DXT10 and
///     DDS programming guide. No application rendering rules, normal reconstruction or imported decoder code are included.
/// </remarks>
public static partial class DdsImageDecoder
{
    private const uint FourCcFlag = 0x4;
    private const uint RgbFlag = 0x40;
    private const uint AlphaPixelsFlag = 0x1;
    private const uint AlphaOnlyFlag = 0x2;
    private const uint LuminanceFlag = 0x20000;

    /// <summary>Validates headers and the exact level-zero extent without decoding or copying image pixels.</summary>
    /// <param name="content">The complete borrowed DDS bytes, unchanged throughout inspection; trailing levels may be present.</param>
    /// <param name="cancellationToken">Cancels before inspection, during the bounded BC1 block scan and before return.</param>
    /// <returns>Encoded metadata and BC1 visible-selector classification without retaining the borrowed bytes.</returns>
    /// <exception cref="InvalidDataException">Headers, dimensions, masks, pitch or the level-zero payload are malformed.</exception>
    /// <exception cref="NotSupportedException">The surface or sample layout is outside the explicitly supported set.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    public static DdsImageInfo Inspect(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = ReadHeader(content, content.Length);
        var level = header.Levels[0];
        var channels = header.Compression == "BC1"
            ? Bc1BlockInspector.UsesTransparency(content.Slice((int)level.EncodedOffset, (int)level.EncodedLength),
                header.Width, header.Height, cancellationToken)
                ? "RGBA"
                : "RGB"
            : header.Layout.Channels;
        cancellationToken.ThrowIfCancellationRequested();
        return new DdsImageInfo(header.Width, header.Height, header.DeclaredMipCount, header.HasMipCountFlag,
            (int)level.EncodedOffset, (int)level.EncodedLength, (int)level.RowPitch, header.Layout, channels,
            header.AlphaMode);
    }

    /// <summary>Reads metadata from header bytes without requiring or validating any image payload.</summary>
    /// <param name="content">Borrowed legacy header and, when declared, its complete DX10 extension.</param>
    /// <param name="cancellationToken">Cancels before parsing and before returning metadata.</param>
    /// <returns>Declared level-zero layout and expected extent; BC1 conservatively includes possible alpha.</returns>
    /// <exception cref="InvalidDataException">The header is malformed or its level-zero extent exceeds metadata limits.</exception>
    /// <exception cref="NotSupportedException">The surface or format requires an explicit adapter.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    /// <remarks>
    ///     This method does not establish that image bytes exist. Use Inspect, Decode or InspectMipChain
    ///     when payload admission is required. EncodedLength and RowPitch must fit the image metadata's integer fields.
    /// </remarks>
    public static DdsImageInfo InspectHeader(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = ReadHeader(content, null);
        var level = header.Levels[0];
        if (level.EncodedLength > int.MaxValue || level.RowPitch > int.MaxValue)
            throw new InvalidDataException("The DDS level-zero extent exceeds supported metadata limits.");
        cancellationToken.ThrowIfCancellationRequested();
        return new DdsImageInfo(header.Width, header.Height, header.DeclaredMipCount, header.HasMipCountFlag,
            (int)level.EncodedOffset, (int)level.EncodedLength, (int)level.RowPitch, header.Layout,
            header.Compression == "BC1" ? "RGBA" : header.Layout.Channels, header.AlphaMode);
    }

    /// <summary>Reads at most 148 header bytes and validates every declared mip extent without buffering image payloads.</summary>
    /// <param name="input">Borrowed readable, seekable source positioned at the DDS magic; its position is restored.</param>
    /// <param name="cancellationToken">Cancels before and after source reads, per level and before publication.</param>
    /// <returns>Immutable level descriptions with offsets relative to the incoming DDS start and no retained source owner.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     Headers, dimensions, masks or any declared level extent are invalid or
    ///     truncated.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The stream cannot be read and sought, the surface/layout is unsupported,
    ///     or a padded multi-level packed layout does not establish lower-level row alignment.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller canceled inspection.</exception>
    /// <exception cref="IOException">The source reports a read, length or positioning failure.</exception>
    /// <remarks>
    ///     A zero count establishes only level zero; a valid nonzero count is honored even without DDSD_MIPMAPCOUNT.
    ///     Extra trailing bytes never generate additional levels. Two-dimensional widths or heights of one remain one when
    ///     halving. Packed multi-level rows must be tight; single-level sources retain explicit row padding. BC extents use
    ///     complete blocks at partial edges. Metadata inspection does not scan BC1 selectors or claim measured alpha usage.
    /// </remarks>
    public static DdsMipChainInfo InspectMipChain(Stream input, CancellationToken cancellationToken = default)
    {
        return InspectMipChainCore(input, false, cancellationToken);
    }

    /// <summary>Shares the same complete extent validation with the explicit signed-BC5 inspection route.</summary>
    /// <param name="input">Borrowed seekable source, restored before return or failure.</param>
    /// <param name="allowBc5Snorm">Whether the signed-only caller also admits the two explicit BC5 SNORM identities.</param>
    /// <param name="cancellationToken">Cancels header reads and each declared level.</param>
    /// <returns>Validated source extents without retaining or reading image payloads.</returns>
    private static DdsMipChainInfo InspectMipChainCore(Stream input, bool allowBc5Snorm,
        CancellationToken cancellationToken)
    {
        var start = RequireStream(input, cancellationToken);
        try
        {
            var available = input.Length - start;
            var header = ReadStreamHeader(input, available, cancellationToken, allowBc5Snorm);
            var count = (int)Math.Max(1u, header.DeclaredMipCount);
            var first = header.Levels[0];
            if (count > 1 && header.Layout.BlockBytes == 0 &&
                first.RowPitch != (long)first.Width * (header.BitsPerPixel / 8))
                throw new NotSupportedException(
                    "A padded DDS mip chain requires an explicit lower-level row alignment adapter.");

            var levels = new DdsMipLevelInfo[count];
            levels[0] = first;
            var width = first.Width;
            var height = first.Height;
            var offset = first.EncodedOffset + first.EncodedLength;
            for (var level = 1; level < count; level++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
                var pitch = header.Layout.BlockBytes == 0
                    ? (long)width * (header.BitsPerPixel / 8)
                    : ((long)width + 3) / 4 * header.Layout.BlockBytes;
                var rows = header.Layout.BlockBytes == 0 ? height : ((long)height + 3) / 4;
                var length = pitch * rows; // Lower dimensions cannot exceed the already admitted level-zero extent.
                if (offset > available || length > available - offset)
                    throw new InvalidDataException("An authored DDS mip level extends beyond the borrowed source.");
                levels[level] = new DdsMipLevelInfo(level, width, height, pitch, offset, length);
                offset += length;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new DdsMipChainInfo(header.DeclaredMipCount, header.HasMipCountFlag, header.Layout, header.AlphaMode,
                levels);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Decodes one authored level with bounded encoded tiles and skips every unrelated mip payload.</summary>
    /// <param name="input">
    ///     Borrowed readable, seekable source positioned at the DDS magic; it remains open and its position is
    ///     restored.
    /// </param>
    /// <param name="level">Zero-based index in the completely admitted authored chain.</param>
    /// <param name="maximumDecodedBytes">
    ///     Positive inclusive budget for the selected level's RGBA8 output, defaulting to 512
    ///     MiB.
    /// </param>
    /// <param name="cancellationToken">Cancels header admission, bounded reads, decoding, copying and publication.</param>
    /// <returns>An independently owned top-left-origin RGBA8 image; no generated mip or partial result is returned.</returns>
    /// <exception cref="ArgumentNullException">The borrowed source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is negative or absent, or the decoded budget is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     Headers or extents are invalid, input is truncated, or the selected decoded
    ///     image exceeds its budget or array limit.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     Stream access, DDS layout, ambiguous lower-row alignment, wide components or
    ///     alpha interpretation are unsupported.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller canceled; the source is still restored and left open.</exception>
    /// <exception cref="IOException">The source reports a read, length or positioning failure.</exception>
    /// <remarks>
    ///     Only the selected RGBA output scales with image area. Temporary live storage is one encoded tile of
    ///     at most 16 KiB and one decoded tile of at most 64 KiB, plus bounded chain metadata. Padding and other levels are
    ///     sought over. Packed fields retain the existing nearest-integer byte normalization; source-specific floor scaling
    ///     remains an adapter responsibility. Source data must remain unchanged for the duration of the borrowed operation.
    /// </remarks>
    public static DecodedImage DecodeLevel(Stream input, int level, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = RequireStream(input, cancellationToken);
        try
        {
            var chain = InspectMipChain(input, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, chain.Levels.Count);
            return DecodeSelected(input, start, chain, chain.Levels[level], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Decodes level zero with bounded reads without requiring complete lower mip payloads.</summary>
    /// <param name="input">Borrowed readable, seekable source at DDS magic; it stays open and its position is restored.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive RGBA8 output budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels header reads, tile work and publication.</param>
    /// <returns>Owned raw RGBA8 samples without color-space conversion or alpha rewriting.</returns>
    /// <exception cref="ArgumentNullException">The borrowed stream is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">The header or top payload is malformed or the decoded image exceeds its budget.</exception>
    /// <exception cref="NotSupportedException">
    ///     Stream access, surface, format, component precision or alpha interpretation is
    ///     unsupported.
    /// </exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled without returning a partial image.</exception>
    /// <exception cref="IOException">The source reports a read, length or positioning failure.</exception>
    /// <remarks>
    ///     Uses the same 16 KiB encoded and 64 KiB decoded tile limits as DecodeLevel. It validates declared
    ///     header fields, but does not require lower payloads to exist and never reads them.
    /// </remarks>
    public static DecodedImage Decode(Stream input, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = RequireStream(input, cancellationToken);
        try
        {
            var header = ReadStreamHeader(input, input.Length - start, cancellationToken);
            return DecodeSelected(input, start, header, header.Levels[0], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Copies level-zero DXGI R16G16B16A16_UNORM samples into owned tight RGBA16 storage.</summary>
    /// <param name="content">Borrowed DDS bytes containing level zero; declared lower payloads need not be present.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive output allocation budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels admission, allocation, each copy of at most 16 KiB and publication.</param>
    /// <returns>Owned top-left-origin RGBA16 little-endian samples with every stored channel bit retained.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">The top extent is malformed or exceeds the decoded budget or array limit.</exception>
    /// <exception cref="NotSupportedException">The layout is not DXGI R16G16B16A16_UNORM, or alpha is premultiplied or custom.</exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled without returning a partial image.</exception>
    /// <remarks>
    ///     Row padding is skipped. Unknown, straight and opaque alpha declarations retain the exact stored alpha;
    ///     hidden RGB is preserved without association, color conversion or normalization through floating-point values.
    /// </remarks>
    public static Rgba16Image DecodeRgba16(ReadOnlySpan<byte> content, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var header = ReadHeader(content, content.Length);
        var selected = header.Levels[0];
        var rgba = AllocateRgba16(header, selected, maximumDecodedBytes, cancellationToken);
        var rowBytes = selected.Width * 8;
        for (var y = 0; y < selected.Height; y++)
        {
            var source = content.Slice((int)(selected.EncodedOffset + y * selected.RowPitch), rowBytes);
            var destination = rgba.AsSpan(y * rowBytes, rowBytes);
            while (!source.IsEmpty)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(source.Length, 16 * 1024);
                source[..count].CopyTo(destination);
                source = source[count..];
                destination = destination[count..];
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Rgba16Image(selected.Width, selected.Height, rgba);
    }

    /// <summary>Reads level-zero DXGI R16G16B16A16_UNORM samples without requiring declared lower payloads.</summary>
    /// <param name="input">Borrowed readable, seekable stream at DDS magic; it remains open and its position is restored.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive RGBA16 output allocation budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels header and sample reads, allocation admission and publication.</param>
    /// <returns>Owned tight RGBA16 little-endian samples, including unchanged stored alpha and hidden RGB.</returns>
    /// <exception cref="ArgumentNullException">The borrowed stream is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">The top extent is malformed or exceeds the decoded budget or array limit.</exception>
    /// <exception cref="NotSupportedException">Stream access, surface, format or alpha interpretation is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; the source stays open with its cursor restored.</exception>
    /// <exception cref="IOException">The source reports a read, length or positioning failure.</exception>
    /// <remarks>
    ///     Each read is at most 16 KiB, directly into the owned output. Padding and lower levels are sought over;
    ///     no encoded payload buffer, channel conversion or floating-point normalization is used.
    /// </remarks>
    public static Rgba16Image DecodeRgba16(Stream input, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = RequireStream(input, cancellationToken);
        try
        {
            var header = ReadStreamHeader(input, input.Length - start, cancellationToken);
            return DecodeRgba16Selected(input, start, header, header.Levels[0], maximumDecodedBytes, cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Reads one authored DXGI R16G16B16A16_UNORM level while skipping every unrelated payload.</summary>
    /// <param name="input">Borrowed readable, seekable stream at DDS magic; it remains open and its position is restored.</param>
    /// <param name="level">Zero-based index in the completely admitted authored chain.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive selected-level RGBA16 output budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels extent admission, reads of at most 16 KiB, allocation and publication.</param>
    /// <returns>Owned tight RGBA16 little-endian samples without synthesizing missing levels or rewriting stored channels.</returns>
    /// <exception cref="ArgumentNullException">The borrowed source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is negative or absent, or the decoded budget is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     A declared extent is malformed or the selected output exceeds its budget or
    ///     array limit.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     Stream access, layout, lower-row alignment or alpha interpretation is
    ///     unsupported.
    /// </exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; the source stays open with its cursor restored.</exception>
    /// <exception cref="IOException">The source reports a read, length or positioning failure.</exception>
    /// <remarks>
    ///     All declared levels must exist, but only the selected level is read. An authored chain may stop before
    ///     the smallest possible level. Packed multi-level rows must be tight because the header cannot establish tail
    ///     alignment.
    /// </remarks>
    public static Rgba16Image DecodeRgba16Level(Stream input, int level, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var start = RequireStream(input, cancellationToken);
        try
        {
            var chain = InspectMipChain(input, cancellationToken);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(level, chain.Levels.Count);
            return DecodeRgba16Selected(input, start, chain, chain.Levels[level], maximumDecodedBytes,
                cancellationToken);
        }
        finally
        {
            input.Position = start;
        }
    }

    /// <summary>Reads only tight sample rows of one admitted wide level directly into independently owned storage.</summary>
    /// <param name="input">Borrowed unchanged source; the enclosing operation restores its position.</param>
    /// <param name="start">Absolute position of the DDS magic.</param>
    /// <param name="chain">Validated storage and alpha declarations.</param>
    /// <param name="selected">The admitted level whose samples are copied.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels allocation, bounded reads and publication.</param>
    /// <returns>Owned RGBA16 little-endian pixels with row padding removed.</returns>
    private static Rgba16Image DecodeRgba16Selected(Stream input, long start, DdsMipChainInfo chain,
        DdsMipLevelInfo selected, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        var rgba = AllocateRgba16(chain, selected, maximumDecodedBytes, cancellationToken);
        var rowBytes = selected.Width * 8;
        for (var y = 0; y < selected.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            input.Position = start + selected.EncodedOffset + y * selected.RowPitch;
            ReadExactly(input, rgba.AsSpan(y * rowBytes, rowBytes), cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new Rgba16Image(selected.Width, selected.Height, rgba);
    }

    /// <summary>Admits exact UNORM channel interpretation and the entire output size before allocating sample storage.</summary>
    /// <param name="chain">The validated storage and alpha descriptors.</param>
    /// <param name="selected">Positive admitted image dimensions.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive allocation budget.</param>
    /// <param name="cancellationToken">Cancels immediately before allocation.</param>
    /// <returns>New tight eight-byte-per-pixel storage without any source ownership.</returns>
    /// <exception cref="NotSupportedException">The format or alpha meaning cannot be represented by this raw UNORM path.</exception>
    /// <exception cref="InvalidDataException">The output exceeds its budget or managed array limit.</exception>
    private static byte[] AllocateRgba16(DdsMipChainInfo chain, DdsMipLevelInfo selected,
        long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        if (chain.FormatId != DdsImageFormatIds.Rgba16Unorm ||
            chain.AlphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
            throw new NotSupportedException(
                "RGBA16 decoding requires DXGI R16G16B16A16_UNORM with unknown, straight or opaque alpha.");
        var pixels = (long)selected.Width * selected.Height;
        if (pixels > Array.MaxLength / 8 || pixels > maximumDecodedBytes / 8)
            throw new InvalidDataException(
                "The selected DDS level exceeds its decoded-pixel budget or managed array limit.");
        cancellationToken.ThrowIfCancellationRequested();
        return new byte[(int)(pixels * 8)];
    }

    /// <summary>Reads only the declared header extension and admits the top extent against the source length.</summary>
    /// <param name="input">Borrowed stream currently at DDS magic, advanced past the header.</param>
    /// <param name="available">Source extent relative to DDS magic, including the header.</param>
    /// <param name="cancellationToken">Cancels every bounded read.</param>
    /// <param name="allowBc5Snorm">Explicit opt-in to signed BC5 header metadata; unsigned callers leave it false.</param>
    /// <returns>Parsed top-level layout without reading pixel data or lower levels.</returns>
    private static DdsMipChainInfo ReadStreamHeader(Stream input, long available, CancellationToken cancellationToken,
        bool allowBc5Snorm = false)
    {
        Span<byte> bytes = stackalloc byte[148];
        ReadExactly(input, bytes[..128], cancellationToken);
        var headerLength = 128;
        if ((Read(bytes, 80) & FourCcFlag) != 0 && Read(bytes, 84) == 0x30315844)
        {
            ReadExactly(input, bytes[128..], cancellationToken);
            headerLength = 148;
        }

        return ReadHeader(bytes[..headerLength], available, allowBc5Snorm);
    }

    /// <summary>Decodes an already admitted extent using bounded tiles shared by top-only and selected-mip operations.</summary>
    /// <param name="input">Borrowed unchanged source, repositioned per tile; the caller restores its position.</param>
    /// <param name="start">Absolute position of the source's DDS magic.</param>
    /// <param name="chain">Admitted layout and source alpha interpretation.</param>
    /// <param name="selected">The single validated extent to decode.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels allocation admission, reads, tile work and publication.</param>
    /// <returns>Owned RGBA8 pixels without borrowing source storage.</returns>
    private static DecodedImage DecodeSelected(Stream input, long start, DdsMipChainInfo chain,
        DdsMipLevelInfo selected, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        RequireRgba8(chain.Layout, chain.AlphaMode);
        var pixels = (long)selected.Width * selected.Height;
        if (pixels > Array.MaxLength / 4 || pixels > maximumDecodedBytes / 4)
            throw new InvalidDataException(
                "The selected DDS level exceeds its decoded-pixel budget or managed array limit.");
        cancellationToken.ThrowIfCancellationRequested();
        var rgba = new byte[(int)(pixels * 4)];
        var encoded = new byte[(int)Math.Min(selected.RowPitch, 16 * 1024)];
        var blockBytes = chain.Layout.BlockBytes;
        var rowStep = blockBytes == 0 ? 1 : 4;
        for (var y = 0; y < selected.Height; y += rowStep)
        {
            var tileHeight = Math.Min(rowStep, selected.Height - y);
            for (var x = 0; x < selected.Width;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var tileWidth = Math.Min(4096, selected.Width - x);
                var encodedLength = blockBytes == 0
                    ? tileWidth * (chain.BitsPerPixel / 8)
                    : (tileWidth + 3) / 4 * blockBytes;
                var columnOffset = blockBytes == 0 ? (long)x * (chain.BitsPerPixel / 8) : (long)(x / 4) * blockBytes;
                input.Position = start + selected.EncodedOffset + y / rowStep * selected.RowPitch + columnOffset;
                ReadExactly(input, encoded.AsSpan(0, encodedLength), cancellationToken);
                var tile = DecodePixels(encoded.AsSpan(0, encodedLength), tileWidth, tileHeight,
                    encodedLength, chain.Layout, 64 * 1024, cancellationToken);
                for (var row = 0; row < tileHeight; row++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    tile.Pixels.Span.Slice(row * tileWidth * 4, tileWidth * 4)
                        .CopyTo(rgba.AsSpan(((y + row) * selected.Width + x) * 4));
                }

                x += tileWidth;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(selected.Width, selected.Height, rgba);
    }

    /// <summary>Checks borrowed stream access and returns an initial position inside its available extent.</summary>
    /// <param name="input">The caller-owned DDS source.</param>
    /// <param name="cancellationToken">Cancels before source property access.</param>
    /// <returns>The incoming source position to restore in the enclosing operation.</returns>
    private static long RequireStream(Stream input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        cancellationToken.ThrowIfCancellationRequested();
        if (!input.CanRead || !input.CanSeek)
            throw new NotSupportedException("DDS mip inspection and decoding require a readable, seekable stream.");
        var start = input.Position;
        if (start < 0 || start > input.Length)
            throw new InvalidDataException("The DDS start is outside its borrowed stream.");
        return start;
    }

    /// <summary>Fills bounded caller storage while honoring short reads and cancellation immediately after a read.</summary>
    /// <param name="input">The borrowed source, advanced only by bytes actually read.</param>
    /// <param name="destination">Header or encoded tile storage to fill.</param>
    /// <param name="cancellationToken">Cancels before and after every source read.</param>
    private static void ReadExactly(Stream input, Span<byte> destination, CancellationToken cancellationToken)
    {
        while (!destination.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = input.Read(destination[..Math.Min(destination.Length, 16 * 1024)]);
            cancellationToken.ThrowIfCancellationRequested();
            if (read == 0) throw new InvalidDataException("The borrowed DDS source ended before its admitted extent.");
            destination = destination[read..];
        }
    }

    /// <summary>Rejects unsupported alpha meanings and component narrowing before a decoded image is allocated.</summary>
    /// <param name="layout">The header's validated storage descriptor.</param>
    /// <param name="alphaMode">The source alpha interpretation, independent of stored channel values.</param>
    private static void RequireRgba8(DdsPixelLayout layout, SceneAlphaMeaning alphaMode)
    {
        if (alphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
            throw new NotSupportedException(
                "DDS premultiplied or custom alpha requires explicit interpretation before RGBA decoding.");
        if (layout.BitsPerPixel > 32 || BitOperations.PopCount(layout.RedMask) > 8 ||
            BitOperations.PopCount(layout.GreenMask) > 8 ||
            BitOperations.PopCount(layout.BlueMask) > 8 || BitOperations.PopCount(layout.AlphaMask) > 8)
            throw new NotSupportedException(
                "DDS components wider than eight bits require a higher-precision output contract.");
    }

    /// <summary>Reads the container header and validates level zero without reading or classifying pixel content.</summary>
    /// <param name="content">At least the legacy header and any declared DX10 header.</param>
    /// <param name="available">Source bytes remaining from DDS magic, including its header; null inspects declarations only.</param>
    /// <param name="allowBc5Snorm">Explicit opt-in to BC5S/DXGI84 metadata for the signed decoder.</param>
    /// <returns>A private header description containing only level zero; chain inspection admits lower levels separately.</returns>
    /// <exception cref="InvalidDataException">Header fields or level-zero storage are malformed or truncated.</exception>
    /// <exception cref="NotSupportedException">The surface or storage interpretation requires an explicit adapter.</exception>
    private static DdsMipChainInfo ReadHeader(ReadOnlySpan<byte> content, long? available, bool allowBc5Snorm = false)
    {
        if (content.Length < 128 || !content[..4].SequenceEqual("DDS "u8) || Read(content, 4) != 124 ||
            Read(content, 76) != 32)
            throw new InvalidDataException("DDS magic, header length or pixel-format length is invalid.");
        var width = Dimension(Read(content, 16));
        var height = Dimension(Read(content, 12));
        var flags = Read(content, 8);
        var caps2 = Read(content, 112);
        if ((caps2 & 0x20FE00) != 0 || (flags & 0x800000) != 0 || Read(content, 24) > 1)
            throw new NotSupportedException("DDS cubes and volumes require an explicit surface adapter.");
        var mipCount = Read(content, 28);
        if (mipCount > 1 + BitOperations.Log2((uint)Math.Max(width, height)))
            throw new InvalidDataException("DDS mip count exceeds the image's possible level count.");
        var pixelFlags = Read(content, 80);
        var offset = 128;
        var alphaMode = SceneAlphaMeaning.Unknown;
        DdsPixelLayout layout;
        if ((pixelFlags & FourCcFlag) != 0)
        {
            var code = Read(content, 84);
            if (code == 0x30315844) // DX10
            {
                if (content.Length < 148) throw new InvalidDataException("The DDS DX10 header is truncated.");
                if (Read(content, 132) != 3 || (Read(content, 136) & 0x4) != 0 || Read(content, 140) > 1)
                    throw new NotSupportedException("DDS DX10 decoding requires one two-dimensional, non-cube image.");
                if (Read(content, 140) == 0) throw new InvalidDataException("A DDS DX10 array size cannot be zero.");
                var alpha = Read(content, 144);
                if ((alpha & ~7u) != 0 || (alpha & 7) > 4)
                    throw new NotSupportedException("DDS DX10 alpha metadata contains unsupported reserved values.");
                alphaMode = (alpha & 7) switch
                {
                    1 => SceneAlphaMeaning.Straight,
                    2 => SceneAlphaMeaning.Premultiplied,
                    3 => SceneAlphaMeaning.Opaque,
                    4 => SceneAlphaMeaning.Auxiliary,
                    _ => SceneAlphaMeaning.Unknown
                };
                var format = Read(content, 128);
                layout = allowBc5Snorm && format == 84
                    ? Block(DdsImageFormatIds.Bc5Snorm, "BC5", 16, "RG")
                    : DxgiLayout(format);
                offset = 148;
            }
            else layout = allowBc5Snorm && code == 0x53354342
                ? Block(DdsImageFormatIds.Bc5S, "BC5", 16, "RG")
                : LegacyBlocks(code);
        }
        else layout = LegacyMasks(content, pixelFlags);

        var tightPitch = layout.BlockBytes == 0
            ? (long)width * (layout.BitsPerPixel / 8)
            : ((long)width + 3) / 4 * layout.BlockBytes;
        // Compressed linear-size declarations are frequently unreliable. Block layout defines their actual pitch.
        // For packed data, honor a nonzero explicitly flagged pitch and validate it before consuming row padding.
        var pitch = layout.BlockBytes == 0 && (flags & 0x8) != 0 && Read(content, 20) != 0
            ? Read(content, 20)
            : tightPitch;
        var rows = layout.BlockBytes == 0 ? height : ((long)height + 3) / 4;
        if (pitch < tightPitch || pitch > long.MaxValue / rows)
            throw new InvalidDataException("DDS pitch is smaller than its pixel row or exceeds supported limits.");
        var length = pitch * rows;
        if (available is { } extent && (offset > extent || length > extent - offset))
            throw new InvalidDataException("The DDS level-zero payload is truncated or exceeds supported limits.");
        return new DdsMipChainInfo(mipCount, (flags & 0x20000) != 0, layout, alphaMode,
            [new DdsMipLevelInfo(0, width, height, pitch, offset, length)]);
    }

    /// <summary>Decodes only the admitted level zero into a new bounded RGBA8 buffer, leaving all source bytes unchanged.</summary>
    /// <param name="content">Borrowed DDS bytes containing a complete level zero; later mip levels are not decoded.</param>
    /// <param name="maximumDecodedBytes">The positive inclusive decoded allocation limit, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels inspection, allocation admission and bounded decoder work.</param>
    /// <returns>Top-left-origin RGBA8 samples without sRGB conversion, alpha rewriting or game-specific reconstruction.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     Input is malformed or its decoded image exceeds the budget or managed array
    ///     limit.
    /// </exception>
    /// <exception cref="NotSupportedException">
    ///     The layout, a component wider than eight bits, premultiplied alpha or custom
    ///     fourth-channel interpretation needs explicit lowering.
    /// </exception>
    /// <exception cref="OperationCanceledException">Decoding was canceled; no partial image is returned.</exception>
    /// <remarks>
    ///     DX10 opaque metadata is retained by inspection but does not overwrite stored alpha samples.
    ///     Legacy/unknown alpha uses the conventional straight interpretation. Luminance is copied to RGB; missing color
    ///     channels become zero and absent alpha becomes 255. UINT8 retains exact integer bytes rather than normalizing a
    ///     wider domain.
    ///     Packed fields below eight bits are expanded using nearest-integer normalization; fields above eight bits are
    ///     rejected
    ///     until a higher-precision output contract can retain them.
    /// </remarks>
    public static DecodedImage Decode(ReadOnlySpan<byte> content, long maximumDecodedBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDecodedBytes);
        var info = Inspect(content, cancellationToken);
        RequireRgba8(info.Layout, info.AlphaMode);
        var pixels = content.Slice(info.EncodedOffset, info.EncodedLength);
        return DecodePixels(pixels, info.Width, info.Height, info.RowPitch, info.Layout, maximumDecodedBytes,
            cancellationToken);
    }

    /// <summary>Dispatches one complete admitted image or bounded tile to the existing sample decoder.</summary>
    /// <param name="pixels">Exactly the selected image or tile's encoded bytes.</param>
    /// <param name="width">Positive visible width.</param>
    /// <param name="height">Positive visible height.</param>
    /// <param name="rowPitch">Encoded packed row width; block decoders derive their complete block rows.</param>
    /// <param name="layout">Previously admitted source masks or compressed storage.</param>
    /// <param name="maximumDecodedBytes">Inclusive output allocation budget.</param>
    /// <param name="cancellationToken">Cancels decoder work without returning partial pixels.</param>
    /// <returns>Independently owned straight RGBA8 pixels.</returns>
    private static DecodedImage DecodePixels(ReadOnlySpan<byte> pixels, int width, int height, int rowPitch,
        DdsPixelLayout layout, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        return layout.Compression switch
        {
            "BC1" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc1PunchThroughAlpha, maximumDecodedBytes,
                cancellationToken),
            "BC2" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc2, maximumDecodedBytes, cancellationToken),
            "BC3" => S3tcDecoder.Decode(pixels, width, height, S3tcFormat.Bc3, maximumDecodedBytes, cancellationToken),
            "BC4" => Bc4Bc5Decoder.Decode(pixels, width, height, Bc4Bc5Format.Bc4Unorm, maximumDecodedBytes,
                cancellationToken),
            "BC5" => Bc4Bc5Decoder.Decode(pixels, width, height, Bc4Bc5Format.Bc5Unorm, maximumDecodedBytes,
                cancellationToken),
            "BC7" => Bc7Decoder.Decode(pixels, width, height, maximumDecodedBytes, cancellationToken),
            _ => DecodePacked(pixels, width, height, rowPitch, layout, maximumDecodedBytes, cancellationToken)
        };
    }

    /// <summary>Maps admitted masks to the existing packed decoder, duplicating luminance only in output channel routing.</summary>
    /// <param name="pixels">The exact encoded image or tile, including its row padding.</param>
    /// <param name="width">The positive visible width.</param>
    /// <param name="height">The positive visible height.</param>
    /// <param name="rowPitch">The encoded row extent.</param>
    /// <param name="layout">Validated contiguous masks with at most eight bits per component.</param>
    /// <param name="maximumDecodedBytes">The inclusive RGBA output limit.</param>
    /// <param name="cancellationToken">Cancels the existing row and pixel decoder.</param>
    /// <returns>Owned straight RGBA pixels with the established nearest-integer normalization.</returns>
    private static DecodedImage DecodePacked(ReadOnlySpan<byte> pixels, int width, int height, int rowPitch,
        DdsPixelLayout layout, long maximumDecodedBytes, CancellationToken cancellationToken)
    {
        Span<uint> masks =
        [
            layout.RedMask, layout.Luminance ? layout.RedMask : layout.GreenMask,
            layout.Luminance ? layout.RedMask : layout.BlueMask, layout.AlphaMask
        ];
        Span<int> shifts = stackalloc int[4];
        Span<int> bits = stackalloc int[4];
        for (var index = 0; index < masks.Length; index++)
        {
            shifts[index] = masks[index] == 0 ? 0 : BitOperations.TrailingZeroCount(masks[index]);
            bits[index] = BitOperations.PopCount(masks[index]);
        }

        return PackedPixelDecoder.Decode(pixels, width, height, rowPitch, layout.BitsPerPixel / 8,
            shifts, bits, maximumDecodedBytes, cancellationToken);
    }

    /// <summary>Validates the legacy pixel family and contiguous non-overlapping masks before interpreting storage.</summary>
    private static DdsPixelLayout LegacyMasks(ReadOnlySpan<byte> content, uint flags)
    {
        if ((flags & ~(RgbFlag | LuminanceFlag | AlphaOnlyFlag | AlphaPixelsFlag)) != 0)
            throw new NotSupportedException(
                "DDS palette, YUV, signed or other legacy pixel flags require an explicit adapter.");
        var kind = flags & (RgbFlag | LuminanceFlag | AlphaOnlyFlag);
        if (kind is not (RgbFlag or LuminanceFlag or AlphaOnlyFlag))
            throw new NotSupportedException(
                "DDS pixels must declare exactly one supported RGB, luminance or alpha family.");
        var bits = Read(content, 88);
        if (bits is not (8 or 16 or 24 or 32))
            throw new NotSupportedException("Legacy DDS packed pixels require 8, 16, 24 or 32 bits.");
        var red = Read(content, 92);
        var green = Read(content, 96);
        var blue = Read(content, 100);
        var alpha = Read(content, 104);
        var hasAlpha = (flags & (AlphaPixelsFlag | AlphaOnlyFlag)) != 0;
        if (hasAlpha != (alpha != 0))
            throw new InvalidDataException("DDS alpha flags and the alpha mask disagree.");
        if ((kind == RgbFlag && (red == 0 || green == 0 || blue == 0)) ||
            (kind == LuminanceFlag && (red == 0 || green != 0 || blue != 0)) ||
            (kind == AlphaOnlyFlag && (red != 0 || green != 0 || blue != 0)))
            throw new InvalidDataException("DDS component masks do not match their declared pixel family.");
        ValidateMasks((int)bits, red, green, blue, alpha);
        return new DdsPixelLayout(kind == RgbFlag
                ? DdsImageFormatIds.RgbMasks
                : kind == LuminanceFlag
                    ? DdsImageFormatIds.LuminanceMasks
                    : DdsImageFormatIds.AlphaMask,
            (int)bits, kind == RgbFlag
                ? hasAlpha ? "RGBA" : "RGB"
                : kind == LuminanceFlag
                    ? hasAlpha ? "LA" : "L"
                    : "A", "none", 0, red, green, blue, alpha, kind == LuminanceFlag);
    }

    /// <summary>Checks mask range, contiguity and disjoint storage without allocating a channel table.</summary>
    private static void ValidateMasks(int bits, uint red, uint green, uint blue, uint alpha)
    {
        var valid = bits == 32 ? uint.MaxValue : (1u << bits) - 1;
        Span<uint> masks = [red, green, blue, alpha];
        uint used = 0;
        foreach (var mask in masks)
        {
            if (mask == 0) continue;
            var shifted = mask >> BitOperations.TrailingZeroCount(mask);
            if ((mask & ~valid) != 0 || (mask & used) != 0 || (shifted & ((ulong)shifted + 1)) != 0)
                throw new InvalidDataException(
                    "DDS component masks must be contiguous, disjoint and within the stored pixel.");
            used |= mask;
        }
    }

    /// <summary>Recognizes only unambiguous unsigned legacy FourCC layouts.</summary>
    private static DdsPixelLayout LegacyBlocks(uint code)
    {
        return code switch
        {
            0x31545844 => Block(DdsImageFormatIds.Dxt1, "BC1", 8, "RGB"),
            0x33545844 => Block(DdsImageFormatIds.Dxt3, "BC2", 16, "RGBA"),
            0x35545844 => Block(DdsImageFormatIds.Dxt5, "BC3", 16, "RGBA"),
            0x31495441 => Block(DdsImageFormatIds.Ati1, "BC4", 8, "R"),
            0x32495441 => Block(DdsImageFormatIds.Ati2, "BC5", 16, "RG"),
            0x55344342 => Block(DdsImageFormatIds.Bc4U, "BC4", 8, "R"),
            0x55354342 => Block(DdsImageFormatIds.Bc5U, "BC5", 16, "RG"),
            _ => throw new NotSupportedException("This DDS FourCC is not a supported unsigned block layout.")
        };
    }

    /// <summary>
    ///     Maps documented DXGI values without treating typeless, SNORM, floating-point or signed integer storage as
    ///     UNORM.
    /// </summary>
    private static DdsPixelLayout DxgiLayout(uint format)
    {
        return format switch
        {
            11 => new DdsPixelLayout(DdsImageFormatIds.Rgba16Unorm, 64, "RGBA", "none", 0),
            28 => Packed(DdsImageFormatIds.Rgba8Unorm, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000),
            29 => Packed(DdsImageFormatIds.Rgba8Srgb, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000, true),
            30 => Packed(DdsImageFormatIds.Rgba8Uint, 32, "RGBA", 0xFF, 0xFF00, 0xFF0000, 0xFF000000),
            49 => Packed(DdsImageFormatIds.Rg8Unorm, 16, "RG", 0xFF, 0xFF00),
            50 => Packed(DdsImageFormatIds.Rg8Uint, 16, "RG", 0xFF, 0xFF00),
            61 => Packed(DdsImageFormatIds.R8Unorm, 8, "R", 0xFF),
            62 => Packed(DdsImageFormatIds.R8Uint, 8, "R", 0xFF),
            65 => Packed(DdsImageFormatIds.A8Unorm, 8, "A", alpha: 0xFF),
            71 => Block(DdsImageFormatIds.Bc1Unorm, "BC1", 8, "RGB"),
            72 => Block(DdsImageFormatIds.Bc1Srgb, "BC1", 8, "RGB", true),
            74 => Block(DdsImageFormatIds.Bc2Unorm, "BC2", 16, "RGBA"),
            75 => Block(DdsImageFormatIds.Bc2Srgb, "BC2", 16, "RGBA", true),
            77 => Block(DdsImageFormatIds.Bc3Unorm, "BC3", 16, "RGBA"),
            78 => Block(DdsImageFormatIds.Bc3Srgb, "BC3", 16, "RGBA", true),
            80 => Block(DdsImageFormatIds.Bc4Unorm, "BC4", 8, "R"),
            83 => Block(DdsImageFormatIds.Bc5Unorm, "BC5", 16, "RG"),
            85 => Packed(DdsImageFormatIds.Bgr565Unorm, 16, "RGB", 0xF800, 0x7E0, 0x1F),
            86 => Packed(DdsImageFormatIds.Bgra5551Unorm, 16, "RGBA", 0x7C00, 0x3E0, 0x1F, 0x8000),
            87 => Packed(DdsImageFormatIds.Bgra8Unorm, 32, "RGBA", 0xFF0000, 0xFF00, 0xFF, 0xFF000000),
            88 => Packed(DdsImageFormatIds.Bgrx8Unorm, 32, "RGB", 0xFF0000, 0xFF00, 0xFF),
            91 => Packed(DdsImageFormatIds.Bgra8Srgb, 32, "RGBA", 0xFF0000, 0xFF00, 0xFF, 0xFF000000, true),
            93 => Packed(DdsImageFormatIds.Bgrx8Srgb, 32, "RGB", 0xFF0000, 0xFF00, 0xFF, srgb: true),
            98 => Block(DdsImageFormatIds.Bc7Unorm, "BC7", 16, "RGBA"),
            99 => Block(DdsImageFormatIds.Bc7Srgb, "BC7", 16, "RGBA", true),
            115 => Packed(DdsImageFormatIds.Bgra4444Unorm, 16, "RGBA", 0xF00, 0xF0, 0xF, 0xF000),
            _ => throw new NotSupportedException(
                "This DDS DXGI format is not an implemented unsigned two-dimensional image layout.")
        };
    }

    /// <summary>Builds a fixed block descriptor with explicit channels and optional sRGB metadata.</summary>
    private static DdsPixelLayout Block(string id, string compression, int blockBytes, string channels,
        bool srgb = false)
    {
        return new DdsPixelLayout(id, blockBytes / 2, channels, compression, blockBytes,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);
    }

    /// <summary>Builds a documented fixed packed descriptor without inferring a transfer function from UNORM storage.</summary>
    private static DdsPixelLayout Packed(string id, int bits, string channels, uint red = 0, uint green = 0,
        uint blue = 0, uint alpha = 0, bool srgb = false)
    {
        return new DdsPixelLayout(id, bits, channels, "none", 0, red, green, blue, alpha,
            ColorSpace: srgb ? SceneColorSpace.Srgb : SceneColorSpace.Unknown);
    }

    /// <summary>Admits a DDS unsigned dimension without wrapping into a negative managed index.</summary>
    private static int Dimension(uint value)
    {
        return value is 0 or > int.MaxValue
            ? throw new InvalidDataException("DDS dimensions must be positive supported integers.")
            : (int)value;
    }

    /// <summary>Reads a little-endian header field after its containing header extent has been validated.</summary>
    private static uint Read(ReadOnlySpan<byte> content, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(content[offset..]);
    }
}
