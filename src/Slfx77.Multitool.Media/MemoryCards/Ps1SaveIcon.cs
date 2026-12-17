using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Reads the icon in the first bytes of a PlayStation save: one to three 16 by 16 pictures shown in turn.</summary>
public static class Ps1SaveIcon
{
    private const int Size = 16;
    private const int Colors = 16;
    private const int PaletteOffset = 0x60;
    private const int FrameBytes = Size * Size / 2;

    /// <summary>The most bytes of a save its icon reaches into.</summary>
    internal const int MaximumBytes = Ps1SaveHeader.Bytes + 3 * FrameBytes;

    /// <summary>Reads the icon of a PlayStation save.</summary>
    /// <param name="file">The save, or at least its first 512 bytes.</param>
    /// <returns>The pictures in the order they are shown, or none when the file is not a whole PlayStation save.</returns>
    public static IReadOnlyList<DecodedImage> Read(ReadOnlySpan<byte> file)
    {
        if (Ps1SaveHeader.TryRead(file) is not { } header || file.Length < Ps1SaveHeader.Bytes + header.IconFrames * FrameBytes)
        {
            return [];
        }

        Span<byte> palette = stackalloc byte[Colors * 4];
        for (var index = 0; index < Colors; index++)
        {
            // The console does not draw a color whose sixteen bits are all zero.
            var color = BinaryPrimitives.ReadUInt16LittleEndian(file[(PaletteOffset + index * 2)..]);
            MemoryCardColor.Write(color, palette[(index * 4)..], color == 0 ? (byte)0 : byte.MaxValue);
        }

        var frames = new DecodedImage[header.IconFrames];
        for (var frame = 0; frame < frames.Length; frame++)
        {
            var indices = file.Slice(Ps1SaveHeader.Bytes + frame * FrameBytes, FrameBytes);
            var pixels = new byte[Size * Size * 4];
            for (var pixel = 0; pixel < Size * Size; pixel++)
            {
                // Two pixels to a byte, the left one in the low half.
                var index = (indices[pixel / 2] >> (pixel % 2 * 4)) & 15;
                palette.Slice(index * 4, 4).CopyTo(pixels.AsSpan(pixel * 4));
            }

            frames[frame] = new DecodedImage(Size, Size, pixels);
        }

        return frames;
    }
}
