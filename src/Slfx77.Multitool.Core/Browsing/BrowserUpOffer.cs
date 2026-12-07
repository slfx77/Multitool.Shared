// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Where Up one level goes from the level a browser shows, decided by <see cref="BrowserLevels.Offer{TNode}" />.</summary>
/// <typeparam name="TNode">The application's own browse node.</typeparam>
/// <param name="Destination">The level Up shows next, or null at the root of what was opened.</param>
/// <param name="DestinationName">That level's display name for the Up tooltip and help text, or null with no destination.</param>
public sealed record BrowserUpOffer<TNode>(TNode? Destination, string? DestinationName) where TNode : class
{
    /// <summary>Whether Up one level can act.</summary>
    public bool CanGoUp => Destination is not null;
}
