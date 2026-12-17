// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The hex view's shortcuts, for the applications' shortcut lists (BMT's F1 dialog reads them instead of keeping
///     its own rows). Every row is a key the view handles, and its two texts are string catalog keys. There is no byte
///     cursor, so arrow keys only scroll.
/// </summary>
/// <remarks>
///     Up, Down, Page Up, Page Down, Home and End scroll Hex mode and work while a column has focus. Enter and
///     Shift+Enter act in the search box and the offset box. The list is immutable.
/// </remarks>
public static class HexViewShortcuts
{
    /// <summary>Every shortcut, in display order.</summary>
    public static IReadOnlyList<HexViewShortcut> All { get; } =
    [
        Row("OpenSearch"),
        Row("FindNext"),
        Row("FindPrevious"),
        Row("Enter"),
        Row("ShiftEnter"),
        Row("CloseSearch"),
        Row("ScrollRow"),
        Row("ScrollScreen"),
        Row("ScrollEnds"),
        Row("ScrollTenRows"),
        Row("Copy")
    ];

    private static HexViewShortcut Row(string name)
    {
        return new HexViewShortcut("HexView.Shortcut." + name + ".Keys", "HexView.Shortcut." + name + ".Action");
    }
}
