// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Layout/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Layout;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks a side pane's icon rail lifted from BMT: an icon opens the pane on its page, the open page's icon again
///     collapses it to the rail, another icon switches without collapsing, and an icon is selected only while its page
///     is on screen.
/// </summary>
public sealed class PanelRailStateTests
{
    private const int Pages = 4;

    /// <summary>A rail opens on its first page with that icon selected; without pages nothing is selected.</summary>
    [Fact]
    public void StartsOpenOnTheFirstPage()
    {
        var empty = new PanelRailState();
        Assert.Equal(0, empty.PageCount);
        Assert.False(empty.IsCollapsed);
        Assert.Null(empty.Selected);
        Assert.False(empty.IsShowing(0));

        var state = Create();

        Assert.False(state.IsCollapsed);
        Assert.Equal(0, state.Page);
        Assert.Equal(0, state.Selected);
        Assert.True(state.IsShowing(0));
    }

    /// <summary>The open page's icon again collapses the pane to the rail; no icon stays selected.</summary>
    [Fact]
    public void TheOpenPagesIconAgainCollapses()
    {
        for (var page = 0; page < Pages; page++)
        {
            var state = Create();
            if (!state.IsShowing(page))
            {
                state.Activate(page);
            }

            Assert.True(state.IsShowing(page));
            state.Activate(page);

            Assert.True(state.IsCollapsed);
            Assert.Null(state.Selected);
            Assert.False(state.IsShowing(page));
            Assert.Equal(page, state.Page);
        }
    }

    /// <summary>Another icon switches page and keeps the pane open.</summary>
    [Fact]
    public void AnotherIconSwitchesWithoutCollapsing()
    {
        var state = Create();

        state.Activate(3);

        Assert.False(state.IsCollapsed);
        Assert.Equal(3, state.Selected);
        Assert.True(state.IsShowing(3));
        Assert.False(state.IsShowing(0));
    }

    /// <summary>Any icon on a collapsed pane opens it on that icon's page, not on the one last open.</summary>
    [Fact]
    public void AnIconOnACollapsedPaneOpensItsOwnPage()
    {
        var state = Create();
        state.Activate(2);
        state.Activate(2);
        Assert.True(state.IsCollapsed);

        state.Activate(3);

        Assert.False(state.IsCollapsed);
        Assert.Equal(3, state.Selected);
    }

    /// <summary>A collapse by other means (the pane's arrow) happens once; a second request changes nothing.</summary>
    [Fact]
    public void ACollapseByOtherMeansHappensOnce()
    {
        var state = Create();
        state.Activate(3);

        Assert.True(state.SetCollapsed(true));
        Assert.False(state.SetCollapsed(true));

        Assert.True(state.IsCollapsed);
        Assert.Null(state.Selected);
        Assert.False(state.IsShowing(3));

        Assert.True(state.SetCollapsed(false));
        Assert.False(state.SetCollapsed(false));
        Assert.True(state.IsShowing(3));

        state.SetCollapsed(true);
        state.Activate(3);
        Assert.True(state.IsShowing(3));
    }

    /// <summary>Reveal switches an open pane; the same page again is no change.</summary>
    [Fact]
    public void RevealSwitchesAnOpenPane()
    {
        var state = Create();

        Assert.True(state.Reveal(2));
        Assert.False(state.Reveal(2));

        Assert.False(state.IsCollapsed);
        Assert.Equal(2, state.Selected);
    }

    /// <summary>
    ///     Reveal on a collapsed pane leaves it collapsed (the user's choice) with nothing selected, so neither the old
    ///     page nor the new one is on screen.
    /// </summary>
    [Fact]
    public void RevealKeepsACollapsedPaneCollapsed()
    {
        var state = Create();
        state.Activate(3);
        state.SetCollapsed(true);

        Assert.True(state.Reveal(2));

        Assert.True(state.IsCollapsed);
        Assert.Null(state.Selected);
        Assert.Equal(2, state.Page);
        Assert.False(state.IsShowing(2));
        Assert.False(state.IsShowing(3));
    }

    /// <summary>
    ///     Show opens the pane on a page as BMT's Extract selected opens Extraction settings: a collapsed pane opens, an
    ///     open pane switches, and the page already on screen stays open. Near miss: Activate, which would collapse it.
    /// </summary>
    [Fact]
    public void ShowOpensThePaneAndNeverCollapsesIt()
    {
        var state = Create();

        Assert.True(state.Show(1));
        Assert.True(state.IsShowing(1));

        Assert.False(state.Show(1));
        Assert.True(state.IsShowing(1));

        state.SetCollapsed(true);
        Assert.True(state.Show(1));
        Assert.True(state.IsShowing(1));

        state.SetCollapsed(true);
        Assert.True(state.Show(0));
        Assert.False(state.IsCollapsed);
        Assert.Equal(0, state.Selected);
    }

    /// <summary>A new page list moves the open page and keeps the pane collapsed or open as it was.</summary>
    [Fact]
    public void SetPagesKeepsTheCollapsedState()
    {
        var state = Create();
        state.Activate(3);
        state.SetCollapsed(true);

        state.SetPages(2, 1);

        Assert.Equal(2, state.PageCount);
        Assert.Equal(1, state.Page);
        Assert.True(state.IsCollapsed);
        Assert.Null(state.Selected);

        state.SetCollapsed(false);
        state.SetPages(5, 4);
        Assert.Equal(4, state.Selected);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Activate(5));
        state.Activate(4);
        Assert.True(state.IsCollapsed);
    }

    /// <summary>A page outside the rail, or an impossible page list, is rejected and changes nothing.</summary>
    [Fact]
    public void PagesOutsideTheRailAreRejected()
    {
        var empty = new PanelRailState();
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.Activate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.Show(0));

        var state = Create();

        Assert.Throws<ArgumentOutOfRangeException>(() => state.Activate(Pages));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Reveal(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.Show(Pages));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetPages(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetPages(2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetPages(2, -1));

        Assert.Equal(Pages, state.PageCount);
        Assert.False(state.IsCollapsed);
        Assert.Equal(0, state.Selected);
    }

    /// <summary>A rail of <see cref="Pages" /> pages, open on the first.</summary>
    /// <returns>The new state.</returns>
    private static PanelRailState Create()
    {
        var state = new PanelRailState();
        state.SetPages(Pages, 0);
        return state;
    }
}
