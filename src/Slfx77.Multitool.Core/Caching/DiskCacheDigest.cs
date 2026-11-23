using System.Buffers.Binary;
using System.Globalization;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Holds one 32-byte SHA-256 entry digest by value, so a catalog entry needs no filename string.</summary>
/// <remarks>
///     Ordering compares the digest bytes lexicographically, which is the ordinal order of their lowercase hexadecimal
///     filenames. The catalog therefore keeps the filename tie breaker it had when it stored names.
/// </remarks>
internal readonly struct DiskCacheDigest : IEquatable<DiskCacheDigest>, IComparable<DiskCacheDigest>
{
    /// <summary>The digest length in bytes.</summary>
    public const int Length = 32;

    private readonly ulong _first;
    private readonly ulong _second;
    private readonly ulong _third;
    private readonly ulong _fourth;

    /// <summary>Stores four big-endian words read from a validated digest.</summary>
    /// <param name="first">Bytes 0 to 7.</param>
    /// <param name="second">Bytes 8 to 15.</param>
    /// <param name="third">Bytes 16 to 23.</param>
    /// <param name="fourth">Bytes 24 to 31.</param>
    private DiskCacheDigest(ulong first, ulong second, ulong third, ulong fourth)
    {
        _first = first;
        _second = second;
        _third = third;
        _fourth = fourth;
    }

    /// <summary>The shard selected by the digest's first byte, as the cache always selected it.</summary>
    public int Shard => (int)(_first >> 56) & 15;

    /// <summary>Copies a complete digest.</summary>
    /// <param name="digest">Exactly 32 bytes.</param>
    /// <returns>The value digest.</returns>
    /// <exception cref="ArgumentException">The span is not 32 bytes long.</exception>
    public static DiskCacheDigest FromBytes(ReadOnlySpan<byte> digest)
    {
        if (digest.Length != Length)
        {
            throw new ArgumentException("A disk cache digest has 32 bytes.", nameof(digest));
        }

        return new DiskCacheDigest(BinaryPrimitives.ReadUInt64BigEndian(digest),
            BinaryPrimitives.ReadUInt64BigEndian(digest[8..]), BinaryPrimitives.ReadUInt64BigEndian(digest[16..]),
            BinaryPrimitives.ReadUInt64BigEndian(digest[24..]));
    }

    /// <summary>Parses the 64 lowercase hexadecimal characters of an entry filename.</summary>
    /// <param name="text">The filename stem.</param>
    /// <param name="digest">The parsed digest when the stem is valid.</param>
    /// <returns>Whether the stem is exactly 64 lowercase hexadecimal characters.</returns>
    public static bool TryParse(ReadOnlySpan<char> text, out DiskCacheDigest digest)
    {
        digest = default;
        if (text.Length != Length * 2 || text.IndexOfAnyExcept("0123456789abcdef".AsSpan()) >= 0)
        {
            return false;
        }

        Span<ulong> words = stackalloc ulong[4];
        for (var index = 0; index < 4; index++)
        {
            words[index] = ulong.Parse(text.Slice(index * 16, 16), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture);
        }

        digest = new DiskCacheDigest(words[0], words[1], words[2], words[3]);
        return true;
    }

    /// <summary>Formats the digest as the lowercase filename stem.</summary>
    /// <returns>64 lowercase hexadecimal characters.</returns>
    public string ToHex()
    {
        Span<byte> bytes = stackalloc byte[Length];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, _first);
        BinaryPrimitives.WriteUInt64BigEndian(bytes[8..], _second);
        BinaryPrimitives.WriteUInt64BigEndian(bytes[16..], _third);
        BinaryPrimitives.WriteUInt64BigEndian(bytes[24..], _fourth);
        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>Compares all 32 bytes.</summary>
    /// <param name="other">The other digest.</param>
    /// <returns>Whether every byte is equal.</returns>
    public bool Equals(DiskCacheDigest other)
    {
        return _first == other._first && _second == other._second && _third == other._third &&
               _fourth == other._fourth;
    }

    /// <summary>Compares lexicographically, matching the ordinal order of the hexadecimal filenames.</summary>
    /// <param name="other">The other digest.</param>
    /// <returns>A negative, zero or positive comparison.</returns>
    public int CompareTo(DiskCacheDigest other)
    {
        var result = _first.CompareTo(other._first);
        if (result != 0)
        {
            return result;
        }

        result = _second.CompareTo(other._second);
        if (result != 0)
        {
            return result;
        }

        result = _third.CompareTo(other._third);
        return result != 0 ? result : _fourth.CompareTo(other._fourth);
    }

    /// <inheritdoc />
    /// <summary>Tests whether an object contains the same 32-byte cache digest.</summary>
    /// <param name="obj">The boxed digest to compare, or any other object including null.</param>
    /// <returns>True only for a DiskCacheDigest whose four stored words all match.</returns>
    public override bool Equals(object? obj)
    {
        return obj is DiskCacheDigest other && Equals(other);
    }

    /// <summary>Uses digest bits that do not select the shard; SHA-256 output is uniformly distributed.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        return _second.GetHashCode();
    }

    /// <summary>Compares two digests for equality.</summary>
    public static bool operator ==(DiskCacheDigest left, DiskCacheDigest right)
    {
        return left.Equals(right);
    }

    /// <summary>Compares two digests for inequality.</summary>
    public static bool operator !=(DiskCacheDigest left, DiskCacheDigest right)
    {
        return !left.Equals(right);
    }

    /// <summary>Orders two digests.</summary>
    public static bool operator <(DiskCacheDigest left, DiskCacheDigest right)
    {
        return left.CompareTo(right) < 0;
    }

    /// <summary>Orders two digests.</summary>
    public static bool operator >(DiskCacheDigest left, DiskCacheDigest right)
    {
        return left.CompareTo(right) > 0;
    }

    /// <summary>Orders two digests.</summary>
    public static bool operator <=(DiskCacheDigest left, DiskCacheDigest right)
    {
        return left.CompareTo(right) <= 0;
    }

    /// <summary>Orders two digests.</summary>
    public static bool operator >=(DiskCacheDigest left, DiskCacheDigest right)
    {
        return left.CompareTo(right) >= 0;
    }
}
