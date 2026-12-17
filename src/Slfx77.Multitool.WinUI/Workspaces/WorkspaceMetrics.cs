// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The one grid behind every workspace page: bars, insets and gaps in effective pixels.</summary>
public static class WorkspaceMetrics
{
    /// <summary>Height of a pane's title or tab bar, its divider included, so neighboring bars end on one line.</summary>
    public const double BarHeight = 44;

    /// <summary>Distance from a pane's edge to its controls and text.</summary>
    public const double Inset = 12;

    /// <summary>Height of a one-line button, list or text box.</summary>
    public const double ControlHeight = 32;

    /// <summary>Height of a side panel group's heading.</summary>
    public const double SectionHeight = 40;

    /// <summary>Gap between neighboring controls.</summary>
    public const double Gap = 6;

    /// <summary>Width left by a folded pane: its fold button.</summary>
    public const double FoldedWidth = 38;
}
