namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Opens a memory card of any supported kind.</summary>
public static class MemoryCard
{
    /// <summary>Opens a card by what it holds, not by its name.</summary>
    /// <param name="path">
    ///     A PlayStation 2 card image with or without error-correction codes, a PCSX2 folder card, or a raw PlayStation card
    ///     image (<c>.mcr</c>, <c>.mcd</c>).
    /// </param>
    /// <param name="cancellationToken">Cancels the reading of the card's lists.</param>
    /// <returns>The card, which the caller closes.</returns>
    /// <exception cref="InvalidDataException">The path is not a card this reader knows, or the card is not formatted.</exception>
    /// <exception cref="IOException">The card cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The caller cannot read the card.</exception>
    public static IMemoryCard Open(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Directory.Exists(path))
        {
            return Ps2FolderMemoryCard.Open(path, cancellationToken);
        }

        return Ps1MemoryCard.IsCard(path)
            ? Ps1MemoryCard.Open(path, cancellationToken)
            : Ps2MemoryCard.Open(path, cancellationToken);
    }
}
