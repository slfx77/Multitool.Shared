using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Reads the 128 by 128 picture at the end of an icon file.</summary>
internal static class Ps2IconTexture
{
    private const int Size = 128;
    private const int Bytes = Size * Size * sizeof(ushort);
    private const ushort LiteralFlag = 0x8000;

    /// <summary>Reads the picture, packed or plain.</summary>
    /// <param name="data">The file from the picture on.</param>
    /// <param name="packed">Whether the picture is packed by repeated values.</param>
    /// <returns>The picture, or null when the data does not fill one.</returns>
    internal static DecodedImage? TryRead(ReadOnlySpan<byte> data, bool packed)
    {
        if (!packed)
        {
            return data.Length < Bytes ? null : Image(data[..Bytes]);
        }

        if (data.Length < sizeof(uint))
        {
            return null;
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(data);
        data = data[sizeof(uint)..];
        var texels = new byte[Bytes];
        return length <= data.Length && TryUnpack(data[..(int)length], texels) ? Image(texels) : null;
    }

    // Each run starts with a count. With the top bit set, that many different texels follow, counted down from zero;
    // otherwise one texel follows, to be repeated.
    private static bool TryUnpack(ReadOnlySpan<byte> data, Span<byte> texels)
    {
        while (!texels.IsEmpty)
        {
            if (data.Length < sizeof(ushort))
            {
                return false;
            }

            var count = BinaryPrimitives.ReadUInt16LittleEndian(data);
            data = data[sizeof(ushort)..];
            var isLiteral = (count & LiteralFlag) != 0;
            var written = (isLiteral ? 0x10000 - count : count) * sizeof(ushort);
            var read = isLiteral ? written : sizeof(ushort);
            if (written > texels.Length || read > data.Length)
            {
                return false;
            }

            if (isLiteral)
            {
                data[..read].CopyTo(texels);
            }
            else
            {
                for (var at = 0; at < written; at += sizeof(ushort))
                {
                    data[..sizeof(ushort)].CopyTo(texels[at..]);
                }
            }

            data = data[read..];
            texels = texels[written..];
        }

        return true;
    }

    private static DecodedImage Image(ReadOnlySpan<byte> texels)
    {
        var pixels = new byte[Size * Size * 4];
        for (var texel = 0; texel < Size * Size; texel++)
        {
            // The top bit says nothing about transparency: icons leave it unset on pictures that are shown.
            MemoryCardColor.Write(BinaryPrimitives.ReadUInt16LittleEndian(texels[(texel * sizeof(ushort))..]),
                pixels.AsSpan(texel * 4, 4), byte.MaxValue);
        }

        return new DecodedImage(Size, Size, pixels);
    }
}
