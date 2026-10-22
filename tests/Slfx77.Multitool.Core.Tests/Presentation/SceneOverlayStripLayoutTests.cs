// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins the one-line rule of the scene preview's overlay strips and the bases their stage measures them on, each
///     case against the near miss it rules out.
/// </summary>
/// <remarks>
///     The values are worked by hand from the rule, never by calling the code twice: 8 DIP of padding on each side and
///     4 at the top and bottom, 12 between the two segments, a chevron of 24 DIP (or one text line if taller) 4 DIP
///     from the text, an expanded strip capped at 40% of its stage. A 19 DIP line is the 14 px text of the shared theme
///     at 100% text scale.
/// </remarks>
public sealed class SceneOverlayStripLayoutTests
{
    /// <summary>The free text width leaves only the padding; an unbounded strip stays unbounded.</summary>
    /// <param name="stripWidth">The strip's width.</param>
    /// <param name="expected">The free text width.</param>
    /// <remarks>Near miss: a rule that reserves the chevron's column while the text fits (420 gives 376).</remarks>
    [Theory]
    [InlineData(420, 404)]
    [InlineData(10, 0)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity)]
    public void FreeTextWidthLeavesOnlyThePadding(double stripWidth, double expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.FreeTextWidth(stripWidth));
    }

    /// <summary>An overflowing strip's text makes room for the chevron and its gap, and never goes negative.</summary>
    /// <param name="stripWidth">The strip's width.</param>
    /// <param name="chevronSize">The chevron's side.</param>
    /// <param name="expected">The trimmed text width.</param>
    /// <remarks>
    ///     Near misses: the padding alone (420 gives 404) and a fixed 24 DIP chevron under a taller line (38 gives 376,
    ///     not 362).
    /// </remarks>
    [Theory]
    [InlineData(420, 24, 376)]
    [InlineData(40, 24, 0)]
    [InlineData(420, 38, 362)]
    public void TrimmedTextWidthMakesRoomForTheChevron(double stripWidth, double chevronSize, double expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.TrimmedTextWidth(stripWidth, chevronSize));
    }

    /// <summary>
    ///     A strip overflows only when its natural width is strictly greater than its width less the padding.
    /// </summary>
    /// <param name="naturalWidth">The natural one-line width.</param>
    /// <param name="stripWidth">The strip's width.</param>
    /// <param name="expected">Whether the strip overflows.</param>
    /// <remarks>
    ///     Near misses: a decision against the text width beside the chevron (390 would overflow a 420 DIP strip's 376,
    ///     though it fits its free 404), an epsilon of a tenth of a DIP or more (404.1 must overflow, 404 must not) and
    ///     the strip's width taken as the free width (405 would fit 420).
    /// </remarks>
    [Theory]
    [InlineData(404, 420, false)]
    [InlineData(404.1, 420, true)]
    [InlineData(405, 420, true)]
    [InlineData(390, 420, false)]
    public void OverflowIsStrictAgainstTheFreeWidth(double naturalWidth, double stripWidth, bool expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.Overflows(naturalWidth, stripWidth));
    }

    /// <summary>The segment spacing counts only between two non-empty segments.</summary>
    /// <param name="leadWidth">The lead's natural width.</param>
    /// <param name="trailWidth">The trail's natural width.</param>
    /// <param name="expected">The natural width of the line.</param>
    /// <remarks>Near miss: spacing added for an empty caption or an absent trail (220 and 117).</remarks>
    [Theory]
    [InlineData(105, 208, 325)]
    [InlineData(0, 208, 208)]
    [InlineData(105, 0, 105)]
    public void NaturalWidthAddsSpacingOnlyBetweenTwoSegments(double leadWidth, double trailWidth, double expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.NaturalWidth(leadWidth, trailWidth));
    }

    /// <summary>
    ///     A collapsed overflowing strip trims its lead first, gives the trail at most the whole text width and leaves
    ///     out a lead narrower than the chevron.
    /// </summary>
    /// <param name="textWidth">The trimmed text width.</param>
    /// <param name="trailWidth">The trail's natural width; zero without a trail.</param>
    /// <param name="expectedTrail">The trail's width.</param>
    /// <param name="expectedLead">The lead's width; zero when it is left out.</param>
    /// <remarks>
    ///     Near misses: any positive remainder kept (a 196 DIP line with a 182 DIP trail would give the lead 2 DIP, a
    ///     fragment of its ellipsis), a minimum compared inclusively (exactly 24 DIP left out), the spacing taken when
    ///     the trail alone fills the line (a lead of -12) and the spacing reserved inside the trail's width (300 over
    ///     276 would give the trail 264).
    /// </remarks>
    [Theory]
    [InlineData(276, 208, 208, 56)]
    [InlineData(276, 300, 276, 0)]
    [InlineData(376, 0, 0, 376)]
    [InlineData(196, 182, 182, 0)]
    [InlineData(196, 160, 160, 24)]
    public void CollapsedWidthsTrimTheLeadFirst(double textWidth, double trailWidth, double expectedTrail,
        double expectedLead)
    {
        var trail = SceneOverlayStripLayout.CollapsedTrailWidth(trailWidth, textWidth);
        Assert.Equal(expectedTrail, trail);
        Assert.Equal(expectedLead,
            SceneOverlayStripLayout.CollapsedLeadWidth(textWidth, trail, SceneOverlayStripLayout.MinimumChevronSize));
    }

    /// <summary>A fitting lead keeps every DIP the trail and the spacing leave, and never goes negative.</summary>
    /// <param name="freeTextWidth">The free text width.</param>
    /// <param name="trailWidth">The trail's natural width; zero without a trail.</param>
    /// <param name="expected">The width the lead is laid out at.</param>
    /// <remarks>
    ///     Near misses: the spacing left to the lead (222 for a 182 DIP trail), the trail ignored (404) and a negative
    ///     width when the trail and the spacing exceed the free width (-94).
    /// </remarks>
    [Theory]
    [InlineData(404, 182, 210)]
    [InlineData(404, 0, 404)]
    [InlineData(100, 182, 0)]
    public void FittingLeadKeepsTheSpareWidth(double freeTextWidth, double trailWidth, double expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.FittingLeadWidth(freeTextWidth, trailWidth));
    }

    /// <summary>One line is the text line with its padding, or the chevron when that is taller.</summary>
    /// <param name="lineHeight">The height of one text line.</param>
    /// <param name="expectedChevron">The chevron's side.</param>
    /// <param name="expected">The one-line height.</param>
    /// <remarks>
    ///     Near misses: the chevron's side plus the padding (32 for a 19 DIP line, which would make every strip 5 DIP
    ///     taller) and a fixed 24 DIP chevron under a 38 DIP line.
    /// </remarks>
    [Theory]
    [InlineData(19, 24, 27)]
    [InlineData(38, 38, 46)]
    [InlineData(10, 24, 24)]
    public void OneLineHeightIsTheTextLineOrTheChevron(double lineHeight, double expectedChevron, double expected)
    {
        var chevron = SceneOverlayStripLayout.ChevronSize(lineHeight);
        Assert.Equal(expectedChevron, chevron);
        Assert.Equal(expected, SceneOverlayStripLayout.OneLineHeight(lineHeight, chevron));
    }

    /// <summary>
    ///     An expanded strip fills its limit less the padding with whole lines, at least one, and its trail leaves the
    ///     lead one of them; a 160 DIP stage limits a strip to 64 DIP.
    /// </summary>
    /// <remarks>
    ///     Near misses: the padding not subtracted (64 over 19 gives 3 lines, 65 DIP over a 64 DIP limit), the trail
    ///     given every line (2 gives 2, and the caption loses its line) and a quotient below one floored to zero lines
    ///     (a 20 or 24 DIP limit, a stage under about 68 DIP; MaxLines 0 means unlimited, so the strip would be
    ///     uncapped), also for a line height that is not positive.
    /// </remarks>
    [Fact]
    public void ExpandedLinesFillTheLimitAndLeaveTheCaptionOne()
    {
        Assert.Equal(64, SceneOverlayStripLayout.ExpandedHeightLimit(160), 9);
        Assert.Equal(double.PositiveInfinity, SceneOverlayStripLayout.ExpandedHeightLimit(double.PositiveInfinity));
        Assert.Equal(2, SceneOverlayStripLayout.ExpandedLines(64, 19));
        Assert.Equal(4, SceneOverlayStripLayout.ExpandedLines(96, 19));
        Assert.Equal(1, SceneOverlayStripLayout.ExpandedLines(40, 19));
        Assert.Equal(1, SceneOverlayStripLayout.ExpandedLines(24, 19));
        Assert.Equal(1, SceneOverlayStripLayout.ExpandedLines(20, 19));
        Assert.Equal(1, SceneOverlayStripLayout.ExpandedLines(64, 0));
        Assert.Equal(0, SceneOverlayStripLayout.ExpandedLines(double.PositiveInfinity, 19));
        Assert.Equal(1, SceneOverlayStripLayout.ExpandedTrailLines(2));
        Assert.Equal(7, SceneOverlayStripLayout.ExpandedTrailLines(8));
        Assert.Equal(0, SceneOverlayStripLayout.ExpandedTrailLines(0));
    }

    /// <summary>The lead takes the whole lines the trail leaves under the limit, at least one.</summary>
    /// <param name="heightLimit">The strip's height limit.</param>
    /// <param name="lineHeight">The height of one text line.</param>
    /// <param name="trailHeight">The height the trail took.</param>
    /// <param name="expected">The lead's line count; zero for no limit.</param>
    /// <remarks>
    ///     Near misses: a quotient below one floored to zero lines (40 with a 19 DIP trail leaves 0.68 of a line, 64
    ///     with a 57 DIP trail less than none; MaxLines 0 would leave the caption unlimited), also for a line height
    ///     that is not positive, and the padding not subtracted (96 without a trail would give 5 lines).
    /// </remarks>
    [Theory]
    [InlineData(64, 19, 19, 1)]
    [InlineData(168, 19, 19, 7)]
    [InlineData(96, 19, 0, 4)]
    [InlineData(40, 19, 0, 1)]
    [InlineData(40, 19, 19, 1)]
    [InlineData(64, 19, 57, 1)]
    [InlineData(64, 0, 0, 1)]
    [InlineData(double.PositiveInfinity, 19, 0, 0)]
    public void ExpandedLeadLinesUseWhatTheTrailLeaves(double heightLimit, double lineHeight, double trailHeight,
        int expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.ExpandedLeadLines(heightLimit, lineHeight, trailHeight));
    }

    /// <summary>
    ///     A finite constraint is the basis; an unbounded one takes the last arranged size, else the desired size.
    /// </summary>
    /// <param name="available">The stage's constraint.</param>
    /// <param name="lastArranged">The last arranged size, or null.</param>
    /// <param name="desired">The viewport's desired size.</param>
    /// <param name="expected">The basis.</param>
    /// <remarks>
    ///     Near miss: the desired size under an unbounded measure (160 while the stage was arranged at 600), which caps
    ///     an expanded strip at 64 DIP in a tall viewport.
    /// </remarks>
    [Theory]
    [InlineData(420, 300.0, 160, 420)]
    [InlineData(double.PositiveInfinity, 600.0, 160, 600)]
    [InlineData(double.PositiveInfinity, null, 160, 160)]
    public void LayoutBasisPrefersTheFiniteConstraint(double available, double? lastArranged, double desired,
        double expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.LayoutBasis(available, lastArranged, desired));
    }

    /// <summary>
    ///     Arrange corrects a basis only after an unbounded measure, in either direction, and only beyond half a DIP.
    /// </summary>
    /// <param name="available">The constraint the basis came from.</param>
    /// <param name="basis">The basis.</param>
    /// <param name="arranged">The arranged size.</param>
    /// <param name="expected">Whether the stage measures again.</param>
    /// <remarks>
    ///     Near misses: a correction under a finite constraint (an arrange-measure loop when a parent arranges the
    ///     stage at another size), an exact comparison (600.4 against 600 would measure again for nothing), a
    ///     one-sided comparison (a stage shrunk from 600 to 160 would keep the tall cap) and a tolerance of one DIP or
    ///     more (601 against 600 must measure again).
    /// </remarks>
    [Theory]
    [InlineData(double.PositiveInfinity, 160, 600, true)]
    [InlineData(double.PositiveInfinity, 600, 160, true)]
    [InlineData(double.PositiveInfinity, 600, 601, true)]
    [InlineData(double.PositiveInfinity, 600, 600.4, false)]
    [InlineData(420, 420, 300, false)]
    public void RemeasureOnlyWhenAnUnboundedSizeMoved(double available, double basis, double arranged, bool expected)
    {
        Assert.Equal(expected, SceneOverlayStripLayout.NeedsRemeasure(available, basis, arranged));
    }

    /// <summary>A chevron points where its strip will move: a top strip grows down, a bottom strip grows up.</summary>
    /// <param name="bottomEdge">Whether the strip lies along the bottom edge.</param>
    /// <param name="expanded">Whether the strip is expanded.</param>
    /// <param name="expectedDown">Whether the chevron points down.</param>
    /// <remarks>Near miss: a glyph chosen by the expansion alone, which fails both bottom rows.</remarks>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void ChevronPointsWhereTheStripMoves(bool bottomEdge, bool expanded, bool expectedDown)
    {
        Assert.Equal(expectedDown, SceneOverlayStripLayout.ChevronPointsDown(bottomEdge, expanded));
    }
}
