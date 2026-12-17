using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>What a PlayStation 2 save's <c>icon.sys</c> says about it.</summary>
/// <param name="Title">The title's one or two lines.</param>
/// <param name="ListIcon">The icon file shown in the list of saves.</param>
/// <param name="CopyIcon">The icon file shown while the save is copied.</param>
/// <param name="DeleteIcon">The icon file shown when the save is about to be deleted.</param>
public sealed record Ps2SaveIcon(IReadOnlyList<string> Title, string ListIcon, string CopyIcon, string DeleteIcon)
{
    private const int Bytes = 964;
    private const int TitleOffset = 0xC0;
    private const int TitleBytes = 68;
    private const int IconNameBytes = 64;

    /// <summary>Reads an <c>icon.sys</c> file.</summary>
    /// <param name="file">The whole file.</param>
    /// <returns>The facts, or null when the file is not an <c>icon.sys</c>.</returns>
    public static Ps2SaveIcon? TryRead(ReadOnlySpan<byte> file)
    {
        if (file.Length < Bytes || !file.StartsWith("PS2D"u8))
        {
            return null;
        }

        var title = file.Slice(TitleOffset, TitleBytes);
        int secondLine = BinaryPrimitives.ReadUInt16LittleEndian(file[6..]);
        var first = MemoryCardText.Title(secondLine < TitleBytes ? title[..secondLine] : title);
        var second = secondLine < TitleBytes ? MemoryCardText.Title(title[secondLine..]) : "";
        return new Ps2SaveIcon([.. new[] { first, second }.Where(static line => line.Length > 0)], IconName(file, 0),
            IconName(file, 1), IconName(file, 2));
    }

    private static string IconName(ReadOnlySpan<byte> file, int index) =>
        MemoryCardText.Name(file.Slice(TitleOffset + TitleBytes + index * IconNameBytes, IconNameBytes));
}
