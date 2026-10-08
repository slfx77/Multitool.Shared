// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Maps;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Reports a selection change in either view of a <see cref="WorldViewerHost" />, by element identity.</summary>
/// <remarks>
///     <see cref="ElementId" /> is the identity shared by an entry's map markers and scene instances, so a consumer
///     reacts the same way to a pick in 2D or 3D. <see cref="Target" /> is the exact occurrence in the reporting view's
///     own inspection domain; a map cell has a target but no element identity.
/// </remarks>
public sealed class WorldViewerSelectionEventArgs : EventArgs
{
    /// <summary>Retains the selection.</summary>
    /// <param name="entry">The open entry.</param>
    /// <param name="mode">The view that reported the selection.</param>
    /// <param name="elementId">The selected element's full identity, or null.</param>
    /// <param name="target">The selected occurrence in the view's domain, or null.</param>
    /// <param name="details">The consumer's description of the selection, or null.</param>
    /// <param name="origin">What changed the selection; a 3D pick reports <see cref="MapSelectionOrigin.Click" />.</param>
    /// <exception cref="ArgumentNullException">The entry is null.</exception>
    public WorldViewerSelectionEventArgs(WorldEntry entry, WorldViewerMode mode, ulong? elementId,
        InspectionTarget? target, MapInspectionDetails? details, MapSelectionOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
        Mode = mode;
        ElementId = elementId;
        Target = target;
        Details = details;
        Origin = origin;
    }

    /// <summary>Gets the open entry.</summary>
    public WorldEntry Entry { get; }

    /// <summary>Gets the view that reported the selection.</summary>
    public WorldViewerMode Mode { get; }

    /// <summary>Gets the selected element's full identity, or null for no selection or a non-element target.</summary>
    public ulong? ElementId { get; }

    /// <summary>Gets the selected occurrence in the reporting view's inspection domain, or null.</summary>
    public InspectionTarget? Target { get; }

    /// <summary>Gets the consumer's description of the selection, or null when it supplies none.</summary>
    public MapInspectionDetails? Details { get; }

    /// <summary>Gets what changed the selection.</summary>
    public MapSelectionOrigin Origin { get; }
}
