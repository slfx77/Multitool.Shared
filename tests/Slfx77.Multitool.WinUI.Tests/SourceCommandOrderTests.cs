// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Browsing/NOTICE.md in WinUI for source provenance.

using Slfx77.Multitool.WinUI.Browsing;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the standard source commands to BMT's Explore source bar: Open (with Open file, then Open folder), Reload,
///     the application's own commands, then Cancel last.
/// </summary>
public sealed class SourceCommandOrderTests
{
    /// <summary>Catches a reordered standard set or flyout; AddStandardCommands adds them from these lists.</summary>
    [Fact]
    public void StandardCommandsAreOpenReloadCancel()
    {
        Assert.Equal(["Explore.Open", "Explore.Refresh", "Explore.Cancel"], SourceCommandOrder.StandardIds);
        Assert.Equal(["Explore.OpenFile", "Explore.OpenFolder"], SourceCommandOrder.OpenMenuIds);
    }

    /// <summary>Catches an application command appended after Cancel (BMT puts Load Order before it).</summary>
    [Fact]
    public void AnApplicationCommandGoesBeforeCancel()
    {
        var bar = new List<string>(SourceCommandOrder.StandardIds);

        bar.Insert(SourceCommandOrder.PlaceExtra(bar, SourceCommandOrder.CancelId), "LoadOrder");
        bar.Insert(SourceCommandOrder.PlaceExtra(bar, SourceCommandOrder.CancelId), "Extra");

        Assert.Equal(["Explore.Open", "Explore.Refresh", "LoadOrder", "Extra", "Explore.Cancel"], bar);
    }

    /// <summary>Catches a command inserted at a stale index before the standard commands exist or after Cancel left.</summary>
    [Fact]
    public void WithoutCancelACommandGoesLast()
    {
        var bar = new List<string> { "First" };

        Assert.Equal(1, SourceCommandOrder.PlaceExtra(bar, null));
        Assert.Equal(1, SourceCommandOrder.PlaceExtra(bar, SourceCommandOrder.CancelId));
    }
}
