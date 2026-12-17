// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A validated frame-list count with borrowed record storage and an opaque suffix.</summary>
/// <remarks>
///     The caller owns the underlying bytes and must keep them unchanged throughout view access.
///     Getters take constant time and allocate nothing. A default view has no records and an empty suffix.
/// </remarks>
public readonly ref struct RenderWareFrameListView
{
    private readonly ReadOnlySpan<byte> _recordsAndSuffix;

    /// <summary>Creates a view after the reader has validated every declared record's extent.</summary>
    /// <param name="recordsAndSuffix">The borrowed body after its four-byte count word.</param>
    /// <param name="count">The validated number of complete frame records.</param>
    internal RenderWareFrameListView(ReadOnlySpan<byte> recordsAndSuffix, int count)
    {
        _recordsAndSuffix = recordsAndSuffix;
        Count = count;
    }

    /// <summary>Gets the number of complete declared frame records.</summary>
    public int Count { get; }

    /// <summary>Gets the borrowed bytes after the declared records, without treating them as more frames.</summary>
    public ReadOnlySpan<byte> TrailingBytes => _recordsAndSuffix[(Count * RenderWareFrameReader.RecordSize)..];

    /// <summary>Decodes one bounded frame through the shared single-record reader.</summary>
    /// <param name="index">The zero-based position within the declared frame list.</param>
    /// <returns>The decoded value, which retains no borrowed byte storage.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the declared frame list.</exception>
    public RenderWareFrame GetFrame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        _ = RenderWareFrameReader.TryRead(
            _recordsAndSuffix.Slice(index * RenderWareFrameReader.RecordSize, RenderWareFrameReader.RecordSize),
            out var frame);
        return frame;
    }
}
