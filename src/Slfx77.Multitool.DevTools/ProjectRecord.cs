namespace Slfx77.Multitool.DevTools;

/// <summary>Identifies one evaluated project framework and its source count.</summary>
public sealed record ProjectRecord(string Id, string Path, string Framework, int SourceFiles);
