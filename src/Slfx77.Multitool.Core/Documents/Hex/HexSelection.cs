// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>The chosen bytes of a byte view: the byte the choice stands on, and the byte it started from.</summary>
/// <param name="Cursor">The byte the keyboard moves from and the offset box shows.</param>
/// <param name="Anchor">The other end of the chosen bytes, included.</param>
public readonly record struct HexSelection(long Cursor, long Anchor)
{
    /// <summary>The first chosen byte.</summary>
    public long Start => Math.Min(Cursor, Anchor);

    /// <summary>How many bytes are chosen; never less than one.</summary>
    public long Count => Math.Abs(Cursor - Anchor) + 1;

    /// <summary>Chooses bytes from an offset on.</summary>
    /// <param name="offset">The first byte.</param>
    /// <param name="count">How many bytes; a count below one chooses one byte.</param>
    /// <returns>The choice, standing on its first byte.</returns>
    public static HexSelection Of(long offset, long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        return new HexSelection(offset, offset + Math.Max(1, count) - 1);
    }

    /// <summary>Moves to another byte.</summary>
    /// <param name="offset">The byte; one outside the content becomes the nearest byte inside it.</param>
    /// <param name="length">The content's length.</param>
    /// <param name="extends">Whether the choice grows to the byte instead of starting again there.</param>
    /// <returns>The new choice.</returns>
    public HexSelection MoveTo(long offset, long length, bool extends)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        long cursor = Math.Clamp(offset, 0, Math.Max(0, length - 1));
        return new HexSelection(cursor, extends ? Anchor : cursor);
    }
}
