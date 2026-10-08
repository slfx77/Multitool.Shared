// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Reports that a <see cref="WorldViewerHost" /> opened another catalog entry or closed its entry.</summary>
public sealed class WorldEntryChangedEventArgs : EventArgs
{
    /// <summary>Retains the change.</summary>
    /// <param name="entry">The entry now open, or null when the host shows no entry.</param>
    /// <param name="previous">The entry open before, or null.</param>
    /// <param name="mode">The view the new entry opens in.</param>
    public WorldEntryChangedEventArgs(WorldEntry? entry, WorldEntry? previous, WorldViewerMode mode)
    {
        Entry = entry;
        Previous = previous;
        Mode = mode;
    }

    /// <summary>Gets the entry now open, or null when the host shows no entry.</summary>
    public WorldEntry? Entry { get; }

    /// <summary>Gets the entry open before the change, or null.</summary>
    public WorldEntry? Previous { get; }

    /// <summary>Gets the view the entry opens in; its documents may still be loading.</summary>
    public WorldViewerMode Mode { get; }
}
