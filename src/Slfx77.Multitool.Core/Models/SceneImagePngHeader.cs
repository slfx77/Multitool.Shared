using System.Buffers.Binary;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Reads dimensions for structural scene validation; full PNG admission belongs to the decoder.</summary>
internal static class SceneImagePngHeader
{
    /// <summary>Checks the PNG signature, IHDR identity and positive managed dimensions without decoding pixels.</summary>
    /// <param name="content">Borrowed encoded bytes whose ownership stays with the image.</param>
    /// <returns>Positive dimensions from IHDR.</returns>
    /// <exception cref="InvalidDataException">The image lacks a valid dimension header.</exception>
    internal static (int Width, int Height) Dimensions(ReadOnlySpan<byte> content)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (content.Length < 33 || !content.StartsWith(signature) ||
            BinaryPrimitives.ReadUInt32BigEndian(content[8..]) != 13 || !content.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            throw new InvalidDataException("An authored mip chain requires PNG dimension headers.");
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(content[16..]);
        var height = BinaryPrimitives.ReadInt32BigEndian(content[20..]);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("PNG dimensions must be positive managed integers.");
        }

        return (width, height);
    }
}
