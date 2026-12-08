// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The values of the position line, "Offset: 0x{0} - 0x{1} ({2} - {3}) of {4} bytes" (the HexView.Position key):
///     BMT Raw View's offset range plus AWE Contents' total length.
/// </summary>
/// <remarks>
///     <para>
///         The range is what the view shows: the visible rows in Hex mode, the decoded page in Text mode, its end
///         exclusive as BMT wrote it. Both ends are shown offsets (the source offset plus the layout's offset base, so
///         a slice of a memory dump shows dump offsets), in hex as wide as the offset column (8 digits while every
///         shown offset stays below 2^32, 16 after) and in decimal with the display culture's group separators. The
///         length is the source's own length in bytes.
///     </para>
///     <para>
///         BMT left its position line unset until the first scroll; the view sets it on every load and move. This file
///         depends only on the base class library and Core, so it is linked into the WinUI test project. Every member
///         is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexPositionText
{
    /// <summary>The position line's resource key.</summary>
    public const string PositionKey = "HexView.Position";

    /// <summary>The five format arguments of the position line.</summary>
    /// <param name="layout">The source's row layout, which knows its length, offset base and offset width.</param>
    /// <param name="start">The source offset of the first byte shown.</param>
    /// <param name="end">
    ///     The source offset after the last byte shown, from <paramref name="start" /> through the length.
    /// </param>
    /// <param name="culture">The display culture for the decimal values.</param>
    /// <returns>
    ///     The shown start and end in hex without a prefix, the shown start and end in decimal, and the length in
    ///     decimal, all as strings.
    /// </returns>
    /// <exception cref="ArgumentNullException">The layout or the culture is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The start is negative, the end is before the start, or the end is past the length.
    /// </exception>
    public static object[] Arguments(HexRowLayout layout, long start, long end, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(end, layout.Length);
        return
        [
            layout.FormatOffset(start),
            layout.FormatOffset(end),
            layout.ShownOffset(start).ToString("N0", culture),
            layout.ShownOffset(end).ToString("N0", culture),
            layout.Length.ToString("N0", culture)
        ];
    }
}
