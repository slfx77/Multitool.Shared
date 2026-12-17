namespace Slfx77.Multitool.Media.Discs;

/// <summary>Describes one ISO9660 file without loading its payload.</summary>
/// <param name="Name">The ASCII file name with its version suffix and trailing dots removed.</param>
/// <param name="Directory">The slash-separated directory prefix, or an empty string for the root.</param>
/// <param name="Length">The exact payload length, excluding final-sector padding.</param>
/// <param name="Sector">The first logical 2048-byte sector in the image.</param>
public sealed record Iso9660Entry(string Name, string Directory, long Length, long Sector)
{
    /// <summary>Gets the slash-separated path within the image, without applying an output path policy.</summary>
    public string FullName => string.IsNullOrEmpty(Directory) ? Name : $"{Directory}/{Name}";
}
