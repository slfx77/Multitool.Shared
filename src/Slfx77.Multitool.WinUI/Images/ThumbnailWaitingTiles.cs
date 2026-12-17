using System.Collections.Concurrent;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Tracks the tiles one loader marked as waiting, so that each mark ends when no answer will come.</summary>
/// <remarks>
///     Marks begin and end on the owning UI thread. A request the worker discards without serving it, through a full
///     queue's eviction or its source's retirement, is reported from any thread; its tile's mark ends at the next request
///     or source change on the UI thread, unless a newer request for the tile's source claimed it meanwhile.
/// </remarks>
internal sealed class ThumbnailWaitingTiles
{
    private readonly ConcurrentQueue<ThumbnailTile> _dropped = new();
    private readonly HashSet<ThumbnailTile> _marked = new(ReferenceEqualityComparer.Instance);

    /// <summary>Marks a realized tile whose request for its current source is queued or being decoded.</summary>
    /// <param name="tile">The tile the loader just queued, or found already queued.</param>
    public void Begin(ThumbnailTile tile)
    {
        Settle();
        if (tile.BeginWaiting())
        {
            _marked.Add(tile);
        }
    }

    /// <summary>Forgets a tile whose answer was published; the publication itself ended its mark.</summary>
    /// <param name="tile">The tile that received its artwork, decline or failure.</param>
    public void Answered(ThumbnailTile tile)
    {
        _marked.Remove(tile);
    }

    /// <summary>Records a tile whose request the worker discarded unserved.</summary>
    /// <param name="tile">The tile whose queued request was evicted or retired.</param>
    /// <remarks>Safe on any thread, including inside the worker's discard callback.</remarks>
    public void Dropped(ThumbnailTile tile)
    {
        _dropped.Enqueue(tile);
    }

    /// <summary>Ends the marks of dropped tiles that no newer request for their source has claimed.</summary>
    public void Settle()
    {
        while (_dropped.TryDequeue(out var tile))
        {
            if (!tile.HasRequestForSource)
            {
                tile.EndWaiting();
                _marked.Remove(tile);
            }
        }
    }

    /// <summary>Ends every mark when the loader's source retires, because no tile waits for a retired source.</summary>
    /// <remarks>Call on the UI thread after the retiring session is detached and before any request of its successor.</remarks>
    public void EndAll()
    {
        _dropped.Clear();
        foreach (var tile in _marked)
        {
            tile.EndWaiting();
        }

        _marked.Clear();
    }
}
