namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>One file of a save.</summary>
/// <remarks>Files on a card are small, so opening one reads all of it.</remarks>
public abstract class MemoryCardFile
{
    /// <summary>Describes a file.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="length">The file's length in bytes.</param>
    /// <param name="created">When the file was made, or null when the card does not say.</param>
    /// <param name="modified">When the file last changed, or null when the card does not say.</param>
    private protected MemoryCardFile(string name, long length, DateTimeOffset? created, DateTimeOffset? modified)
    {
        Name = name;
        Length = length;
        Created = created;
        Modified = modified;
    }

    /// <summary>Gets the file's name.</summary>
    public string Name { get; }

    /// <summary>Gets the file's length in bytes.</summary>
    public long Length { get; }

    /// <summary>Gets when the file was made, or null when the card does not say.</summary>
    public DateTimeOffset? Created { get; }

    /// <summary>Gets when the file last changed, or null when the card does not say.</summary>
    public DateTimeOffset? Modified { get; }

    /// <summary>Reads the file.</summary>
    /// <returns>A read-only stream over the file's bytes, independent of the card.</returns>
    /// <exception cref="InvalidDataException">The card's records of where the file lies are broken.</exception>
    /// <exception cref="IOException">The card cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public Stream OpenRead() => new MemoryStream(ReadAll(), false);

    /// <summary>Finds the pages of the file whose error-correction code does not match them.</summary>
    /// <returns>The page numbers within the file, from zero. Always empty for a card stored without the codes.</returns>
    /// <remarks>The file can still be read; its bytes are given as they are, without correction.</remarks>
    /// <exception cref="InvalidDataException">The card's records of where the file lies are broken.</exception>
    /// <exception cref="IOException">The card cannot be read.</exception>
    /// <exception cref="ObjectDisposedException">The card has been closed.</exception>
    public virtual IReadOnlyList<int> FindDamagedPages() => [];

    /// <summary>Reads the file's exact bytes.</summary>
    private protected abstract byte[] ReadAll();
}
