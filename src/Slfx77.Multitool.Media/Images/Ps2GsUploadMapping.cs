// SPDX-License-Identifier: 0BSD
// The upload-position builders compose GS addresses as documented in the adjacent notice.

namespace Slfx77.Multitool.Media.Images;

/// <summary>Builds PS2 texture upload-position maps in newly allocated arrays.</summary>
/// <remarks>
///     Eligibility gates, caching, upload-format selection and pixel-copy policies belong to callers.
///     Ps2GsUploadMapping.NOTICE.md records the current address composition and the historical import.
/// </remarks>
public static class Ps2GsUploadMapping
{
    /// <summary>Maps a PSMT8 texture uploaded as PSMCT32 to its linear byte positions.</summary>
    /// <param name="width">
    ///     The caller-selected logical image width in 8-bit pixels; no eligibility or range validation is
    ///     performed.
    /// </param>
    /// <param name="height">The caller-selected logical image height in pixels; no power-of-two validation is performed.</param>
    /// <returns>
    ///     A new width-times-height array mapping upload byte indices to linear byte indices; unwritten entries remain
    ///     zero.
    /// </returns>
    /// <remarks>
    ///     Time scales with the pixel count and visited fixed-size pages; live storage scales with the pixel count plus fixed
    ///     page storage.
    ///     The caller owns the returned array; no cache or pixel payload is retained. Original dimension
    ///     arithmetic and allocation/indexing failures are preserved.
    /// </remarks>
    public static int[] BuildConv8To32Mapping(int width, int height)
    {
        return Ps2GsPageMappingBuilder.BuildConv8To32Mapping(width, height);
    }

    /// <summary>Maps a PSMT4 texture uploaded as PSMCT32 to its linear nibble positions.</summary>
    /// <param name="width">
    ///     The caller-selected logical image width in 4-bit pixels; no eligibility or range validation is
    ///     performed.
    /// </param>
    /// <param name="height">The caller-selected logical image height in pixels; no power-of-two validation is performed.</param>
    /// <returns>
    ///     A new width-times-height array mapping upload nibble indices to linear nibble indices; unwritten entries
    ///     remain zero.
    /// </returns>
    /// <remarks>
    ///     Time scales with the pixel count and visited fixed-size pages; live storage scales with the pixel count plus fixed
    ///     page storage.
    ///     The caller owns the returned array; no cache or pixel payload is retained. Original dimension
    ///     arithmetic and allocation/indexing failures are preserved.
    /// </remarks>
    public static int[] BuildConv4To32Mapping(int width, int height)
    {
        return Ps2GsPageMappingBuilder.BuildConv4To32Mapping(width, height);
    }

    /// <summary>Maps a PSMT4 texture uploaded as PSMCT16 to its linear nibble positions.</summary>
    /// <param name="width">
    ///     The caller-selected logical image width in 4-bit pixels; no eligibility or range validation is
    ///     performed.
    /// </param>
    /// <param name="height">The caller-selected logical image height in pixels; no power-of-two validation is performed.</param>
    /// <returns>
    ///     A new width-times-height array mapping upload nibble indices to linear nibble indices; unmapped entries remain
    ///     minus one.
    /// </returns>
    /// <remarks>
    ///     Time and storage scale with the pixel count plus the padded emulated VRAM extent.
    ///     The caller owns the returned array; no cache or pixel payload is retained. Original dimension
    ///     arithmetic and allocation/indexing failures are preserved.
    /// </remarks>
    public static int[] BuildConv4To16Mapping(int width, int height)
    {
        return Ps2GsVramMappingBuilder.BuildConv4To16Mapping(width, height);
    }
}
