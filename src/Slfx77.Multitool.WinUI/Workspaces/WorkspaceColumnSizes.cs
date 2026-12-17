// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Starting and minimum pane widths of a page, in effective pixels.</summary>
/// <param name="List">The list's starting width.</param>
/// <param name="Panel">The side panel's starting width.</param>
/// <param name="ListMinimum">The narrowest usable list.</param>
/// <param name="MainMinimum">The width the main pane always keeps.</param>
/// <param name="PanelMinimum">The narrowest usable side panel.</param>
/// <param name="Main">The main pane's starting width when all panes share a wider window in proportion, or null when only the main pane grows.</param>
/// <param name="ListMaximum">The width at which the list stops growing with the window, or null for no limit. Dragging its divider can still go past it.</param>
/// <param name="PanelMaximum">The same limit for the side panel.</param>
/// <param name="PanelBelow">The page width under which the side panel stands below the main pane, or null when it always stays beside it. Works together with <paramref name="Main" />.</param>
public sealed record WorkspaceColumnSizes(double List = 280, double Panel = 340, double ListMinimum = 180,
    double MainMinimum = 300, double PanelMinimum = 220, double? Main = null,
    double? ListMaximum = null, double? PanelMaximum = null, double? PanelBelow = null);
