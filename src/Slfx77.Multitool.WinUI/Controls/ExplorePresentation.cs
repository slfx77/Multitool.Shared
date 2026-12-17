namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Identifies a pane and its optional presentation variant without identifying or owning an asset source.</summary>
/// <param name="PaneId">An invariant identity registered with the same shell.</param>
/// <param name="Variant">An opaque application-owned presentation value, or null for the pane's ordinary view.</param>
public sealed record ExplorePresentation(string PaneId, string? Variant = null);
