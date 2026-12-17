// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>What an asset tree's Up one level does now, decided by <see cref="BrowserTreeUp.Choose{TNode}" />.</summary>
/// <typeparam name="TNode">The application's own browse node.</typeparam>
/// <param name="Enabled">Whether Up one level can act.</param>
/// <param name="Destination">
///     The level it shows next; null when it leaves the opened container (enabled) or does nothing (disabled).
/// </param>
/// <param name="DestinationName">The place it goes to, for the tooltip and help text, or null when it does nothing.</param>
public sealed record BrowserTreeUpChoice<TNode>(bool Enabled, TNode? Destination, string? DestinationName)
    where TNode : class
{
    /// <summary>Whether Up one level leaves the opened container for the folder it was opened from.</summary>
    public bool LeavesContainer => Enabled && Destination is null;
}
