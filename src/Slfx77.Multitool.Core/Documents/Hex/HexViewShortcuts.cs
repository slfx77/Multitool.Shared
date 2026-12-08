// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The hex view's shortcuts, for the applications' shortcut lists (BMT's F1 dialog reads them instead of keeping
///     its own rows). Every row is a key the view handles; there is no byte cursor, so arrow keys only scroll.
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
        new("Ctrl+F", "Open the search bar"),
        new("F3", "Find next match"),
        new("Shift+F3", "Find previous match"),
        new("Enter", "Search from the search box, or go to the offset typed in the offset box"),
        new("Shift+Enter", "Find previous match from the search box"),
        new("Esc", "Close the search bar"),
        new("Up / Down", "Scroll by one row"),
        new("Page Up / Page Down", "Scroll by one screen"),
        new("Home / End", "Scroll to the first or the last row"),
        new("Ctrl+Mouse wheel", "Scroll by ten rows"),
        new("Ctrl+C", "Copy the selected hex or ASCII text")
    ];
}
