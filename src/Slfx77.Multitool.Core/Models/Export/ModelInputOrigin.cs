namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Distinguishes direct files from metadata-expanded directory files and container occurrences.</summary>
public enum ModelInputOrigin
{
    /// <summary>A directly named physical model file, eligible for an exact single-file output target.</summary>
    NamedFile,

    /// <summary>A file whose output mirrors its path beneath a directory input.</summary>
    DirectoryFile,

    /// <summary>An occurrence whose output retains the container stem and complete entry filename.</summary>
    ContainerEntry
}
