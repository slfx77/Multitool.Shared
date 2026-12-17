namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Expands the 16-bit colors both consoles use: five bits each of red, green and blue, red lowest.</summary>
internal static class MemoryCardColor
{
    /// <summary>Writes one color as four bytes.</summary>
    internal static void Write(ushort color, Span<byte> rgba, byte alpha)
    {
        rgba[0] = Expand(color & 31);
        rgba[1] = Expand((color >> 5) & 31);
        rgba[2] = Expand((color >> 10) & 31);
        rgba[3] = alpha;
    }

    private static byte Expand(int value) => (byte)((value << 3) | (value >> 2));
}
