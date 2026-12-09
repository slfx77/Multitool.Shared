// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The bounded fields of pack format 2: length-prefixed strict UTF-8 strings, bytecode and entry digests.</summary>
/// <remarks>Lengths are signed little-endian 32-bit counts, checked against their limit before anything is allocated.</remarks>
internal static class ShaderPackWire
{
    /// <summary>The most entries a pack holds.</summary>
    internal const int MaxEntryCount = 4096;

    /// <summary>The longest UTF-8 key, identifier or compiler identity.</summary>
    internal const int MaxStringBytes = 16 * 1024;

    /// <summary>The longest bytecode of one entry.</summary>
    internal const int MaxBytecodeBytes = 64 * 1024 * 1024;

    /// <summary>The most key and bytecode bytes of all entries together.</summary>
    internal const long MaxPayloadBytes = 512L * 1024 * 1024;

    /// <summary>The length of an entry digest.</summary>
    internal const int DigestLength = 32;

    private static readonly byte[] ContainerMagic = "DXBC"u8.ToArray();

    /// <summary>Gets the strict encoding: invalid UTF-16 or UTF-8 throws instead of being replaced.</summary>
    internal static UTF8Encoding Utf8 { get; } = new(false, true);

    /// <summary>Writes a string as its UTF-8 byte count and bytes.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The string.</param>
    /// <param name="field">The field named by a failure.</param>
    /// <returns>The encoded bytes.</returns>
    /// <exception cref="InvalidDataException">The string exceeds its limit.</exception>
    internal static byte[] WriteString(BinaryWriter writer, string value, string field)
    {
        var bytes = Utf8.GetBytes(value);
        CheckLength(bytes.Length, MaxStringBytes, field);
        writer.Write(bytes.Length);
        writer.Write(bytes);
        return bytes;
    }

    /// <summary>Reads a string written by <see cref="WriteString" />.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="field">The field named by a failure.</param>
    /// <param name="bytes">The encoded bytes, for digests.</param>
    /// <returns>The string.</returns>
    /// <exception cref="InvalidDataException">The length is out of bounds or the bytes are not UTF-8.</exception>
    /// <exception cref="EndOfStreamException">The stream ends inside the field.</exception>
    internal static string ReadString(BinaryReader reader, string field, out byte[] bytes)
    {
        bytes = ReadExact(reader, ReadLength(reader, MaxStringBytes, field));
        try
        {
            return Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException($"The shader pack's {field} is not valid UTF-8.", exception);
        }
    }

    /// <summary>Reads a length and checks it against its limit.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="maximum">The largest allowed length.</param>
    /// <param name="field">The field named by a failure.</param>
    /// <returns>The length.</returns>
    internal static int ReadLength(BinaryReader reader, int maximum, string field)
    {
        var length = reader.ReadInt32();
        CheckLength(length, maximum, field);
        return length;
    }

    /// <summary>Rejects a negative or oversized length.</summary>
    /// <param name="length">The length.</param>
    /// <param name="maximum">The largest allowed length.</param>
    /// <param name="field">The field named by a failure.</param>
    /// <exception cref="InvalidDataException">The length is out of bounds.</exception>
    internal static void CheckLength(int length, int maximum, string field)
    {
        if (length < 0 || length > maximum)
        {
            throw new InvalidDataException($"The shader pack's {field} length {length} is out of bounds (0 to {maximum}).");
        }
    }

    /// <summary>Reads exactly the given number of bytes.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="count">A checked length.</param>
    /// <returns>A new array.</returns>
    /// <exception cref="EndOfStreamException">The stream ends first.</exception>
    internal static byte[] ReadExact(BinaryReader reader, int count)
    {
        var bytes = reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw new EndOfStreamException();
        }

        return bytes;
    }

    /// <summary>Checks the container signature both compilers write; the bytecode itself is not interpreted.</summary>
    /// <param name="bytecode">An entry's bytecode.</param>
    /// <param name="key">The entry's key, named by a failure.</param>
    /// <exception cref="InvalidDataException">The bytes do not start with the container signature.</exception>
    internal static void CheckContainer(ReadOnlySpan<byte> bytecode, string key)
    {
        if (!bytecode.StartsWith(ContainerMagic))
        {
            throw new InvalidDataException($"The shader pack entry '{key}' is not a shader container.");
        }
    }

    /// <summary>Hashes an entry's length-prefixed key and bytecode.</summary>
    /// <param name="key">The key's UTF-8 bytes.</param>
    /// <param name="bytecode">The bytecode.</param>
    /// <returns>A new 32-byte SHA-256 digest.</returns>
    internal static byte[] EntryDigest(ReadOnlySpan<byte> key, ReadOnlySpan<byte> bytecode)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(length, key.Length);
        hash.AppendData(length);
        hash.AppendData(key);
        BinaryPrimitives.WriteInt32LittleEndian(length, bytecode.Length);
        hash.AppendData(length);
        hash.AppendData(bytecode);
        return hash.GetHashAndReset();
    }
}
