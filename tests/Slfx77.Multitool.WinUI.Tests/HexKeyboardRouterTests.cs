// SPDX-License-Identifier: 0BSD
// Owned BMT and AWE adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the hex view's key table to BMT Raw View's keys (Ctrl+F, F3, Shift+F3, Esc, Enter in the query box, the
///     scrolling keys, Ctrl+C) and AWE Contents' Enter in the offset box, the window-wide keys both donors had, and the
///     rule that an empty view leaves its keys to the host, without XAML or a window.
/// </summary>
public sealed class HexKeyboardRouterTests
{
    private const int Enter = 0x0D;
    private const int Escape = 0x1B;
    private const int PageUp = 0x21;
    private const int PageDown = 0x22;
    private const int End = 0x23;
    private const int Home = 0x24;
    private const int Up = 0x26;
    private const int Down = 0x28;
    private const int KeyC = 0x43;
    private const int KeyF = 0x46;
    private const int F3 = 0x72;

    /// <summary>Catches a search key that stops working where focus happens to be.</summary>
    [Theory]
    [InlineData(nameof(HexKeyTarget.View))]
    [InlineData(nameof(HexKeyTarget.SearchBox))]
    [InlineData(nameof(HexKeyTarget.OffsetBox))]
    [InlineData(nameof(HexKeyTarget.TextPage))]
    [InlineData(nameof(HexKeyTarget.Control))]
    public void SearchKeysWorkEverywhere(string target)
    {
        var where = Enum.Parse<HexKeyTarget>(target);

        Assert.Equal(HexViewCommand.OpenSearch, Route(KeyF, true, false, where));
        Assert.Equal(HexViewCommand.FindNext, Route(F3, false, false, where));
        Assert.Equal(HexViewCommand.FindPrevious, Route(F3, false, true, where));
        Assert.Equal(HexViewCommand.CloseSearch, Route(Escape, false, false, where, searchOpen: true));
    }

    /// <summary>Catches F alone opening search, and Esc taken from the host while the bar is closed.</summary>
    [Fact]
    public void PlainFAndClosedBarEscapeAreNotTheViews()
    {
        Assert.Equal(HexViewCommand.None, Route(KeyF, false, false, HexKeyTarget.View));
        Assert.Equal(HexViewCommand.None, Route(Escape, false, false, HexKeyTarget.View));
        Assert.Equal(HexViewCommand.None, Route(Escape, false, false, HexKeyTarget.SearchBox));
    }

    /// <summary>Catches Enter going to the wrong box, or Enter taken from buttons and the text page.</summary>
    [Fact]
    public void EnterSearchesInTheQueryBoxAndGoesInTheOffsetBox()
    {
        Assert.Equal(HexViewCommand.Search, Route(Enter, false, false, HexKeyTarget.SearchBox));
        Assert.Equal(HexViewCommand.FindPrevious, Route(Enter, false, true, HexKeyTarget.SearchBox));
        Assert.Equal(HexViewCommand.GoToOffset, Route(Enter, false, false, HexKeyTarget.OffsetBox));
        Assert.Equal(HexViewCommand.None, Route(Enter, false, false, HexKeyTarget.View));
        Assert.Equal(HexViewCommand.None, Route(Enter, false, false, HexKeyTarget.TextPage));
        Assert.Equal(HexViewCommand.None, Route(Enter, false, false, HexKeyTarget.Control));
    }

    /// <summary>Catches a scrolling key that no longer scrolls Hex mode, with or without modifiers.</summary>
    [Theory]
    [InlineData(Up, nameof(HexViewCommand.LineUp))]
    [InlineData(Down, nameof(HexViewCommand.LineDown))]
    [InlineData(PageUp, nameof(HexViewCommand.PageUp))]
    [InlineData(PageDown, nameof(HexViewCommand.PageDown))]
    [InlineData(Home, nameof(HexViewCommand.ScrollToStart))]
    [InlineData(End, nameof(HexViewCommand.ScrollToEnd))]
    public void ScrollingKeysScrollHexMode(int key, string expected)
    {
        var command = Enum.Parse<HexViewCommand>(expected);

        Assert.Equal(command, Route(key, false, false, HexKeyTarget.View));
        Assert.Equal(command, Route(key, true, true, HexKeyTarget.View));
    }

    /// <summary>
    ///     Catches the scrolling keys taken from a text box's caret, a control's own handling, or Text mode, which has
    ///     no rows.
    /// </summary>
    [Theory]
    [InlineData(nameof(HexKeyTarget.SearchBox))]
    [InlineData(nameof(HexKeyTarget.OffsetBox))]
    [InlineData(nameof(HexKeyTarget.TextPage))]
    [InlineData(nameof(HexKeyTarget.Control))]
    public void ScrollingKeysLeaveOtherTargetsAlone(string target)
    {
        var where = Enum.Parse<HexKeyTarget>(target);

        foreach (var key in new[] { Up, Down, PageUp, PageDown, Home, End })
        {
            Assert.Equal(HexViewCommand.None, Route(key, false, false, where));
            Assert.Equal(HexViewCommand.None, Route(key, false, false, HexKeyTarget.View, HexViewMode.Text));
        }
    }

    /// <summary>
    ///     Catches Ctrl+C taken from a text box or from selectable text outside the byte columns (the position and
    ///     status lines land on the Control target), each of which copies its own selection.
    /// </summary>
    [Fact]
    public void ControlCCopiesTheColumnsOnly()
    {
        Assert.Equal(HexViewCommand.Copy, Route(KeyC, true, false, HexKeyTarget.View));
        Assert.Equal(HexViewCommand.None, Route(KeyC, false, false, HexKeyTarget.View));
        Assert.Equal(HexViewCommand.None, Route(KeyC, true, false, HexKeyTarget.Control));
        Assert.Equal(HexViewCommand.None, Route(KeyC, true, false, HexKeyTarget.SearchBox));
        Assert.Equal(HexViewCommand.None, Route(KeyC, true, false, HexKeyTarget.TextPage));
        Assert.Equal(HexViewCommand.None, Route(KeyC, true, false, HexKeyTarget.View, HexViewMode.Text));
    }

    /// <summary>
    ///     Catches a held Ctrl+F or Enter acting again on every key repeat, or held scrolling that stops.
    /// </summary>
    [Fact]
    public void OnlyStepsRepeatWhileHeld()
    {
        Assert.True(HexKeyboardRouter.Repeats(HexViewCommand.LineDown));
        Assert.True(HexKeyboardRouter.Repeats(HexViewCommand.PageUp));
        Assert.True(HexKeyboardRouter.Repeats(HexViewCommand.FindNext));
        Assert.True(HexKeyboardRouter.Repeats(HexViewCommand.FindPrevious));
        Assert.False(HexKeyboardRouter.Repeats(HexViewCommand.OpenSearch));
        Assert.False(HexKeyboardRouter.Repeats(HexViewCommand.Search));
        Assert.False(HexKeyboardRouter.Repeats(HexViewCommand.GoToOffset));
        Assert.False(HexKeyboardRouter.Repeats(HexViewCommand.Copy));
        Assert.False(HexKeyboardRouter.Repeats(HexViewCommand.ScrollToEnd));
    }

    /// <summary>
    ///     Catches an empty view that swallows the host's Ctrl+F, F3, Enter, scrolling keys or Ctrl+C, and an Esc that
    ///     stops closing the search bar once its source is gone.
    /// </summary>
    [Fact]
    public void OnlyEscWorksWithoutASource()
    {
        Assert.False(HexKeyboardRouter.NeedsSource(HexViewCommand.CloseSearch));
        Assert.False(HexKeyboardRouter.NeedsSource(HexViewCommand.None));
        foreach (var command in Enum.GetValues<HexViewCommand>())
        {
            if (command is not (HexViewCommand.None or HexViewCommand.CloseSearch))
            {
                Assert.True(HexKeyboardRouter.NeedsSource(command), command + " acts without a source");
            }
        }
    }

    /// <summary>
    ///     Catches Ctrl+F lost outside the view (both donors had it window-wide), F3 taken from the host while the bar
    ///     is closed, and Esc taken from the host at all.
    /// </summary>
    [Fact]
    public void WindowKeysAreCtrlFAndF3WhileTheBarIsOpen()
    {
        Assert.Equal(HexViewCommand.OpenSearch, HexKeyboardRouter.RouteWindowKey(KeyF, true, false, false));
        Assert.Equal(HexViewCommand.OpenSearch, HexKeyboardRouter.RouteWindowKey(KeyF, true, false, true));
        Assert.Equal(HexViewCommand.FindNext, HexKeyboardRouter.RouteWindowKey(F3, false, false, true));
        Assert.Equal(HexViewCommand.FindPrevious, HexKeyboardRouter.RouteWindowKey(F3, false, true, true));
        Assert.Equal(HexViewCommand.None, HexKeyboardRouter.RouteWindowKey(F3, false, false, false));
        Assert.Equal(HexViewCommand.None, HexKeyboardRouter.RouteWindowKey(F3, false, true, false));
        Assert.Equal(HexViewCommand.None, HexKeyboardRouter.RouteWindowKey(Escape, false, false, true));
        Assert.Equal(HexViewCommand.None, HexKeyboardRouter.RouteWindowKey(KeyF, false, false, true));
    }

    /// <summary>
    ///     Catches an accelerator the view registers but never acts on, or one that acts unlike the same key inside the
    ///     view.
    /// </summary>
    [Fact]
    public void EveryWindowKeyActsAsInsideTheView()
    {
        Assert.Equal(3, HexKeyboardRouter.WindowKeys.Count);
        foreach (var (key, control, shift) in HexKeyboardRouter.WindowKeys)
        {
            var command = HexKeyboardRouter.RouteWindowKey(key, control, shift, true);

            Assert.NotEqual(HexViewCommand.None, command);
            Assert.Equal(Route(key, control, shift, HexKeyTarget.Control, searchOpen: true), command);
        }
    }

    /// <summary>Routes one key press.</summary>
    private static HexViewCommand Route(int key, bool control, bool shift, HexKeyTarget target,
        HexViewMode mode = HexViewMode.Hex, bool searchOpen = false) =>
        HexKeyboardRouter.Route(key, control, shift, target, mode, searchOpen);
}
