namespace Slfx77.Multitool.DevTools;

/// <summary>Names one layer of an ordered source layering and the paths that belong to it.</summary>
/// <param name="Name">The layer's reported name.</param>
/// <param name="Paths">Repository-relative <see cref="PathGlob" /> patterns whose files belong to this layer.</param>
/// <param name="IsolatePeers">
///     Whether two different patterns of this layer may depend on one another. Game adapters are the case this
///     exists for: they sit at one rank but are siblings, and one reaching into another is the defect the rank
///     comparison alone cannot see.
/// </param>
public sealed record LayerRule(string Name, string[] Paths, bool IsolatePeers = false);
