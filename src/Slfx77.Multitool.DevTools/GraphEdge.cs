namespace Slfx77.Multitool.DevTools;

/// <summary>Identifies a resolved or explicitly unresolved dependency edge.</summary>
public sealed record GraphEdge(string From, string To, string Kind, string Resolution, string? Detail = null);
