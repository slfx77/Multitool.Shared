namespace Slfx77.Multitool.DevTools;

/// <summary>Records why a repository-relative subtree or file is excluded.</summary>
public sealed record SourceExclusion(string Path, string Kind, string Reason);
