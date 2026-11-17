namespace Slfx77.Multitool.Media.Discs;

/// <summary>Describes one file using its authored DOS short alias and declared byte length.</summary>
/// <param name="Name">The decoded short alias, including its optional extension.</param>
/// <param name="Directory">The slash-separated parent aliases, or an empty string for the root.</param>
/// <param name="Length">The declared payload length, excluding allocation slack.</param>
/// <param name="FirstCluster">The first data cluster, or zero for an empty file.</param>
public sealed record Fat12Entry(string Name, string Directory, long Length, int FirstCluster)
{
    /// <summary>Gets the catalog-relative path without applying host filesystem path rules.</summary>
    public string FullName => string.IsNullOrEmpty(Directory) ? Name : $"{Directory}/{Name}";
}
