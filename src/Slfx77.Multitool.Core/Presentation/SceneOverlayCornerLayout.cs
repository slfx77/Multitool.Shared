// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Where a scene preview's on-picture commands lie: over the viewport's top right corner, below the Statistics
///     strip, in device-independent pixels (DIPs).
/// </summary>
/// <remarks>
///     The Statistics strip spans the viewport's top edge and shows its chevron at the right end, so the commands start
///     <see cref="Margin" /> below the strip's shown height: they move down when the strip expands and up to
///     <see cref="Margin" /> from the top edge when it hides. They keep <see cref="Margin" /> from the viewport's right
///     edge and end <see cref="Margin" /> above the controls help strip along the bottom edge, so they are cut off
///     rather than laid over a strip when the strips leave too little room. Sizes are finite and a negative size counts
///     as zero. No WinUI type is used, so these rules are tested without a window.
/// </remarks>
public static class SceneOverlayCornerLayout
{
    /// <summary>
    ///     The space between the commands and the viewport's left and right edges, and between them and each strip.
    /// </summary>
    public const double Margin = 8;

    /// <summary>Gets the width the commands are measured in: the viewport's width less the margin on both sides.</summary>
    /// <param name="stageWidth">The viewport's width.</param>
    /// <returns>The width less twice <see cref="Margin" />, at least zero.</returns>
    public static double AvailableWidth(double stageWidth)
    {
        return Math.Max(0, stageWidth - 2 * Margin);
    }

    /// <summary>Gets the width the commands take.</summary>
    /// <param name="stageWidth">The viewport's width.</param>
    /// <param name="desiredWidth">The width the commands ask for.</param>
    /// <returns>The desired width, at most <see cref="AvailableWidth" />.</returns>
    public static double Width(double stageWidth, double desiredWidth)
    {
        return Math.Min(Math.Max(0, desiredWidth), AvailableWidth(stageWidth));
    }

    /// <summary>Gets the commands' left edge, which keeps their right edge the margin inside the viewport's.</summary>
    /// <param name="stageWidth">The viewport's width.</param>
    /// <param name="width">The width the commands take (<see cref="Width" />).</param>
    /// <returns>The viewport's width less <see cref="Margin" /> and the commands' width, at least zero.</returns>
    public static double Left(double stageWidth, double width)
    {
        return Math.Max(0, stageWidth - Margin - Math.Max(0, width));
    }

    /// <summary>Gets the commands' top edge: the margin below the Statistics strip.</summary>
    /// <param name="statisticsHeight">The height the Statistics strip shows at; zero while it is hidden.</param>
    /// <returns>The strip's height plus <see cref="Margin" />.</returns>
    public static double Top(double statisticsHeight)
    {
        return Math.Max(0, statisticsHeight) + Margin;
    }

    /// <summary>Gets the height the commands take between the two strips.</summary>
    /// <param name="stageHeight">The viewport's height.</param>
    /// <param name="statisticsHeight">The height the Statistics strip shows at; zero while it is hidden.</param>
    /// <param name="controlsHelpHeight">The height the controls help strip shows at; zero while it is hidden.</param>
    /// <param name="desiredHeight">The height the commands ask for.</param>
    /// <returns>
    ///     The desired height, at most what lies between <see cref="Top" /> and <see cref="Margin" /> above the
    ///     controls help strip; zero when the strips leave no room.
    /// </returns>
    public static double Height(double stageHeight, double statisticsHeight, double controlsHelpHeight,
        double desiredHeight)
    {
        var room = stageHeight - Top(statisticsHeight) - Math.Max(0, controlsHelpHeight) - Margin;
        return Math.Min(Math.Max(0, desiredHeight), Math.Max(0, room));
    }
}
