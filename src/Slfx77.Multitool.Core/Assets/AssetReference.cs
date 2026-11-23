using System.Text;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Assets;

/// <summary>Identifies an asset by source, original virtual path and optional exact source occurrence.</summary>
public sealed record AssetReference
{
    /// <summary>Creates an asset identity with a normalized source-relative path.</summary>
    /// <param name="sourceId">The owning source's stable identity.</param>
    /// <param name="path">The virtual path, including any container/resource identity.</param>
    public AssetReference(string sourceId, string path) : this(sourceId, path, null)
    {
    }

    /// <summary>Creates an exact occurrence while preserving the original source-relative path.</summary>
    /// <param name="sourceId">The owning source's stable identity.</param>
    /// <param name="path">The virtual path, normalized using the existing path rules.</param>
    /// <param name="occurrenceId">An opaque source-defined occurrence token, or null for a legacy path reference.</param>
    /// <exception cref="ArgumentException">The source or supplied occurrence is blank, or the path is invalid.</exception>
    /// <remarks>The token is preserved exactly. It is not a filename, content hash, display label or source generation.</remarks>
    [JsonConstructor]
    public AssetReference(string sourceId, string path, string? occurrenceId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        SourceId = sourceId;
        Path = AssetPath.Normalize(path);
        if (occurrenceId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(occurrenceId);
        }

        OccurrenceId = occurrenceId;
    }

    /// <summary>The source identity.</summary>
    public string SourceId { get; }

    /// <summary>The slash-separated relative virtual path.</summary>
    public string Path { get; }

    /// <summary>The exact source-defined occurrence token, independent of path spelling and source lifetime.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OccurrenceId { get; }

    /// <summary>Retains the legacy diagnostic text for path references and identifies explicit occurrences when present.</summary>
    /// <param name="builder">The record formatter's destination.</param>
    /// <returns>True because source and path members were appended.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("SourceId = ").Append(SourceId).Append(", Path = ").Append(Path);
        if (OccurrenceId is not null)
        {
            builder.Append(", OccurrenceId = ").Append(OccurrenceId);
        }

        return true;
    }
}
