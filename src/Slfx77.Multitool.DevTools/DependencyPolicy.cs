namespace Slfx77.Multitool.DevTools;

/// <summary>Describes exact central package versions selected by a shared policy revision.</summary>
public sealed record DependencyPolicy
{
    /// <summary>Gets the dependency policy schema revision.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Gets the immutable policy revision selected by a consumer.</summary>
    public string Version { get; init; } = "";

    /// <summary>Gets exact package identifiers and literal versions managed by this policy.</summary>
    public Dictionary<string, string> Packages { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}
