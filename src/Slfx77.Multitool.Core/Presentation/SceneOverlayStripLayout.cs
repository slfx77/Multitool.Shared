// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     The arithmetic of a scene preview's one-line overlay strips and of the sizes their stage measures them on, in
///     device-independent pixels (DIPs).
/// </summary>
/// <remarks>
///     <para>
///         A strip shows one line: a lead segment (the document name or the controls help) and an optional trail (the
///         counts) after <see cref="SegmentSpacing" />, inside <see cref="HorizontalPadding" /> and
///         <see cref="VerticalPadding" />. It overflows when the segments' natural one-line width exceeds the strip's
///         width less its padding (<see cref="FreeTextWidth" />). Only then does its text make room for a chevron of
///         <see cref="ChevronSize" /> and <see cref="ChevronSpacing" /> (<see cref="TrimmedTextWidth" />), which leaves
///         the text at least that much narrower than its natural width, so the chevron shows exactly when the text is
///         cut: trimmed, or a lead too narrow to show more than a fragment of its ellipsis left out
///         (<see cref="CollapsedLeadWidth" />). While the text fits, the lead keeps the line's spare width
///         (<see cref="FittingLeadWidth" />), so no segment is laid out at exactly its own rounded width. Expanded, a
///         strip shows every line of its text up to <see cref="MaximumExpandedShare" /> of its stage's height and never
///         less than one line.
///     </para>
///     <para>
///         Sizes are non-negative or positive infinity, which stands for an unbounded constraint; infinity is tested
///         with <see cref="double.IsPositiveInfinity" /> and <see cref="double.IsFinite" />, never compared for
///         equality. No WinUI type is used, so these rules are tested without a window.
///     </para>
/// </remarks>
public static class SceneOverlayStripLayout
{
    /// <summary>The space between a strip's edges and its text on the left and on the right.</summary>
    public const double HorizontalPadding = 8;

    /// <summary>The space between a strip's edges and its text at the top and at the bottom.</summary>
    public const double VerticalPadding = 4;

    /// <summary>The space between a strip's lead and its trail on one line.</summary>
    public const double SegmentSpacing = 12;

    /// <summary>The space between an overflowing strip's text and its chevron.</summary>
    public const double ChevronSpacing = 4;

    /// <summary>
    ///     The smallest side of a chevron: the 24 DIP minimum target size of WCAG 2.2 success criterion 2.5.8.
    /// </summary>
    public const double MinimumChevronSize = 24;

    /// <summary>The largest share of its stage's height an expanded strip takes.</summary>
    public const double MaximumExpandedShare = 0.40;

    /// <summary>The largest difference between a basis and an arranged size that needs no second measure.</summary>
    public const double RemeasureTolerance = 0.5;

    /// <summary>Gets the side of a strip's square chevron.</summary>
    /// <param name="lineHeight">The height of one line of the strip's text.</param>
    /// <returns><see cref="MinimumChevronSize" />, or the line height when that is taller.</returns>
    public static double ChevronSize(double lineHeight)
    {
        return Math.Max(MinimumChevronSize, lineHeight);
    }

    /// <summary>Gets the width a strip's text may take while it fits: the strip's width less its padding.</summary>
    /// <param name="stripWidth">The strip's width; positive infinity gives positive infinity.</param>
    /// <returns>The width less twice <see cref="HorizontalPadding" />, at least zero.</returns>
    public static double FreeTextWidth(double stripWidth)
    {
        return Math.Max(0, stripWidth - 2 * HorizontalPadding);
    }

    /// <summary>Gets the width an overflowing strip's text takes beside its chevron.</summary>
    /// <param name="stripWidth">The strip's width.</param>
    /// <param name="chevronSize">The chevron's side (<see cref="ChevronSize" />).</param>
    /// <returns>
    ///     The width less twice <see cref="HorizontalPadding" />, the chevron and <see cref="ChevronSpacing" />, at
    ///     least zero.
    /// </returns>
    public static double TrimmedTextWidth(double stripWidth, double chevronSize)
    {
        return Math.Max(0, stripWidth - 2 * HorizontalPadding - chevronSize - ChevronSpacing);
    }

    /// <summary>Gets the natural width of a strip's one line.</summary>
    /// <param name="leadWidth">The lead's natural one-line width; zero for an empty lead.</param>
    /// <param name="trailWidth">The trail's natural one-line width; zero for an absent or empty trail.</param>
    /// <returns>Both widths, with <see cref="SegmentSpacing" /> between them only when both are positive.</returns>
    public static double NaturalWidth(double leadWidth, double trailWidth)
    {
        return leadWidth > 0 && trailWidth > 0 ? leadWidth + SegmentSpacing + trailWidth : leadWidth + trailWidth;
    }

    /// <summary>Gets whether a strip's text needs more than its one line.</summary>
    /// <param name="naturalWidth">The natural width of the line (<see cref="NaturalWidth" />).</param>
    /// <param name="stripWidth">The strip's width; positive infinity never overflows.</param>
    /// <returns>
    ///     True only when the natural width is strictly greater than the strip's free text width
    ///     (<see cref="FreeTextWidth" />); an equal width fits, and the chevron's room plays no part in the decision.
    /// </returns>
    public static bool Overflows(double naturalWidth, double stripWidth)
    {
        return naturalWidth > FreeTextWidth(stripWidth);
    }

    /// <summary>Gets the width a collapsed overflowing strip gives its trail.</summary>
    /// <param name="trailWidth">The trail's natural width.</param>
    /// <param name="textWidth">The text width beside the chevron (<see cref="TrimmedTextWidth" />).</param>
    /// <returns>The trail's natural width, or the whole text width when the trail alone is wider.</returns>
    public static double CollapsedTrailWidth(double trailWidth, double textWidth)
    {
        return Math.Min(trailWidth, textWidth);
    }

    /// <summary>Gets the width a collapsed overflowing strip gives its lead, which trims before the trail.</summary>
    /// <param name="textWidth">The text width beside the chevron (<see cref="TrimmedTextWidth" />).</param>
    /// <param name="collapsedTrailWidth">
    ///     The trail's width (<see cref="CollapsedTrailWidth" />); zero without one.
    /// </param>
    /// <param name="minimumWidth">
    ///     The narrowest lead worth showing, the chevron's side (<see cref="ChevronSize" />): a narrower lead could
    ///     show no more than a fragment of its ellipsis.
    /// </param>
    /// <returns>
    ///     What the trail leaves of the text width, less <see cref="SegmentSpacing" /> when the trail takes any; zero,
    ///     which leaves the lead out, when that is less than the minimum.
    /// </returns>
    public static double CollapsedLeadWidth(double textWidth, double collapsedTrailWidth, double minimumWidth)
    {
        var remainder = textWidth - collapsedTrailWidth - (collapsedTrailWidth > 0 ? SegmentSpacing : 0);
        return remainder < minimumWidth ? 0 : remainder;
    }

    /// <summary>Gets the width a strip whose text fits lays its lead out at, from the start of the text.</summary>
    /// <param name="freeTextWidth">The free text width (<see cref="FreeTextWidth" />).</param>
    /// <param name="trailWidth">The trail's natural width; zero for an absent or empty trail.</param>
    /// <returns>
    ///     The free width less the trail and <see cref="SegmentSpacing" />, at least zero: the lead keeps the line's
    ///     spare width and the trail the spacing, so neither is laid out at exactly its own rounded width.
    /// </returns>
    public static double FittingLeadWidth(double freeTextWidth, double trailWidth)
    {
        return Math.Max(0, freeTextWidth - (trailWidth > 0 ? trailWidth + SegmentSpacing : 0));
    }

    /// <summary>Gets the height of a strip that shows one line, with or without its chevron.</summary>
    /// <param name="lineHeight">The height of one line of the strip's text.</param>
    /// <param name="chevronSize">The chevron's side (<see cref="ChevronSize" />).</param>
    /// <returns>
    ///     The line with twice <see cref="VerticalPadding" />, or the chevron's side when that is taller.
    /// </returns>
    public static double OneLineHeight(double lineHeight, double chevronSize)
    {
        return Math.Max(lineHeight + 2 * VerticalPadding, chevronSize);
    }

    /// <summary>Gets the height an expanded strip may take over a stage.</summary>
    /// <param name="stageHeight">The stage's height basis; positive infinity gives positive infinity.</param>
    /// <returns><see cref="MaximumExpandedShare" /> of the stage's height.</returns>
    public static double ExpandedHeightLimit(double stageHeight)
    {
        return MaximumExpandedShare * stageHeight;
    }

    /// <summary>Gets how many lines an expanded strip may show under a height limit.</summary>
    /// <param name="heightLimit">The strip's height limit (<see cref="ExpandedHeightLimit" />).</param>
    /// <param name="lineHeight">The height of one line of the strip's text.</param>
    /// <returns>
    ///     Zero, which means no limit, for an infinite height limit; one when the line height is not positive;
    ///     otherwise the whole lines that fit inside the limit less twice <see cref="VerticalPadding" />, at least one.
    /// </returns>
    public static int ExpandedLines(double heightLimit, double lineHeight)
    {
        if (double.IsPositiveInfinity(heightLimit))
        {
            return 0;
        }

        return lineHeight > 0 ? WholeLines(heightLimit - 2 * VerticalPadding, lineHeight) : 1;
    }

    /// <summary>Gets how many lines an expanded strip's trail may take.</summary>
    /// <param name="expandedLines">The strip's line count (<see cref="ExpandedLines" />); zero for no limit.</param>
    /// <returns>
    ///     Zero, which means no limit, for zero; otherwise every line but the one the lead keeps, at least one.
    /// </returns>
    public static int ExpandedTrailLines(int expandedLines)
    {
        return expandedLines == 0 ? 0 : Math.Max(1, expandedLines - 1);
    }

    /// <summary>Gets how many lines an expanded strip's lead may take in what its trail leaves of the limit.</summary>
    /// <param name="heightLimit">The strip's height limit (<see cref="ExpandedHeightLimit" />).</param>
    /// <param name="lineHeight">The height of one line of the strip's text.</param>
    /// <param name="trailHeight">The height the trail took; zero without a trail.</param>
    /// <returns>
    ///     Zero, which means no limit, for an infinite height limit; one when the line height is not positive;
    ///     otherwise the whole lines that fit inside the limit less twice <see cref="VerticalPadding" /> and the
    ///     trail's height, at least one.
    /// </returns>
    public static int ExpandedLeadLines(double heightLimit, double lineHeight, double trailHeight)
    {
        if (double.IsPositiveInfinity(heightLimit))
        {
            return 0;
        }

        return lineHeight > 0 ? WholeLines(heightLimit - 2 * VerticalPadding - trailHeight, lineHeight) : 1;
    }

    /// <summary>Gets the size a stage measures its strips on, in one dimension.</summary>
    /// <param name="available">The stage's constraint, possibly positive infinity.</param>
    /// <param name="lastArranged">The stage's last arranged size, or null before its first arrange.</param>
    /// <param name="desired">The desired size of the viewport the stage measures as.</param>
    /// <returns>The constraint when it is finite, else the last arranged size, else the desired size.</returns>
    public static double LayoutBasis(double available, double? lastArranged, double desired)
    {
        if (double.IsFinite(available))
        {
            return available;
        }

        return lastArranged ?? desired;
    }

    /// <summary>Gets whether an arranged size corrects a basis that an unbounded measure had to guess.</summary>
    /// <param name="available">The constraint of the measure the basis came from.</param>
    /// <param name="basis">The basis that measure used (<see cref="LayoutBasis" />).</param>
    /// <param name="arranged">The size the stage was then arranged at.</param>
    /// <returns>
    ///     True only when the constraint was positive infinity and the arranged size differs from the basis by more
    ///     than <see cref="RemeasureTolerance" />; a finite constraint is never corrected from arrange.
    /// </returns>
    public static bool NeedsRemeasure(double available, double basis, double arranged)
    {
        return double.IsPositiveInfinity(available) && Math.Abs(arranged - basis) > RemeasureTolerance;
    }

    /// <summary>Gets whether a strip's chevron points down: where the strip will move when it is pressed.</summary>
    /// <param name="bottomEdge">Whether the strip lies along the bottom edge and grows upward.</param>
    /// <param name="expanded">Whether the strip is expanded.</param>
    /// <returns>
    ///     True (a down chevron) for a collapsed top strip, which grows down, and an expanded bottom strip, which
    ///     collapses down; false (an up chevron) otherwise.
    /// </returns>
    public static bool ChevronPointsDown(bool bottomEdge, bool expanded)
    {
        return bottomEdge == expanded;
    }

    /// <summary>Counts the whole lines of one height that fit in another, at least one.</summary>
    /// <param name="height">The height to fill.</param>
    /// <param name="lineHeight">The positive height of one line.</param>
    /// <returns>The whole lines, from one to <see cref="int.MaxValue" />.</returns>
    private static int WholeLines(double height, double lineHeight)
    {
        return (int)Math.Clamp(Math.Floor(height / lineHeight), 1, int.MaxValue);
    }
}
