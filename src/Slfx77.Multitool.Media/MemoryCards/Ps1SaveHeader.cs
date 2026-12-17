namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>What the first bytes of a PlayStation save say about it.</summary>
/// <param name="Title">The title.</param>
/// <param name="Blocks">How many 8 KB blocks the save says it takes.</param>
/// <param name="IconFrames">How many pictures its icon has, 1 to 3.</param>
public sealed record Ps1SaveHeader(string Title, int Blocks, int IconFrames)
{
    internal const int Bytes = 128;
    private const int TitleOffset = 4;
    private const int TitleBytes = 64;

    /// <summary>Reads the header of a PlayStation save.</summary>
    /// <param name="file">The save, or at least its first 128 bytes.</param>
    /// <returns>The facts, or null when the file is not a PlayStation save.</returns>
    public static Ps1SaveHeader? TryRead(ReadOnlySpan<byte> file) =>
        file.Length >= Bytes && file.StartsWith("SC"u8) && file[2] is >= 0x11 and <= 0x13
            ? new Ps1SaveHeader(MemoryCardText.Title(file.Slice(TitleOffset, TitleBytes)), file[3], file[2] - 0x10)
            : null;
}
