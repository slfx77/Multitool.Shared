// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The SHA-256 of a text's exact UTF-8 bytes, the bytes the native compiler reads, and their length.</summary>
/// <param name="First">Digest bytes 0 to 7, little-endian.</param>
/// <param name="Second">Digest bytes 8 to 15, little-endian.</param>
/// <param name="Third">Digest bytes 16 to 23, little-endian.</param>
/// <param name="Fourth">Digest bytes 24 to 31, little-endian.</param>
/// <param name="Length">The number of UTF-8 bytes.</param>
/// <remarks>
///     Two texts with equal digests are treated as the same text. Finding two different texts with one SHA-256 is
///     computationally infeasible, so the digest stands for the exact text without keeping a copy of it.
/// </remarks>
internal readonly record struct ShaderTextDigest(ulong First, ulong Second, ulong Third, ulong Fourth, int Length)
{
    /// <summary>Encodes the text exactly as the compiler's source and include streams do, then hashes the bytes.</summary>
    /// <param name="text">Complete root or include text.</param>
    /// <returns>The digest of the encoded bytes.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    internal static ShaderTextDigest Compute(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = Encoding.UTF8.GetBytes(text);
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(bytes, hash);
        return new ShaderTextDigest(
            BinaryPrimitives.ReadUInt64LittleEndian(hash),
            BinaryPrimitives.ReadUInt64LittleEndian(hash[8..]),
            BinaryPrimitives.ReadUInt64LittleEndian(hash[16..]),
            BinaryPrimitives.ReadUInt64LittleEndian(hash[24..]),
            bytes.Length);
    }
}
