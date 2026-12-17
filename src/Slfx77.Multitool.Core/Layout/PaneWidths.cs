// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Layout;

/// <summary>The widths of a page's side panes: a share of the window, with the main pane's minimum kept free.</summary>
public static class PaneWidths
{
    /// <summary>A pane's share of the window, within its bounds.</summary>
    /// <param name="available">The width all panes have together.</param>
    /// <param name="share">The pane's part of that width, from 0 through 1.</param>
    /// <param name="minimum">The narrowest usable pane.</param>
    /// <param name="maximum">The width at which the pane stops growing, or null for no limit.</param>
    /// <returns>The width in effective pixels.</returns>
    public static double Share(double available, double share, double minimum, double? maximum = null)
    {
        return Math.Max(minimum, Math.Min(available * share, maximum ?? double.PositiveInfinity));
    }

    /// <summary>Narrows the side panes until the main pane has its minimum: the list first, then the panel.</summary>
    /// <param name="available">The width all panes have together.</param>
    /// <param name="mainMinimum">The width the main pane always keeps.</param>
    /// <param name="list">The list's width and minimum.</param>
    /// <param name="panel">The side panel's width and minimum.</param>
    /// <returns>Both widths. Neither goes below its minimum, so a page that is too narrow still has to fold a pane.</returns>
    public static (double List, double Panel) Fit(double available, double mainMinimum, (double Width, double Minimum) list,
        (double Width, double Minimum) panel)
    {
        var over = Math.Max(0, list.Width + panel.Width + mainMinimum - available);
        var listGives = Math.Min(over, Math.Max(0, list.Width - list.Minimum));
        var panelGives = Math.Min(over - listGives, Math.Max(0, panel.Width - panel.Minimum));
        return (list.Width - listGives, panel.Width - panelGives);
    }
}
