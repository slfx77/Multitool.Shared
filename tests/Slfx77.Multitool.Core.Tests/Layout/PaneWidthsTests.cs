// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Layout;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Layout;

/// <summary>Verifies that side panes follow the window and never push the main pane out of it.</summary>
public sealed class PaneWidthsTests
{
    [Fact]
    public void AShareFollowsTheWindowWithinItsBounds()
    {
        Assert.Equal(250, PaneWidths.Share(1000, .25, 180));
        Assert.Equal(180, PaneWidths.Share(600, .25, 180));
        Assert.Equal(310, PaneWidths.Share(2400, .25, 180, 310));
        Assert.Equal(220, PaneWidths.Share(1000, .25, 220, 210));
    }

    [Fact]
    public void TheListGivesWayBeforeThePanel()
    {
        Assert.Equal((200d, 280d), PaneWidths.Fit(800, 300, (200, 180), (280, 220)));
        Assert.Equal((190d, 280d), PaneWidths.Fit(770, 300, (200, 180), (280, 220)));
        Assert.Equal((180d, 250d), PaneWidths.Fit(730, 300, (200, 180), (280, 220)));
    }

    [Fact]
    public void APageThatIsTooNarrowKeepsTheMinima()
    {
        Assert.Equal((180d, 220d), PaneWidths.Fit(500, 300, (200, 180), (280, 220)));
    }

    [Fact]
    public void AFoldedPaneKeepsItsStrip()
    {
        Assert.Equal((38d, 262d), PaneWidths.Fit(600, 300, (38, 38), (280, 220)));
    }
}
