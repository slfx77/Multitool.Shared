namespace Slfx77.Multitool.DevTools;

/// <summary>Contains an evaluated first-party method inventory and its coverage limitations.</summary>
public sealed record SourceInventory
{
    /// <summary>Gets the artifact schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the absolute root analyzed for this artifact.</summary>
    public string RepositoryRoot { get; init; } = "";

    /// <summary>Gets the analyzer package version used for this artifact.</summary>
    public string ToolVersion { get; init; } = "";

    /// <summary>Gets whether source evaluation and authored callable discovery completed without coverage errors.</summary>
    public bool Complete { get; init; }

    /// <summary>Gets evaluation failures and static-resolution limitations.</summary>
    public List<string> Diagnostics { get; init; } = [];

    /// <summary>Gets explicitly excluded sources, directories, and partial-type exceptions.</summary>
    public List<ExcludedSource> Exclusions { get; init; } = [];

    /// <summary>Gets evaluated managed project/framework pairs.</summary>
    public List<ProjectRecord> Projects { get; init; } = [];

    /// <summary>Gets authored callable records without fabricated complexity claims.</summary>
    public List<MethodRecord> Methods { get; init; } = [];

    /// <summary>Gets documentation and partial-type findings.</summary>
    public List<AuditIssue> AuditIssues { get; init; } = [];

    /// <summary>Gets unique dependency graph nodes.</summary>
    public List<GraphNode> Nodes { get; init; } = [];

    /// <summary>Gets direct static dependency edges and their resolution status.</summary>
    public List<GraphEdge> Edges { get; init; } = [];
}
