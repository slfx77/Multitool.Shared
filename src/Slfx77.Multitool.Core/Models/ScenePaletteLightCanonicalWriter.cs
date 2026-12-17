// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Hashes the canonical serialization behind a palette light program or environment digest.</summary>
/// <remarks>
///     Every value is written with a one-byte tag and a fixed little-endian width; text is its UTF-8 byte length and
///     bytes; floating-point values are their exact bits. Absent values have their own tag, so no two different
///     declarations share a serialization. Collections are written in declared order, dictionaries in ordinal key
///     order by their callers.
/// </remarks>
internal sealed class ScenePaletteLightCanonicalWriter : IDisposable
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    /// <summary>Releases the hash state.</summary>
    public void Dispose()
    {
        _hash.Dispose();
    }

    /// <summary>Writes a section name, so equal values in different members never collide.</summary>
    /// <param name="name">The section name.</param>
    internal void Section(string name)
    {
        WriteTag((byte)'#');
        WriteText(name);
    }

    /// <summary>Writes nullable text.</summary>
    /// <param name="value">The text, or null.</param>
    internal void WriteString(string? value)
    {
        if (value is null)
        {
            WriteTag((byte)'n');
            return;
        }

        WriteTag((byte)'s');
        WriteText(value);
    }

    /// <summary>Writes a signed 64-bit value.</summary>
    /// <param name="value">The value.</param>
    internal void WriteInt64(long value)
    {
        WriteTag((byte)'l');
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        _hash.AppendData(bytes);
    }

    /// <summary>Writes a nullable signed 64-bit value.</summary>
    /// <param name="value">The value, or null.</param>
    internal void WriteNullableInt64(long? value)
    {
        if (value is { } present)
        {
            WriteInt64(present);
            return;
        }

        WriteTag((byte)'n');
    }

    /// <summary>Writes an unsigned 64-bit value.</summary>
    /// <param name="value">The value.</param>
    internal void WriteUInt64(ulong value)
    {
        WriteTag((byte)'u');
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
        _hash.AppendData(bytes);
    }

    /// <summary>Writes a signed 32-bit value, also used for enumerations.</summary>
    /// <param name="value">The value.</param>
    internal void WriteInt32(int value)
    {
        WriteTag((byte)'i');
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        _hash.AppendData(bytes);
    }

    /// <summary>Writes a nullable signed 32-bit value.</summary>
    /// <param name="value">The value, or null.</param>
    internal void WriteNullableInt32(int? value)
    {
        if (value is { } present)
        {
            WriteInt32(present);
            return;
        }

        WriteTag((byte)'n');
    }

    /// <summary>Writes a Boolean.</summary>
    /// <param name="value">The value.</param>
    internal void WriteBoolean(bool value)
    {
        WriteTag(value ? (byte)'T' : (byte)'F');
    }

    /// <summary>Writes the exact bits of a single.</summary>
    /// <param name="value">The value.</param>
    internal void WriteSingle(float value)
    {
        WriteTag((byte)'f');
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, BitConverter.SingleToInt32Bits(value));
        _hash.AppendData(bytes);
    }

    /// <summary>Writes the exact bits of a vector.</summary>
    /// <param name="value">The vector.</param>
    internal void WriteVector3(Vector3 value)
    {
        WriteSingle(value.X);
        WriteSingle(value.Y);
        WriteSingle(value.Z);
    }

    /// <summary>Writes the exact bits of every coefficient of a matrix, row by row.</summary>
    /// <param name="value">The matrix.</param>
    internal void WriteMatrix(Matrix4x4 value)
    {
        WriteTag((byte)'m');
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                WriteSingle(value[row, column]);
            }
        }
    }

    /// <summary>Writes a byte string by its length and content.</summary>
    /// <param name="value">The bytes.</param>
    internal void WriteBytes(ReadOnlySpan<byte> value)
    {
        WriteTag((byte)'b');
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, value.Length);
        _hash.AppendData(length);
        _hash.AppendData(value);
    }

    /// <summary>Writes a nullable engine rule by its identity, provenance and evidence.</summary>
    /// <param name="rule">The rule, or null.</param>
    internal void WriteRule(SceneMaterialRule? rule)
    {
        WriteString(rule?.Id);
        WriteInt32(rule is null ? -1 : (int)rule.Provenance);
        WriteString(rule?.Evidence);
    }

    /// <summary>Completes the hash.</summary>
    /// <returns>The lowercase hexadecimal SHA-256.</returns>
    internal string Finish()
    {
        return Convert.ToHexStringLower(_hash.GetHashAndReset());
    }

    /// <summary>Writes a one-byte tag.</summary>
    /// <param name="tag">The tag.</param>
    private void WriteTag(byte tag)
    {
        ReadOnlySpan<byte> bytes = [tag];
        _hash.AppendData(bytes);
    }

    /// <summary>Writes text by its UTF-8 byte length and bytes.</summary>
    /// <param name="value">The text.</param>
    private void WriteText(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        _hash.AppendData(length);
        _hash.AppendData(bytes);
    }
}
