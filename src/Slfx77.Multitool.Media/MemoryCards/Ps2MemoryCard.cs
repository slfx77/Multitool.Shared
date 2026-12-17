namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>A PlayStation 2 memory card stored as one image, with or without error-correction codes.</summary>
public sealed class Ps2MemoryCard : IMemoryCard
{
    private readonly Ps2CardImage _image;

    private Ps2MemoryCard(Ps2CardImage image, IReadOnlyList<MemoryCardSave> saves)
    {
        _image = image;
        Saves = saves;
    }

    /// <inheritdoc />
    public IReadOnlyList<MemoryCardSave> Saves { get; }

    /// <inheritdoc />
    public void Dispose() => _image.Dispose();

    /// <summary>Opens a card image.</summary>
    /// <param name="path">The image.</param>
    /// <param name="cancellationToken">Cancels the reading of the card's folders.</param>
    /// <returns>The card, which the caller closes.</returns>
    /// <remarks>A save whose folder is broken stays in the list, marked as damaged.</remarks>
    /// <exception cref="InvalidDataException">The file is not a formatted card, or its root folder is broken.</exception>
    /// <exception cref="IOException">The image cannot be read.</exception>
    public static Ps2MemoryCard Open(string path, CancellationToken cancellationToken = default)
    {
        var image = Ps2CardImage.Open(path, cancellationToken);
        try
        {
            // The root folder's first record is the folder itself, whose length is the number of records.
            var count = ReadFolder(image, image.RootCluster, 1)[0].Length;
            var saves = new List<MemoryCardSave>();
            foreach (var folder in ReadFolder(image, image.RootCluster, count).Where(static entry => entry.IsFolder))
            {
                cancellationToken.ThrowIfCancellationRequested();
                saves.Add(ReadSave(image, folder));
            }

            return new Ps2MemoryCard(image, saves);
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private static MemoryCardSave ReadSave(Ps2CardImage image, Ps2CardEntry folder)
    {
        try
        {
            var files = ReadFolder(image, folder.Cluster, folder.Length).Where(static entry => entry.IsFile)
                .Select(entry => new ImageFile(image, entry)).ToArray<MemoryCardFile>();
            return new MemoryCardSave(folder.Name, files, folder.Created, folder.Modified);
        }
        catch (InvalidDataException)
        {
            return new MemoryCardSave(folder.Name, [], folder.Created, folder.Modified, true);
        }
    }

    private static Ps2CardEntry[] ReadFolder(Ps2CardImage image, uint cluster, uint count)
    {
        var length = (long)count * Ps2CardEntry.Bytes;
        var data = image.Read(image.Chain(cluster, length), (int)length);
        var entries = new Ps2CardEntry[count];
        for (var entry = 0; entry < entries.Length; entry++)
        {
            entries[entry] = Ps2CardEntry.Read(data.AsSpan(entry * Ps2CardEntry.Bytes, Ps2CardEntry.Bytes));
        }

        return entries;
    }

    private sealed class ImageFile(Ps2CardImage image, Ps2CardEntry entry)
        : MemoryCardFile(entry.Name, entry.Length, entry.Created, entry.Modified)
    {
        public override IReadOnlyList<int> FindDamagedPages()
        {
            var damaged = new List<int>();
            Read(damaged);
            // Pages behind the file's end belong to it but hold none of it.
            damaged.RemoveAll(page => (long)page * image.PageBytes >= Length);
            return damaged;
        }

        private protected override byte[] ReadAll() => Read(null);

        private byte[] Read(List<int>? damaged) => image.Read(image.Chain(entry.Cluster, Length), (int)Length, damaged);
    }
}
