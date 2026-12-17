using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Independent bounded reader and original fixture literals; no encoder code supplies its expectations.</summary>
internal static class OpenExrHalfTestOracle
{
    /// <summary>Original 4x2 source words from the retained T4 literal source fixture, in interleaved RGBA order.</summary>
    internal static ushort[] LiteralWords()
    {
        return
        [
            0xc000, 0x0000, 0x3800, 0x3c00, 0x3c01, 0x4400, 0x7bff, 0x3400,
            0x0001, 0x0400, 0x8000, 0x0000, 0xb800, 0x4c00, 0x4000, 0x3a00,
            0x3c00, 0x3800, 0x3400, 0x3000, 0x4200, 0xbc00, 0x4400, 0x3c00,
            0x0000, 0x8001, 0x0401, 0x3800, 0x3555, 0x3c00, 0xc400, 0x0000
        ];
    }

    /// <summary>The independently authored, previously loaded/saved/reopened 427-byte 4x2 EXR fixture.</summary>
    internal static byte[] Golden()
    {
        return Convert.FromHexString(
            "762f3101020000006368616e6e656c730063686c69737400490000004100010000000000000001000000010000004200" +
            "010000000000000001000000010000004700010000000000000001000000010000005200010000000000000001000000" +
            "0100000000636f6d7072657373696f6e00636f6d7072657373696f6e0001000000006461746157696e646f7700626f78" +
            "3269001000000000000000000000000300000001000000646973706c617957696e646f7700626f783269001000000000" +
            "0000000000000003000000010000006c696e654f72646572006c696e654f72646572000100000000706978656c417370" +
            "656374526174696f00666c6f617400040000000000803f73637265656e57696e646f7743656e74657200763266000800" +
            "0000000000000000000073637265656e57696e646f77576964746800666c6f617400040000000000803f005b01000000" +
            "00000083010000000000000000000020000000003c00340000003a0038ff7b00800040000000440004004c00c0013c01" +
            "0000b801000000200000000030003c0038000000340044010400c4003800bc0180003c003c004200005535");
    }

    /// <summary>Constructs source bytes directly from independently declared storage words.</summary>
    internal static byte[] Pixels(ReadOnlySpan<ushort> words)
    {
        var bytes = new byte[checked(words.Length * 2)];
        for (var index = 0; index < words.Length; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(index * 2), words[index]);
        }

        return bytes;
    }

    /// <summary>Checks all fixed-profile structural fields and actual planar words against an independent original source.</summary>
    internal static void Require(ReadOnlySpan<byte> encoded, int width, int height, ReadOnlySpan<ushort> rgbaWords)
    {
        Check(width > 0 && height > 0 && encoded.Length <= 2 * 1024 * 1024, "Test reader bounds.");
        Check(rgbaWords.Length == checked(width * height * 4), "Expected source extent.");
        Check(encoded.Length >= 8 && encoded[..8].SequenceEqual(new byte[] { 0x76, 0x2f, 0x31, 1, 2, 0, 0, 0 }),
            "Magic/version.");
        var at = 8;
        var attributes = new Dictionary<string, (string Type, byte[] Value)>(StringComparer.Ordinal);
        string[] expectedNames =
        [
            "channels", "compression", "dataWindow", "displayWindow", "lineOrder",
            "pixelAspectRatio", "screenWindowCenter", "screenWindowWidth"
        ];
        foreach (var wanted in expectedNames)
        {
            var name = Name(encoded, ref at);
            Check(name == wanted, "Attribute identity/order.");
            var type = Name(encoded, ref at);
            var count = BinaryPrimitives.ReadInt32LittleEndian(Take(encoded, ref at, 4));
            Check(count >= 0 && count <= 128 && at + count < 512, "Attribute bounds.");
            attributes.Add(name, (type, Take(encoded, ref at, count).ToArray()));
        }

        Check(Take(encoded, ref at, 1)[0] == 0 && at == 331, "Exact attribute end.");
        var channels = attributes["channels"];
        Check(channels.Type == "chlist" && channels.Value.Length == 73, "Channel list type/size.");
        var channelAt = 0;
        foreach (var name in new[] { "A", "B", "G", "R" })
        {
            Check(Name(channels.Value, ref channelAt) == name, "Channel name/order.");
            var declaration = Take(channels.Value, ref channelAt, 16);
            Check(declaration.SequenceEqual(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }),
                "HALF unit-sampled declaration.");
        }

        Check(Take(channels.Value, ref channelAt, 1)[0] == 0 && channelAt == 73, "Channel terminator.");
        Attribute(attributes, "compression", "compression", [0]);
        Attribute(attributes, "lineOrder", "lineOrder", [0]);
        Attribute(attributes, "pixelAspectRatio", "float", [0, 0, 0x80, 0x3f]);
        Attribute(attributes, "screenWindowWidth", "float", [0, 0, 0x80, 0x3f]);
        Attribute(attributes, "screenWindowCenter", "v2f", [0, 0, 0, 0, 0, 0, 0, 0]);
        foreach (var name in new[] { "dataWindow", "displayWindow" })
        {
            var window = attributes[name];
            Check(window.Type == "box2i" && window.Value.Length == 16, "Window type/size.");
            Check(BinaryPrimitives.ReadInt32LittleEndian(window.Value) == 0 &&
                  BinaryPrimitives.ReadInt32LittleEndian(window.Value.AsSpan(4)) == 0 &&
                  BinaryPrimitives.ReadInt32LittleEndian(window.Value.AsSpan(8)) == width - 1 &&
                  BinaryPrimitives.ReadInt32LittleEndian(window.Value.AsSpan(12)) == height - 1, "Source window.");
        }

        var table = at;
        at += checked(height * 8);
        for (var y = 0; y < height; y++)
        {
            var tableAt = checked(table + y * 8);
            Check(BinaryPrimitives.ReadUInt64LittleEndian(Take(encoded, ref tableAt, 8)) == (ulong)at, "Chunk offset.");
            Check(BinaryPrimitives.ReadInt32LittleEndian(Take(encoded, ref at, 4)) == y, "Scanline identity.");
            Check(BinaryPrimitives.ReadInt32LittleEndian(Take(encoded, ref at, 4)) == checked(width * 8),
                "Scanline size.");
            foreach (var originalChannel in new[] { 3, 2, 1, 0 })
            {
                for (var x = 0; x < width; x++)
                {
                    Check(BinaryPrimitives.ReadUInt16LittleEndian(Take(encoded, ref at, 2)) ==
                          rgbaWords[(y * width + x) * 4 + originalChannel], "Original HALF word.");
                }
            }
        }

        Check(at == encoded.Length, "No trailing bytes.");
    }

    /// <summary>Checks a scalar fixed-profile attribute independently from the production header writer.</summary>
    private static void Attribute(Dictionary<string, (string Type, byte[] Value)> values,
        string name, string type, ReadOnlySpan<byte> expected)
    {
        var actual = values[name];
        Check(actual.Type == type && actual.Value.AsSpan().SequenceEqual(expected), name);
    }

    /// <summary>Reads a bounded null-terminated ASCII name without interpreting arbitrary metadata.</summary>
    private static string Name(ReadOnlySpan<byte> bytes, ref int at)
    {
        var start = at;
        while (at < bytes.Length && bytes[at] != 0 && at - start < 32)
        {
            at++;
        }

        Check(at < bytes.Length && bytes[at] == 0 && at - start < 32, "Name extent.");
        var value = Encoding.ASCII.GetString(bytes[start..at]);
        at++;
        return value;
    }

    /// <summary>Refuses every out-of-range test-reader slice before reading it.</summary>
    private static ReadOnlySpan<byte> Take(ReadOnlySpan<byte> bytes, ref int at, int count)
    {
        Check(count >= 0 && at >= 0 && at <= bytes.Length - count, "Byte extent.");
        var value = bytes.Slice(at, count);
        at += count;
        return value;
    }

    /// <summary>Signals an independently observed structural or original-value mismatch.</summary>
    private static void Check(bool condition, string diagnostic)
    {
        if (!condition)
        {
            throw new InvalidDataException(diagnostic);
        }
    }
}
