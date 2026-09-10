using System.Text.Json.Serialization;

namespace Slfx77.Multitool.DevTools;

/// <summary>Records an excluded source or directory without presenting it as reviewed.</summary>
/// <param name="Path">Repository-relative excluded input or ownership boundary.</param>
/// <param name="Kind">Machine-readable exclusion classification.</param>
/// <param name="Reason">The specific coverage or ownership limitation.</param>
public sealed record ExcludedSource(string Path, string Kind, string Reason)
{
    /// <summary>Gets the optional SHA-256 of exact bytes used for an explicit semantic-only source input.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SourceHash { get; init; }
}
