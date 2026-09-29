namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Chooses a metadata reader without permitting execution of the candidate.</summary>
public enum ExternalToolVersionReaderProfile
{
    /// <summary>Does not read version metadata.</summary>
    None,

    /// <summary>Reads the executable's Windows PE file-version resource.</summary>
    FileVersionResource,

    /// <summary>Requires one numeric version directory adjacent to the executable.</summary>
    AdjacentVersionDirectory,

    /// <summary>Reads a PE resource on Windows and an adjacent version directory elsewhere.</summary>
    /// <remarks>On macOS an application's adjacent Contents/Resources directory is also considered.</remarks>
    FileVersionOrAdjacentVersionDirectory
}
