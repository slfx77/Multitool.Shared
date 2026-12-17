namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>A PlayStation 2 memory card that the PCSX2 emulator keeps as ordinary folders, one for each save.</summary>
public sealed class Ps2FolderMemoryCard : IMemoryCard
{
    private const string Superblock = "_pcsx2_superblock";

    private Ps2FolderMemoryCard(IReadOnlyList<MemoryCardSave> saves) => Saves = saves;

    /// <inheritdoc />
    public IReadOnlyList<MemoryCardSave> Saves { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        // Each file is opened only while it is read.
    }

    /// <summary>Opens a folder card.</summary>
    /// <param name="path">The card's folder.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    /// <returns>The card.</returns>
    /// <remarks>
    ///     The emulator's own index gives the dates and the order of a save's files. Without it, or for what it leaves out,
    ///     the dates are null and the files follow by name. The saves are listed by name.
    /// </remarks>
    /// <exception cref="InvalidDataException">The folder is not such a card.</exception>
    /// <exception cref="IOException">The folder cannot be read.</exception>
    public static Ps2FolderMemoryCard Open(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(Path.Combine(path, Superblock)))
        {
            throw new InvalidDataException("The folder is not a formatted PCSX2 memory card.");
        }

        var saves = new List<MemoryCardSave>();
        foreach (var folder in Directory.EnumerateDirectories(path).Order(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = Ps2FolderCardIndex.Read(folder);
            var files = Directory.EnumerateFiles(folder)
                .Where(static file => Path.GetFileName(file) != Ps2FolderCardIndex.FileName)
                .Select(file => (File: file, Facts: index.Of(Path.GetFileName(file))))
                .OrderBy(static file => file.Facts.Order).ThenBy(static file => file.File, StringComparer.Ordinal)
                .Select(static file => new HostFile(file.File, file.Facts)).ToArray<MemoryCardFile>();
            var own = index.Of(Ps2FolderCardIndex.FolderItself);
            saves.Add(new MemoryCardSave(Path.GetFileName(folder), files, own.Created, own.Modified));
        }

        return new Ps2FolderMemoryCard(saves);
    }

    private sealed class HostFile(string path, Ps2FolderCardIndex.Facts facts)
        : MemoryCardFile(Path.GetFileName(path), new FileInfo(path).Length, facts.Created, facts.Modified)
    {
        private protected override byte[] ReadAll() => File.ReadAllBytes(path);
    }
}
