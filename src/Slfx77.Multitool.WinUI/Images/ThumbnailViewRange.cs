namespace Slfx77.Multitool.WinUI.Images;

/// <summary>The item range one gallery shows, read by thumbnail workers to serve its tiles in view order.</summary>
/// <remarks>
///     The gallery writes it on the UI thread after each layout pass; workers read it inside their queue lock. One
///     packed field holds the first and last visible index, so a reader never sees half of an update. A rank is lower
///     for work that should be served sooner: tiles in view from the top row down and left to right, then realized
///     tiles whose host reports no position, then tiles kept ready outside the view by their distance from it, then
///     tiles that are no longer realized.
/// </remarks>
internal sealed class ThumbnailViewRange
{
    /// <summary>The rank of the first tile in view; later tiles in view add their offset from it.</summary>
    internal const long InView = 0;

    /// <summary>The rank of a realized tile that no gallery has placed, such as one requested directly.</summary>
    internal const long Unplaced = 1L << 32;

    /// <summary>The rank of tiles kept ready outside the view, before their distance in items is added.</summary>
    internal const long KeptReady = 2L << 32;

    /// <summary>The rank of a tile recycled while its request waits; that request is skipped or discarded.</summary>
    internal const long NotRealized = 3L << 32;

    private const long Unknown = -1;
    private long _range = Unknown;

    /// <summary>Publishes the inclusive range of item indices in view.</summary>
    /// <param name="first">The first visible item index, or a negative value before the panel has laid out.</param>
    /// <param name="last">The last visible item index.</param>
    /// <remarks>
    ///     Call on the owning UI thread. A negative or empty range is published as unknown; tiles then rank by their
    ///     index alone, as a gallery that has not laid out yet starts at its first item.
    /// </remarks>
    internal void Update(int first, int last)
    {
        var range = first < 0 || last < first ? Unknown : ((long)first << 32) | (uint)last;
        if (Volatile.Read(ref _range) != range)
        {
            Volatile.Write(ref _range, range);
        }
    }

    /// <summary>Ranks one tile's waiting thumbnail work against the range its gallery currently shows.</summary>
    /// <param name="range">The placing gallery's range, or null when no gallery has placed the tile.</param>
    /// <param name="index">The tile's item index in that gallery, or a negative value when it is unknown.</param>
    /// <param name="realized">Whether the tile is still realized.</param>
    /// <returns>The tile's rank; any thread may call this without a lock.</returns>
    internal static long Rank(ThumbnailViewRange? range, int index, bool realized)
    {
        if (!realized)
        {
            return NotRealized;
        }

        if (range is null || index < 0)
        {
            return Unplaced;
        }

        var packed = Volatile.Read(ref range._range);
        if (packed < 0)
        {
            return InView + index;
        }

        var first = (int)(packed >> 32);
        var last = (int)(packed & uint.MaxValue);
        if (index < first)
        {
            return KeptReady + (first - index);
        }

        if (index > last)
        {
            return KeptReady + (index - last);
        }

        return InView + (index - first);
    }
}
