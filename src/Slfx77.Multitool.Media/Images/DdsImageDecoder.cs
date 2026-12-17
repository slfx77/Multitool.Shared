// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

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
public static class DdsImageDecoder
{
    /// <summary>Validates headers and the exact level-zero extent without decoding or copying image pixels.</summary>
    /// <param name="content">The complete borrowed DDS bytes, unchanged throughout inspection; trailing levels may be present.</param>
    /// <param name="cancellationToken">Cancels before inspection, during the bounded BC1 block scan and before return.</param>
    /// <returns>Encoded metadata and BC1 visible-selector classification without retaining the borrowed bytes.</returns>
    /// <exception cref="InvalidDataException">Headers, dimensions, masks, pitch or the level-zero payload are malformed.</exception>
    /// <exception cref="NotSupportedException">The surface or sample layout is outside the explicitly supported set.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    public static DdsImageInfo Inspect(ReadOnlySpan<byte> content, CancellationToken cancellationToken = default)
    {
        return DdsImageInspection.Inspect(content, cancellationToken);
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
        return DdsImageInspection.InspectHeader(content, cancellationToken);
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
        return DdsImageInspection.InspectMipChain(input, cancellationToken);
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
        return DdsRgba8Decoder.DecodeLevel(input, level, maximumDecodedBytes, cancellationToken);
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
        return DdsRgba8Decoder.Decode(input, maximumDecodedBytes, cancellationToken);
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
        return DdsRgba16Decoder.DecodeRgba16(content, maximumDecodedBytes, cancellationToken);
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
        return DdsRgba16Decoder.DecodeRgba16(input, maximumDecodedBytes, cancellationToken);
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
        return DdsRgba16Decoder.DecodeRgba16Level(input, level, maximumDecodedBytes, cancellationToken);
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
        return DdsRgba8Decoder.Decode(content, maximumDecodedBytes, cancellationToken);
    }

    /// <summary>Inspects only an explicitly signed BC5S or DXGI84 level-zero surface without decoding pixels.</summary>
    /// <param name="content">Borrowed complete header and top payload; declared lower payloads need not be present.</param>
    /// <param name="cancellationToken">Cancels before validation and before metadata publication.</param>
    /// <returns>Signed RG metadata with its original format identity, dimensions and admitted top extent.</returns>
    /// <exception cref="InvalidDataException">Header, dimensions or the top extent are malformed.</exception>
    /// <exception cref="NotSupportedException">The surface is not signed BC5 or has unsupported alpha metadata.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    public static DdsImageInfo InspectBc5Snorm(ReadOnlySpan<byte> content,
        CancellationToken cancellationToken = default)
    {
        return DdsBc5SnormDecoder.InspectBc5Snorm(content, cancellationToken);
    }

    /// <summary>Validates every authored signed-BC5 mip extent using the ordinary bounded DDS header parser.</summary>
    /// <param name="input">Borrowed readable, seekable source at DDS magic; it stays open and its position is restored.</param>
    /// <param name="cancellationToken">Cancels header reads, each mip extent and publication.</param>
    /// <returns>Complete authored extent metadata for BC5S or DXGI84; no pixel payload is read.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidDataException">A header or declared extent is invalid or truncated.</exception>
    /// <exception cref="NotSupportedException">Stream access, surface, format or alpha interpretation is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    /// <exception cref="IOException">The source reports a read or positioning failure.</exception>
    public static DdsMipChainInfo InspectBc5SnormMipChain(Stream input,
        CancellationToken cancellationToken = default)
    {
        return DdsBc5SnormDecoder.InspectBc5SnormMipChain(input, cancellationToken);
    }

    /// <summary>Decodes signed BC5 level zero to Float32 RG data without unsigned remapping or normal reconstruction.</summary>
    /// <param name="content">Stable borrowed BC5S or DXGI84 DDS bytes containing the complete top payload.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive sixteen-byte-per-pixel output budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels before allocation, per encoded block and before publication.</param>
    /// <returns>Owned Float32 RGBA: signed R/G in [-1,1], absent blue zero and absent alpha one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">Header/top payload is malformed or output exceeds its budget or array limit.</exception>
    /// <exception cref="NotSupportedException">The surface is not signed BC5 or has unsupported alpha metadata.</exception>
    /// <exception cref="OperationCanceledException">No partial image is returned after cancellation.</exception>
    /// <remarks>
    ///     The two stored signed endpoints select the palette branch before the value -128 is clamped to -127.
    ///     Interpolated integer numerators are divided by 127 times five or seven in binary64, then stored as Float32.
    ///     This is a defined numerical decoding, not lossless rational storage or a claim of GPU bit identity.
    ///     No transfer function, channel clipping, Z reconstruction, generated mip or source mutation is performed.
    /// </remarks>
    public static LinearRgbaImage DecodeRgbaFloat(ReadOnlySpan<byte> content,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        return DdsBc5SnormDecoder.DecodeRgbaFloat(content, maximumDecodedBytes, cancellationToken);
    }

    /// <summary>Reads signed BC5 level zero as Float32 samples without reading or requiring lower mip payloads.</summary>
    /// <param name="input">Borrowed readable, seekable source at DDS magic; it stays open and its position is restored.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive Float32 RGBA output budget, defaulting to 512 MiB.</param>
    /// <param name="cancellationToken">Cancels header/tile reads, allocation, per-block work and publication.</param>
    /// <returns>Owned signed R/G, blue zero and alpha one; no unsigned intermediate is used.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">Header/top payload is malformed or output exceeds budget/array limits.</exception>
    /// <exception cref="NotSupportedException">Stream access, surface, format or alpha interpretation is unsupported.</exception>
    /// <exception cref="OperationCanceledException">No partial image is returned; the source remains open and restored.</exception>
    /// <exception cref="IOException">The source reports a read or positioning failure.</exception>
    /// <remarks>Uses at most 16 KiB of encoded tile storage beside the admitted output and scalar palette workspace.</remarks>
    public static LinearRgbaImage DecodeRgbaFloat(Stream input,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        return DdsBc5SnormDecoder.DecodeRgbaFloat(input, maximumDecodedBytes, cancellationToken);
    }

    /// <summary>Decodes one authored signed-BC5 mip to Float32 after validating the complete declared chain.</summary>
    /// <param name="input">Borrowed readable, seekable source at DDS magic; it stays open and its position is restored.</param>
    /// <param name="level">Zero-based authored level; no missing level is generated.</param>
    /// <param name="maximumDecodedBytes">Positive inclusive selected-level Float32 RGBA output budget.</param>
    /// <param name="cancellationToken">Cancels header/extent validation, bounded reads, block work and publication.</param>
    /// <returns>Owned signed R/G, zero blue and alpha one, with unrelated payloads sought over.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The level is negative/absent or the decoded byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">A declared extent is malformed or output exceeds budget/array limits.</exception>
    /// <exception cref="NotSupportedException">Stream access, surface, format or alpha interpretation is unsupported.</exception>
    /// <exception cref="OperationCanceledException">No partial image is returned; the source remains open and restored.</exception>
    /// <exception cref="IOException">The source reports a read or positioning failure.</exception>
    public static LinearRgbaImage DecodeRgbaFloatLevel(Stream input, int level,
        long maximumDecodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        return DdsBc5SnormDecoder.DecodeRgbaFloatLevel(input, level, maximumDecodedBytes, cancellationToken);
    }
}
