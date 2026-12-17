namespace Slfx77.Multitool.DevTools;

/// <summary>Defines explicit source boundaries and reviewed exclusions for a repository.</summary>
public sealed record SourcePolicy
{
    /// <summary>Gets the supported policy schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the repository-relative directories containing managed projects.</summary>
    public string[] SourceRoots { get; init; } = ["src", "tests", "tools"];

    /// <summary>
    ///     Gets explicit repository-relative projects used only for source-based semantic binding, never authored-body
    ///     coverage.
    /// </summary>
    public string[] SemanticReferenceProjects { get; init; } = [];

    /// <summary>Gets exclusions with an explicit ownership or generation reason.</summary>
    public SourceExclusion[] Exclusions { get; init; } = [];
}
