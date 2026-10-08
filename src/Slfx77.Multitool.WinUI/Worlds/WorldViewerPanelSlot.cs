// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>A tab of the <see cref="WorldViewerHost" />'s side panel, as in the World tab's right panel.</summary>
public enum WorldViewerPanelSlot
{
    /// <summary>View settings: the generic map layer settings or the 3D camera settings, then consumer content.</summary>
    Settings,

    /// <summary>The selected object or cell: the shared inspection card, or consumer content.</summary>
    Inspection,

    /// <summary>Export of the active view: consumer content until the shared export slices arrive.</summary>
    Export
}
