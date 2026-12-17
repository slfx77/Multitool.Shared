// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>What a key press asks the hex view to do, as <see cref="HexKeyboardRouter" /> decodes it.</summary>
/// <remarks>
///     The commands are the rows of Core's HexViewShortcuts list. Each one is BMT Raw View's key handling or AWE
///     Contents' (the Shared AssetContentView), as named on its value.
/// </remarks>
internal enum HexViewCommand
{
    /// <summary>The key is not the view's; it goes on to the focused control or the host.</summary>
    None,

    /// <summary>
    ///     Ctrl+F: open the search bar and focus its query box (BMT OpenSearch, AWE's Ctrl+F accelerator).
    /// </summary>
    OpenSearch,

    /// <summary>
    ///     Esc while the search bar is open: close it and clear the result line and the highlight (BMT CloseSearch).
    /// </summary>
    CloseSearch,

    /// <summary>Enter in the query box: search for the query, or go to the next match of the same query.</summary>
    Search,

    /// <summary>F3: the next match, wrapping around (BMT FindNext, AWE Find next).</summary>
    FindNext,

    /// <summary>
    ///     Shift+F3, or Shift+Enter in the query box: the previous match, wrapping around (BMT FindPrevious).
    /// </summary>
    FindPrevious,

    /// <summary>Enter in the offset box: go to the typed offset (AWE GoToOffset).</summary>
    GoToOffset,

    /// <summary>Up: one row up.</summary>
    LineUp,

    /// <summary>Down: one row down.</summary>
    LineDown,

    /// <summary>Page Up: one screen up, without touching the Previous page history.</summary>
    PageUp,

    /// <summary>Page Down: one screen down, without touching the Previous page history.</summary>
    PageDown,

    /// <summary>Home: the first row.</summary>
    ScrollToStart,

    /// <summary>End: the last top row.</summary>
    ScrollToEnd,

    /// <summary>
    ///     Ctrl+C on the hex or ASCII column: copy its selected text (the ASCII copy without line breaks).
    /// </summary>
    Copy
}
