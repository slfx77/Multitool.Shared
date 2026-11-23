// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.IO;

/// <summary>Presents borrowed bytes through a bounded read-only cursor that retains its source until closed.</summary>
internal sealed class RetainedMemoryRangeStream : MemoryStream
{
    private Action? _releaseRead;

    /// <summary>Creates a relative cursor without copying or exposing the containing array.</summary>
    /// <param name="bytes">The source-owned array.</param>
    /// <param name="offset">The first accessible array index.</param>
    /// <param name="length">The accessible byte count.</param>
    /// <param name="releaseRead">Releases the admission exactly once after successful construction.</param>
    internal RetainedMemoryRangeStream(byte[] bytes, int offset, int length, Action releaseRead)
        : base(bytes, offset, length, false)
    {
        _releaseRead = releaseRead;
    }

    /// <summary>Gets or sets a position confined to the retained range, including its exact end.</summary>
    public override long Position
    {
        get => base.Position;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, Length);
            base.Position = value;
        }
    }

    /// <summary>Seeks within the bounded range and reports a position relative to its first byte.</summary>
    /// <param name="offset">Displacement from the chosen origin.</param>
    /// <param name="loc">The range start, cursor or end.</param>
    /// <returns>The new range-relative position.</returns>
    public override long Seek(long offset, SeekOrigin loc)
    {
        var origin = loc switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => Position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentException("Unknown seek origin.", nameof(loc))
        };
        long position;
        try
        {
            position = checked(origin + offset);
        }
        catch (OverflowException error)
        {
            throw new IOException("The seek extends beyond the declared byte range.", error);
        }

        if (position < 0 || position > Length)
        {
            throw new IOException("The seek extends beyond the declared byte range.");
        }

        Position = position;
        return position;
    }

    /// <summary>Closes this cursor and releases its source admission once, leaving sibling cursors available.</summary>
    /// <param name="disposing">Whether explicit managed disposal was requested.</param>
    protected override void Dispose(bool disposing)
    {
        try
        {
            base.Dispose(disposing);
        }
        finally
        {
            if (disposing)
            {
                Interlocked.Exchange(ref _releaseRead, null)?.Invoke();
            }
        }
    }
}
