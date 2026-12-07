// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins where a scene preview's on-picture commands lie: over the viewport's top right corner and below the
///     Statistics strip, each case against the near miss it rules out.
/// </summary>
/// <remarks>
///     The values are worked by hand from the rule, never by calling the code twice: 8 DIP from the viewport's right
///     edge, 8 DIP below the Statistics strip and 8 DIP above the controls help strip. A one-line strip is 28 DIP high;
///     the two commands side by side are about 190 by 32 DIP.
/// </remarks>
public sealed class SceneOverlayCornerLayoutTests
{
    /// <summary>The commands start below the shown Statistics strip and follow it when it expands or hides.</summary>
    /// <param name="statisticsHeight">The height the Statistics strip shows at.</param>
    /// <param name="expected">The commands' top edge.</param>
    /// <remarks>
    ///     Near miss: a fixed top margin of 8 puts the commands over the strip's chevron (28 and 168 would give 8).
    /// </remarks>
    [Theory]
    [InlineData(28, 36)]
    [InlineData(168, 176)]
    [InlineData(0, 8)]
    [InlineData(-1, 8)]
    public void CornerLiesBelowTheStatisticsStrip(double statisticsHeight, double expected)
    {
        Assert.Equal(expected, SceneOverlayCornerLayout.Top(statisticsHeight));
    }

    /// <summary>The commands keep their right edge 8 DIP inside the viewport's, whatever their width.</summary>
    /// <param name="stageWidth">The viewport's width.</param>
    /// <param name="desiredWidth">The width the commands ask for.</param>
    /// <param name="expectedLeft">The commands' left edge.</param>
    /// <param name="expectedWidth">The width the commands take.</param>
    /// <remarks>
    ///     Near misses: a left-aligned corner (420 and 190 would give 8), no margin (222 would be 230) and commands
    ///     wider than the viewport left unclipped (100 and 190 would give a width of 190 and a negative left edge).
    /// </remarks>
    [Theory]
    [InlineData(420, 190, 222, 190)]
    [InlineData(320, 190, 122, 190)]
    [InlineData(100, 190, 8, 84)]
    [InlineData(10, 190, 2, 0)]
    public void CornerKeepsToTheRightEdge(double stageWidth, double desiredWidth, double expectedLeft,
        double expectedWidth)
    {
        var width = SceneOverlayCornerLayout.Width(stageWidth, desiredWidth);
        Assert.Equal(expectedWidth, width);
        Assert.Equal(expectedLeft, SceneOverlayCornerLayout.Left(stageWidth, width));
        Assert.Equal(Math.Max(0, stageWidth - 16), SceneOverlayCornerLayout.AvailableWidth(stageWidth));
    }

    /// <summary>The commands end 8 DIP above the controls help strip, and vanish before they would cover a strip.</summary>
    /// <param name="stageHeight">The viewport's height.</param>
    /// <param name="statisticsHeight">The height the Statistics strip shows at.</param>
    /// <param name="controlsHelpHeight">The height the controls help strip shows at.</param>
    /// <param name="expected">The height the commands take.</param>
    /// <remarks>
    ///     Worked: 420 - (28 + 8) - 28 - 8 leaves 348, so 32 fits; 240 - (96 + 8) - 96 - 8 leaves exactly 32;
    ///     160 - (64 + 8) - 64 - 8 leaves 16; 100 - (40 + 8) - 40 - 8 leaves 4; 60 - (28 + 8) - 28 - 8 is negative.
    ///     Near miss: a corner that keeps its desired height lies over the help strip in the last three cases.
    /// </remarks>
    [Theory]
    [InlineData(420, 28, 28, 32)]
    [InlineData(240, 96, 96, 32)]
    [InlineData(160, 64, 64, 16)]
    [InlineData(100, 40, 40, 4)]
    [InlineData(60, 28, 28, 0)]
    public void CornerStaysBetweenTheStrips(double stageHeight, double statisticsHeight, double controlsHelpHeight,
        double expected)
    {
        Assert.Equal(expected,
            SceneOverlayCornerLayout.Height(stageHeight, statisticsHeight, controlsHelpHeight, 32));
    }

    /// <summary>With both strips hidden the commands lie 8 DIP inside the top right corner at their own size.</summary>
    [Fact]
    public void HiddenStripsLeaveTheCornerAtTheTopRight()
    {
        var width = SceneOverlayCornerLayout.Width(420, 190);
        Assert.Equal(8, SceneOverlayCornerLayout.Top(0));
        Assert.Equal(222, SceneOverlayCornerLayout.Left(420, width));
        Assert.Equal(32, SceneOverlayCornerLayout.Height(420, 0, 0, 32));
    }
}
