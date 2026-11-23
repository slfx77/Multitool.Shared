namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Packs byte ranges into upload pages for <c>SceneGeometryBuffers</c> and <c>SceneTextureResources</c>: in order,
///     every range starting on one alignment, a page holding at most <see cref="PageBytes" /> unless one range alone is
///     larger.
/// </summary>
/// <remarks>
///     Pure arithmetic with no native type, so the portable test project links it directly. A committed upload buffer is
///     charged in the adapter's placement granule (64 KiB), so one buffer per range charged a scene of thousands of small
///     placements one granule each (a world of 6,251 placements was charged 993 MiB for 64 MiB of vertices and indices);
///     packed, it is charged about its bytes. Texture staging packs the same way, every texture's complete copy footprint
///     starting on <see cref="TextureFootprintAlignment" />; before, each texture had an upload buffer of its own, so a
///     64 x 64 RGBA8 texture (16 KiB of staging) was charged a whole 64 KiB granule.
/// </remarks>
internal static class SceneUploadPacking
{
    /// <summary>The most bytes one upload page packs, unless a single range alone is larger (64 MiB).</summary>
    internal const int PageBytes = 64 * 1024 * 1024;

    /// <summary>The boundary every packed range starts on within its page (the constant-buffer placement alignment).</summary>
    internal const int RangeAlignment = 256;

    /// <summary>
    ///     The boundary every packed texture footprint starts on within its page (D3D12_TEXTURE_DATA_PLACEMENT_ALIGNMENT,
    ///     512). A copy source's subresource offset must be a multiple of it; the adapter's offsets within one texture's
    ///     footprint already are, so a footprint starting on it keeps every one of them aligned. The 256-byte
    ///     <see cref="RangeAlignment" /> is not enough.
    /// </summary>
    internal const int TextureFootprintAlignment = 512;

    /// <summary>
    ///     Packs byte ranges, in order, into upload pages: every range starts on <paramref name="alignment" />, a page
    ///     closes when the next range would end past <paramref name="pageBytes" />, and a range longer than a page gets a
    ///     page of its own, exactly its length.
    /// </summary>
    /// <param name="lengths">Positive range lengths, in the order their owners are numbered.</param>
    /// <param name="pageBytes">The most bytes a page packs unless one range alone is larger; positive.</param>
    /// <param name="alignment">The boundary every range starts on; a positive power of two.</param>
    /// <param name="cancellationToken">Checked every 1,024 ranges.</param>
    /// <returns>Every range's page and offset, and each page's length (the end of its last range).</returns>
    /// <exception cref="ArgumentNullException">The lengths are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A length, the page size or the alignment is not admissible.</exception>
    /// <exception cref="OperationCanceledException">Packing was canceled.</exception>
    internal static PackedLayout Pack(IReadOnlyList<int> lengths, int pageBytes, int alignment,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lengths);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageBytes);
        if (alignment <= 0 || (alignment & (alignment - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(alignment), "The alignment must be a positive power of two.");
        }

        var ranges = new PackedRange[lengths.Count];
        var pages = new List<int>();
        var capacity = 0;
        for (var index = 0; index < ranges.Length; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var length = lengths[index];
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lengths), "Every range length must be positive.");
            }

            // Aligned in 64 bits: a page ending near Int32.MaxValue closes instead of overflowing, and a range that
            // stays on its page ends at or below the page capacity, so the narrowing below is exact.
            var offset = pages.Count == 0 ? 0L : ((long)pages[^1] + alignment - 1) & -(long)alignment;
            if (pages.Count == 0 || offset > (long)capacity - length)
            {
                pages.Add(0);
                capacity = Math.Max(pageBytes, length);
                offset = 0;
            }

            ranges[index] = new PackedRange(pages.Count - 1, (int)offset, length);
            pages[^1] = (int)offset + length;
        }

        return new PackedLayout(ranges, pages.ToArray());
    }

    /// <summary>
    ///     Packs complete texture copy footprints, in resource order, into upload pages of <see cref="PageBytes" />, every
    ///     footprint starting on <see cref="TextureFootprintAlignment" />.
    /// </summary>
    /// <param name="footprintLengths">
    ///     Each texture's total copyable footprint bytes (the adapter's padded rows of every subresource), in the order the
    ///     textures are created.
    /// </param>
    /// <param name="cancellationToken">Checked every 1,024 footprints.</param>
    /// <returns>Every footprint's page and offset, and each page's length.</returns>
    /// <exception cref="ArgumentNullException">The lengths are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A length is not positive.</exception>
    /// <exception cref="OperationCanceledException">Packing was canceled.</exception>
    internal static PackedLayout PackTextureFootprints(IReadOnlyList<int> footprintLengths,
        CancellationToken cancellationToken)
    {
        return Pack(footprintLengths, PageBytes, TextureFootprintAlignment, cancellationToken);
    }

    /// <summary>Sums one allocation charge per page, never one per range, with checked arithmetic.</summary>
    /// <param name="pageLengths">Every page's length, as a packing returned it.</param>
    /// <param name="pageAllocationBytes">
    ///     The bytes one page of the given length actually allocates (for a committed upload buffer, the adapter-reported
    ///     size in its 64 KiB placement granule).
    /// </param>
    /// <returns>The total charge of every page.</returns>
    /// <exception cref="ArgumentNullException">The lengths or the charge function are null.</exception>
    /// <exception cref="OverflowException">The total exceeds UInt64.</exception>
    internal static ulong SumPageCharges(IReadOnlyList<int> pageLengths, Func<int, ulong> pageAllocationBytes)
    {
        ArgumentNullException.ThrowIfNull(pageLengths);
        ArgumentNullException.ThrowIfNull(pageAllocationBytes);
        ulong total = 0;
        foreach (var length in pageLengths)
        {
            total = checked(total + pageAllocationBytes(length));
        }

        return total;
    }

    /// <summary>One packed range: its page, its byte offset in the page and its length.</summary>
    /// <param name="Page">The page index.</param>
    /// <param name="Offset">The byte offset in the page, a multiple of the packing alignment.</param>
    /// <param name="Length">The byte length.</param>
    internal readonly record struct PackedRange(int Page, int Offset, int Length);

    /// <summary>A packing: every range's placement and every page's length.</summary>
    /// <param name="Ranges">Each input range's placement, in input order.</param>
    /// <param name="PageLengths">Each page's length, the end of its last range.</param>
    internal sealed record PackedLayout(IReadOnlyList<PackedRange> Ranges, IReadOnlyList<int> PageLengths);
}
