namespace Slfx77.Multitool.DevTools;

/// <summary>Records an excluded source or directory without presenting it as reviewed.</summary>
public sealed record ExcludedSource(string Path, string Kind, string Reason);
