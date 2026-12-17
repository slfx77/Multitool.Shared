// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     Where a key press inside the hex view lands, which decides what <see cref="HexKeyboardRouter" /> makes of it.
/// </summary>
internal enum HexKeyTarget
{
    /// <summary>
    ///     The view itself, the hex or ASCII column, or the minimap: the scrolling keys scroll, and Ctrl+C copies a
    ///     column's selection.
    /// </summary>
    View,

    /// <summary>The search bar's query box: Enter searches, Shift+Enter finds the previous match.</summary>
    SearchBox,

    /// <summary>The toolbar's offset box: Enter goes to the typed offset.</summary>
    OffsetBox,

    /// <summary>The Text mode page (a read-only text box): its caret and scrolling keys stay its own.</summary>
    TextPage,

    /// <summary>
    ///     Any other control (a button, selector, check box or slider), or selectable text outside the byte columns
    ///     (the position and status lines): its own keys stay its own, Ctrl+C included.
    /// </summary>
    Control
}
