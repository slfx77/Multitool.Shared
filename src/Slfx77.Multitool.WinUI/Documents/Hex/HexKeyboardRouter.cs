// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The hex view's key table: which <see cref="HexViewCommand" /> a key press makes, from the key, Ctrl and Shift,
///     the element it lands on, the mode and whether the search bar is open.
/// </summary>
/// <remarks>
///     <para>
///         The view reads every key in its PreviewKeyDown, which tunnels from the view to the focused element, so one
///         table serves the whole control: no part carries a KeyboardAccelerator, and the search bar and the toolbar do
///         not handle Enter themselves. A command that needs a source leaves its key unhandled while none is ready
///         (<see cref="NeedsSource" />), so an empty view never takes a host's key. Beyond the view, the view itself
///         carries one window-wide accelerator for each of <see cref="WindowKeys" />, as both donors had Ctrl+F
///         window-wide (BMT's search toggle accelerator, AWE's find accelerator) and BMT had F3 and Shift+F3 on its
///         Find buttons while its search bar was open; <see cref="RouteWindowKey" /> keeps exactly that reach. Esc
///         stays focus-scoped, as in BMT, so it never closes the bar from outside the view. Keys are Win32 virtual-key
///         codes, the numeric values of <c>Windows.System.VirtualKey</c>, so this file depends only on the base class
///         library and Core and is tested headlessly by linking it into the WinUI test project.
///     </para>
///     <para>
///         From BMT Raw View (HexViewerControl PreviewKeyDown, KeyDown, SearchTextBox_KeyDown and TextBlock_KeyDown):
///         Ctrl+F, F3, Shift+F3 and Esc anywhere in the view; Enter and Shift+Enter in the query box; Up, Down, Page
///         Up, Page Down, Home and End scroll with or without modifiers; Ctrl+C copies a column's selection. From AWE
///         Contents (AssetContentView OnOffsetKeyDown, OnSearchKeyDown, OnFindAccelerator): Enter in the offset box
///         goes there. Two choices of the merge: the scrolling keys scroll only where they have no meaning of their own
///         (BMT also took them from its query box, so Home and End could not move its caret), and only in Hex mode,
///         where rows exist; Esc with the search bar closed is left to the host.
///     </para>
///     <para>Every member is pure and may be used from any thread.</para>
/// </remarks>
internal static class HexKeyboardRouter
{
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int PageUpKey = 0x21;
    private const int PageDownKey = 0x22;
    private const int End = 0x23;
    private const int Home = 0x24;
    private const int Up = 0x26;
    private const int Down = 0x28;
    private const int KeyC = 0x43;
    private const int KeyF = 0x46;
    private const int F3 = 0x72;

    /// <summary>
    ///     The keys the view also takes while focus is elsewhere in the window, each as a keyboard accelerator: Ctrl+F,
    ///     F3 and Shift+F3, with the modifiers each needs.
    /// </summary>
    public static IReadOnlyList<(int VirtualKey, bool Control, bool Shift)> WindowKeys { get; } =
    [
        (KeyF, true, false),
        (F3, false, false),
        (F3, false, true)
    ];

    /// <summary>The command for one key press.</summary>
    /// <param name="virtualKey">The Win32 virtual-key code of the pressed key.</param>
    /// <param name="control">Whether Ctrl is held.</param>
    /// <param name="shift">Whether Shift is held.</param>
    /// <param name="target">The element the key lands on.</param>
    /// <param name="mode">The mode the view shows.</param>
    /// <param name="searchOpen">Whether the search bar is open.</param>
    /// <returns>The command, or <see cref="HexViewCommand.None" /> when the key is not the view's.</returns>
    public static HexViewCommand Route(int virtualKey, bool control, bool shift, HexKeyTarget target,
        HexViewMode mode, bool searchOpen)
    {
        switch (virtualKey)
        {
            case KeyF:
                return control ? HexViewCommand.OpenSearch : HexViewCommand.None;
            case F3:
                return shift ? HexViewCommand.FindPrevious : HexViewCommand.FindNext;
            case Escape:
                return searchOpen ? HexViewCommand.CloseSearch : HexViewCommand.None;
            case Enter:
                return EnterCommand(shift, target);
            case KeyC:
                return control && target == HexKeyTarget.View && mode == HexViewMode.Hex
                    ? HexViewCommand.Copy
                    : HexViewCommand.None;
        }

        if (target != HexKeyTarget.View || mode != HexViewMode.Hex)
        {
            return HexViewCommand.None;
        }

        return virtualKey switch
        {
            Up => HexViewCommand.LineUp,
            Down => HexViewCommand.LineDown,
            PageUpKey => HexViewCommand.PageUp,
            PageDownKey => HexViewCommand.PageDown,
            Home => HexViewCommand.ScrollToStart,
            End => HexViewCommand.ScrollToEnd,
            _ => HexViewCommand.None
        };
    }

    /// <summary>The command of a window-wide key, which acts only where the donors' accelerators acted.</summary>
    /// <param name="virtualKey">The accelerator's Win32 virtual-key code.</param>
    /// <param name="control">Whether the accelerator needs Ctrl.</param>
    /// <param name="shift">Whether the accelerator needs Shift.</param>
    /// <param name="searchOpen">Whether the search bar is open.</param>
    /// <returns>
    ///     <see cref="HexViewCommand.OpenSearch" /> for Ctrl+F; <see cref="HexViewCommand.FindNext" /> or
    ///     <see cref="HexViewCommand.FindPrevious" /> for F3 or Shift+F3 while the bar is open; otherwise
    ///     <see cref="HexViewCommand.None" />, so the host keeps the key.
    /// </returns>
    public static HexViewCommand RouteWindowKey(int virtualKey, bool control, bool shift, bool searchOpen) =>
        (virtualKey, control, shift) switch
        {
            (KeyF, true, false) => HexViewCommand.OpenSearch,
            (F3, false, false) when searchOpen => HexViewCommand.FindNext,
            (F3, false, true) when searchOpen => HexViewCommand.FindPrevious,
            _ => HexViewCommand.None
        };

    /// <summary>Whether a command acts only on a ready source; while none is ready its key is left to others.</summary>
    /// <param name="command">A routed command.</param>
    /// <returns>
    ///     False for <see cref="HexViewCommand.CloseSearch" />, which closes the bar with or without a source, and for
    ///     <see cref="HexViewCommand.None" />; true for every command that searches, moves, goes or copies.
    /// </returns>
    public static bool NeedsSource(HexViewCommand command) =>
        command is not (HexViewCommand.None or HexViewCommand.CloseSearch);

    /// <summary>Whether a command repeats while its key is held, as the scrolling keys and F3 do.</summary>
    /// <param name="command">A routed command.</param>
    /// <returns>False for the commands that open, close, search or copy, which act once per press.</returns>
    public static bool Repeats(HexViewCommand command) => command is HexViewCommand.FindNext
        or HexViewCommand.FindPrevious or HexViewCommand.LineUp or HexViewCommand.LineDown or HexViewCommand.PageUp
        or HexViewCommand.PageDown;

    /// <summary>
    ///     Enter's command: search in the query box (previous match with Shift), go to the offset in the offset box.
    /// </summary>
    /// <param name="shift">Whether Shift is held.</param>
    /// <param name="target">The element the key lands on.</param>
    /// <returns>The command, or none elsewhere.</returns>
    private static HexViewCommand EnterCommand(bool shift, HexKeyTarget target)
    {
        return target switch
        {
            HexKeyTarget.SearchBox when shift => HexViewCommand.FindPrevious,
            HexKeyTarget.SearchBox => HexViewCommand.Search,
            HexKeyTarget.OffsetBox => HexViewCommand.GoToOffset,
            _ => HexViewCommand.None
        };
    }
}
