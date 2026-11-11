namespace Slfx77.Multitool.Media.Images;

/// <summary>Recontainers finite little-endian RGBA binary32 words as an uncompressed scanline OpenEXR.</summary>
/// <remarks>
///     This fixed profile preserves sample bits without a color transfer, alpha operation or numerical conversion.
///     It has no DDS, model, Blender or GLB dependency. The caller retains stable input ownership during the call.
/// </remarks>
public static class OpenExrFloatEncoder
{
    /// <summary>Calculates the exact encoded size without accessing pixels or allocating image storage.</summary>
    /// <param name="width">Positive width of the single surface.</param>
    /// <param name="height">Positive height of the single surface.</param>
    /// <returns>The complete header, offset table, scanline headers and FLOAT sample size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="OverflowException">The declared size exceeds signed 64-bit accounting.</exception>
    public static long GetEncodedLength(int width, int height)
    {
        return OpenExrScanlineEncoder.GetEncodedLength(width, height, true);
    }

    /// <summary>Returns owned EXR bytes containing the original finite FLOAT words, including either signed zero.</summary>
    /// <param name="width">Positive width in pixels.</param>
    /// <param name="height">Positive height in pixels.</param>
    /// <param name="rgbaFloatLittleEndian">Exactly width*height*16 stable borrowed bytes, top row first, interleaved RGBA.</param>
    /// <param name="maximumEncodedBytes">Positive inclusive output allowance; source ownership is budgeted by its caller.</param>
    /// <param name="cancellationToken">Cancels validation, bounded sample work and final publication.</param>
    /// <returns>One complete owned array; no source storage is copied beyond its encoded representation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or budget is not positive.</exception>
    /// <exception cref="ArgumentException">The input byte length is not exact.</exception>
    /// <exception cref="OverflowException">Declared size arithmetic overflows.</exception>
    /// <exception cref="InvalidDataException">The encoded size exceeds the budget or managed array ceiling.</exception>
    /// <exception cref="NotSupportedException">A FLOAT word represents infinity or NaN; nothing is sanitized.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a complete result from being returned.</exception>
    /// <remarks>
    ///     Finite validation precedes the only image-sized allocation. Extra workspace is bounded scalar/header state.
    ///     The source is never disposed or changed. Caller memory-access failures propagate without a published result.
    /// </remarks>
    public static byte[] EncodeRgbaFloat(int width, int height, ReadOnlyMemory<byte> rgbaFloatLittleEndian,
        long maximumEncodedBytes = 512L * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        return OpenExrScanlineEncoder.Encode(width, height, rgbaFloatLittleEndian, true,
            maximumEncodedBytes, cancellationToken);
    }
}
