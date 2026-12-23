// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>A tab of the <see cref="WorldViewerHost" />'s side panel, as in the World tab's right panel.</summary>
/// <remarks>
///     The panel shows its tabs in the order every application's Maps page shows them: Settings, Filters, Performance,
///     Inspection and Export. Filters and Performance are the application's own and have no tab while it offers nothing
///     for them.
/// </remarks>
public enum WorldViewerPanelSlot
{
    /// <summary>View settings: the generic map layer settings or the 3D camera settings, then consumer content.</summary>
    Settings,

    /// <summary>The selected object or cell: the shared inspection card, or consumer content.</summary>
    Inspection,

    /// <summary>Export of the active view: consumer content until the shared export slices arrive.</summary>
    Export,

    /// <summary>Which categories the view draws: consumer content only; the tab is shown while there is some.</summary>
    Filters,

    /// <summary>Drawing cost and limits of the view: consumer content only; the tab is shown while there is some.</summary>
    Performance
}
