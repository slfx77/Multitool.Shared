// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>A count a loader keeps while it works: how many items are done, out of how many.</summary>
/// <remarks>
///     Any thread may add to it. Adding is one interlocked add and posts nothing to the window, so
///     counting does not slow the load; the window reads the tally a few times a second instead.
/// </remarks>
public sealed class LoadTally
{
    private long _done;
    private long _total;
    private long _version;

    /// <summary>How many items are done.</summary>
    public long Done => Volatile.Read(ref _done);

    /// <summary>How many items there are; it may grow while the load finds more.</summary>
    public long Total => Volatile.Read(ref _total);

    /// <summary>Counts finished items.</summary>
    /// <param name="count">How many finished; one by default.</param>
    public void Add(long count = 1) => Interlocked.Add(ref _done, count);

    /// <summary>Counts items the load has found and still has to do.</summary>
    /// <param name="count">How many were found.</param>
    public void AddTotal(long count) => Interlocked.Add(ref _total, count);

    /// <summary>Sets both counts as one pair, for a loader that already keeps its own.</summary>
    /// <param name="done">How many items are done.</param>
    /// <param name="total">How many items there are.</param>
    /// <remarks>
    ///     One thread sets a tally, for example a renderer once a frame. <see cref="Read" /> never returns
    ///     half of a pair, so the two counts need no particular order here.
    /// </remarks>
    public void Set(long done, long total)
    {
        // Odd while the pair is being written; a reader that sees it, or sees it change, reads again.
        Interlocked.Increment(ref _version);
        Volatile.Write(ref _total, total);
        Volatile.Write(ref _done, done);
        Interlocked.Increment(ref _version);
    }

    /// <summary>Reads both counts as one pair.</summary>
    /// <returns>The done count and the total that belong together.</returns>
    /// <remarks>
    ///     A pair written by <see cref="Set" /> is returned whole. Between <see cref="AddTotal" /> and
    ///     <see cref="Add" /> the done count is read first, so a loader that counts an item into the
    ///     total before it finishes it never reads as further along than its total.
    /// </remarks>
    public (long Done, long Total) Read()
    {
        var wait = new SpinWait();
        while (true)
        {
            var version = Volatile.Read(ref _version);
            var done = Volatile.Read(ref _done);
            var total = Volatile.Read(ref _total);
            if ((version & 1) == 0 && version == Volatile.Read(ref _version))
            {
                return (done, total);
            }

            wait.SpinOnce();
        }
    }

    /// <summary>Starts again from nothing done and nothing to do.</summary>
    public void Reset() => Set(0, 0);
}
