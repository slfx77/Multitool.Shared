namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Packs byte ranges into upload pages for <c>SceneGeometryBuffers</c>: in order, every range starting on
///     <see cref="RangeAlignment" />, a page holding at most <see cref="PageBytes" /> unless one range alone is larger.
/// </summary>
/// <remarks>
///     Pure arithmetic with no native type, so the portable test project links it directly. A committed upload buffer is
///     charged in the adapter's placement granule (64 KiB), so one buffer per range charged a scene of thousands of small
///     placements one granule each (a world of 6,251 placements was charged 993 MiB for 64 MiB of vertices and indices);
///     packed, it is charged about its bytes.
/// </remarks>
internal static class SceneUploadPacking
{
    /// <summary>The most bytes one upload page packs, unless a single range alone is larger (64 MiB).</summary>
    internal const int PageBytes = 64 * 1024 * 1024;

    /// <summary>The boundary every packed range starts on within its page (the constant-buffer placement alignment).</summary>
    internal const int RangeAlignment = 256;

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
            throw new ArgumentOutOfRangeException(nameof(alignment), "The alignment must be a positive power of two.");
        var ranges = new PackedRange[lengths.Count];
        var pages = new List<int>();
        var capacity = 0;
        for (var index = 0; index < ranges.Length; index++)
        {
            if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            var length = lengths[index];
            if (length <= 0)
                throw new ArgumentOutOfRangeException(nameof(lengths), "Every range length must be positive.");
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
