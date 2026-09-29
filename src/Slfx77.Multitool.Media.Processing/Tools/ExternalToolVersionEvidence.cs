namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Identifies the metadata source used for an external executable's reported version.</summary>
public enum ExternalToolVersionEvidence
{
    /// <summary>No metadata reader was requested.</summary>
    None,

    /// <summary>A Windows PE file-version resource; this is not a runtime observation.</summary>
    FileVersionResource,

    /// <summary>A numeric installation resource directory; this is not a runtime observation.</summary>
    AdjacentVersionDirectory
}
