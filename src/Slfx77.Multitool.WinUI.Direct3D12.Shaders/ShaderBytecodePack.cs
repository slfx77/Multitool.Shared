using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>A deterministic, fingerprinted inventory of owned DXBC bytecode.</summary>
/// <remarks>
///     The binary format and fingerprint domain retain compatibility with BMTDXBC1 format 1.
///     The caller supplies source identities, compiler policy and the required permutation inventory;
///     this type does not discover application resources, compile shaders or publish files.
/// </remarks>
public sealed class ShaderBytecodePack
{
    private const int FormatVersion = 1;
    private const int FingerprintLength = 32;
    private const int EntryDigestLength = 32;
    private const int MaxEntryCount = 4096;
    private const int MaxKeyBytes = 16 * 1024;
    private const int MaxBytecodeBytes = 64 * 1024 * 1024;
    private const long MaxPackBytes = 512L * 1024 * 1024;

    private static readonly byte[] Magic = "BMTDXBC1"u8.ToArray();
    private static readonly byte[] DxbcMagic = "DXBC"u8.ToArray();
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private readonly FrozenDictionary<string, byte[]> _entries;

    /// <summary>Retains the independently read bytecode arrays in an ordinal immutable inventory.</summary>
    /// <param name="entries">Validated entries exclusively owned by this pack.</param>
    private ShaderBytecodePack(Dictionary<string, byte[]> entries)
    {
        _entries = entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Gets the number of validated shader permutations.</summary>
    public int Count => _entries.Count;

    /// <summary>Looks up owned bytecode without exposing a writable array through the public API.</summary>
    /// <param name="key">Exact, case-sensitive permutation key.</param>
    /// <param name="bytecode">Read-only pack-owned bytes, or empty memory when the key is absent.</param>
    /// <returns>True when the exact key is present.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public bool TryGetBytecode(string key, out ReadOnlyMemory<byte> bytecode)
    {
        if (_entries.TryGetValue(key, out var bytes))
        {
            bytecode = bytes;
            return true;
        }

        bytecode = default;
        return false;
    }

    /// <summary>Computes the format-1 SHA-256 identity of sources, permutations and compiler policy.</summary>
    /// <param name="sources">Source names and exact text, including every relevant include.</param>
    /// <param name="permutationKeys">Exact compiler permutation keys.</param>
    /// <param name="compilerContract">Caller-defined compiler version, flags and API contract.</param>
    /// <returns>A newly allocated 32-byte fingerprint.</returns>
    /// <remarks>
    ///     Sources and keys are sorted ordinally before hashing. The historical Bethesda domain
    ///     string is intentional: changing it would invalidate existing compatible packs. Names, source text,
    ///     keys and the compiler contract are encoded as strict UTF-8 with little-endian byte-length prefixes.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An input sequence, source name/text or permutation key is null.</exception>
    /// <exception cref="ArgumentException">The compiler contract is null, empty or whitespace.</exception>
    /// <exception cref="EncoderFallbackException">Text contains invalid UTF-16.</exception>
    public static byte[] ComputeFingerprint(
        IEnumerable<KeyValuePair<string, string>> sources,
        IEnumerable<string> permutationKeys,
        string compilerContract)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(permutationKeys);
        ArgumentException.ThrowIfNullOrWhiteSpace(compilerContract);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hash, $"BethesdaMultitool DXBC pack format {FormatVersion}");
        AppendString(hash, compilerContract);

        foreach (var source in sources.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            AppendString(hash, "source");
            AppendString(hash, source.Key);
            AppendString(hash, source.Value);
        }

        foreach (var key in permutationKeys.Order(StringComparer.Ordinal))
        {
            AppendString(hash, "permutation");
            AppendString(hash, key);
        }

        return hash.GetHashAndReset();
    }

    /// <summary>Writes the deterministic format-1 representation, leaving the output stream open.</summary>
    /// <param name="output">Writable destination, which need not support seeking.</param>
    /// <param name="fingerprint">Exact 32-byte source, inventory and compiler fingerprint.</param>
    /// <param name="entries">Caller-owned DXBC arrays, serialized in ordinal key order without mutation.</param>
    /// <remarks>
    ///     Limits are 4096 entries, 16 KiB per UTF-8 key, 64 MiB per bytecode entry and 512 MiB
    ///     of combined key/bytecode payload. The DXBC signature and an entry digest protect the container;
    ///     they do not validate shader execution. Failure may leave partial output; atomic publication belongs
    ///     to the caller. Input arrays and inventory must remain stable until this method returns.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument or bytecode array is null.</exception>
    /// <exception cref="ArgumentException">The fingerprint has the wrong length or a key is blank.</exception>
    /// <exception cref="InvalidDataException">An entry or the pack exceeds a limit, or bytecode lacks the DXBC signature.</exception>
    /// <exception cref="EncoderFallbackException">A key contains invalid UTF-16.</exception>
    public static void Write(
        Stream output,
        byte[] fingerprint,
        IReadOnlyDictionary<string, byte[]> entries)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(fingerprint);
        ArgumentNullException.ThrowIfNull(entries);
        if (fingerprint.Length != FingerprintLength)
        {
            throw new ArgumentException(
                $"A shader-pack fingerprint must be {FingerprintLength} bytes.", nameof(fingerprint));
        }

        if (entries.Count > MaxEntryCount)
        {
            throw new InvalidDataException(
                $"Shader pack has {entries.Count} entries; limit is {MaxEntryCount}.");
        }

        using var writer = new BinaryWriter(output, Utf8, true);
        writer.Write(Magic);
        writer.Write(FormatVersion);
        writer.Write(fingerprint);
        writer.Write(entries.Count);

        long payloadBytes = 0;
        foreach (var (key, bytecode) in entries.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(bytecode);

            var keyBytes = Utf8.GetBytes(key);
            ValidateLength(keyBytes.Length, MaxKeyBytes, "key");
            ValidateLength(bytecode.Length, MaxBytecodeBytes, "bytecode");
            ValidateDxbc(bytecode, key);
            payloadBytes = checked(payloadBytes + keyBytes.Length + bytecode.Length);
            if (payloadBytes > MaxPackBytes)
            {
                throw new InvalidDataException(
                    $"Shader-pack payload exceeds the {MaxPackBytes} byte safety limit.");
            }

            writer.Write(keyBytes.Length);
            writer.Write(keyBytes);
            writer.Write(bytecode.Length);
            writer.Write(bytecode);
            writer.Write(ComputeEntryDigest(keyBytes, bytecode));
        }

        writer.Flush();
    }

    /// <summary>Reads an owned pack only when its fingerprint and exact ordinal key inventory match.</summary>
    /// <param name="input">Readable pack at its current position; seeking is optional and the stream remains open.</param>
    /// <param name="expectedFingerprint">Exact 32-byte fingerprint computed by the caller.</param>
    /// <param name="expectedKeys">Complete expected inventory, without blank or duplicate keys.</param>
    /// <returns>A pack owning copies of the validated bytecode, independent of the input stream.</returns>
    /// <remarks>
    ///     Consumes through the end of the stream and rejects trailing bytes. Format limits match
    ///     <see cref="Write" />; a seekable stream's remaining length must additionally fit within 512 MiB.
    ///     Failures propagate to the caller, which owns any source-compilation or application refusal policy.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The fingerprint length or expected inventory is invalid.</exception>
    /// <exception cref="InvalidDataException">The pack is stale, corrupt, truncated, oversized or has a different inventory.</exception>
    public static ShaderBytecodePack Read(
        Stream input,
        byte[] expectedFingerprint,
        IEnumerable<string> expectedKeys)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(expectedFingerprint);
        ArgumentNullException.ThrowIfNull(expectedKeys);
        if (expectedFingerprint.Length != FingerprintLength)
        {
            throw new ArgumentException(
                $"A shader-pack fingerprint must be {FingerprintLength} bytes.",
                nameof(expectedFingerprint));
        }

        var expectedKeySet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in expectedKeys)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Expected shader keys cannot be null, empty, or whitespace.",
                    nameof(expectedKeys));
            }

            if (!expectedKeySet.Add(key))
            {
                throw new ArgumentException(
                    $"Expected shader key '{key}' appears more than once.",
                    nameof(expectedKeys));
            }
        }

        if (expectedKeySet.Count > MaxEntryCount)
        {
            throw new ArgumentException(
                $"Expected shader key count exceeds the {MaxEntryCount} entry safety limit.",
                nameof(expectedKeys));
        }

        try
        {
            return ReadCore(input, expectedFingerprint, expectedKeySet);
        }
        catch (EndOfStreamException ex)
        {
            throw new InvalidDataException("Shader bytecode pack is truncated.", ex);
        }
    }

    /// <summary>Validates the wire representation and creates independently owned entry arrays.</summary>
    /// <param name="input">Borrowed readable stream positioned at the pack header.</param>
    /// <param name="expectedFingerprint">Validated fingerprint length.</param>
    /// <param name="expectedKeys">Validated exact inventory.</param>
    /// <returns>The fully validated pack.</returns>
    private static ShaderBytecodePack ReadCore(
        Stream input,
        byte[] expectedFingerprint,
        HashSet<string> expectedKeys)
    {
        if (input.CanSeek && input.Length - input.Position > MaxPackBytes)
        {
            throw new InvalidDataException(
                $"Shader pack exceeds the {MaxPackBytes} byte safety limit.");
        }

        using var reader = new BinaryReader(input, Utf8, true);
        var magic = ReadExact(reader, Magic.Length);
        if (!magic.AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("Shader bytecode pack has an invalid magic value.");
        }

        var version = reader.ReadInt32();
        if (version != FormatVersion)
        {
            throw new InvalidDataException(
                $"Shader bytecode pack format {version} is not supported (expected {FormatVersion}).");
        }

        var fingerprint = ReadExact(reader, FingerprintLength);
        if (!CryptographicOperations.FixedTimeEquals(fingerprint, expectedFingerprint))
        {
            throw new InvalidDataException(
                "Shader bytecode pack fingerprint does not match the expected sources and inventory.");
        }

        var entryCount = reader.ReadInt32();
        if (entryCount < 0 || entryCount > MaxEntryCount)
        {
            throw new InvalidDataException($"Shader bytecode pack entry count {entryCount} is invalid.");
        }

        if (entryCount != expectedKeys.Count)
        {
            throw new InvalidDataException(
                $"Shader bytecode pack has {entryCount} entries; the current inventory requires {expectedKeys.Count}.");
        }

        var entries = new Dictionary<string, byte[]>(entryCount, StringComparer.Ordinal);
        string? previousKey = null;
        long payloadBytes = 0;
        for (var index = 0; index < entryCount; index++)
        {
            var keyLength = ReadLength(reader, MaxKeyBytes, "key");
            var keyBytes = ReadExact(reader, keyLength);
            string key;
            try
            {
                key = Utf8.GetString(keyBytes);
            }
            catch (DecoderFallbackException ex)
            {
                throw new InvalidDataException("Shader bytecode pack contains an invalid UTF-8 key.", ex);
            }

            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidDataException("Shader bytecode pack contains an empty key.");
            }

            if (previousKey is not null && StringComparer.Ordinal.Compare(previousKey, key) >= 0)
            {
                throw new InvalidDataException(
                    "Shader bytecode pack keys must be unique and ordinally sorted.");
            }

            var bytecodeLength = ReadLength(reader, MaxBytecodeBytes, "bytecode");
            payloadBytes = checked(payloadBytes + keyLength + bytecodeLength);
            if (payloadBytes > MaxPackBytes)
            {
                throw new InvalidDataException(
                    $"Shader-pack payload exceeds the {MaxPackBytes} byte safety limit.");
            }

            var bytecode = ReadExact(reader, bytecodeLength);
            ValidateDxbc(bytecode, key);
            var storedDigest = ReadExact(reader, EntryDigestLength);
            var actualDigest = ComputeEntryDigest(keyBytes, bytecode);
            if (!CryptographicOperations.FixedTimeEquals(storedDigest, actualDigest))
            {
                throw new InvalidDataException($"Shader bytecode pack entry '{key}' failed its digest check.");
            }

            entries.Add(key, bytecode);
            previousKey = key;
        }

        if (reader.BaseStream.ReadByte() != -1)
        {
            throw new InvalidDataException("Shader bytecode pack contains trailing data.");
        }

        var missingKey = expectedKeys.FirstOrDefault(key => !entries.ContainsKey(key));
        if (missingKey is not null)
        {
            throw new InvalidDataException(
                $"Shader bytecode pack does not contain current inventory key '{missingKey}'.");
        }

        return new ShaderBytecodePack(entries);
    }

    /// <summary>Reads and bounds one signed little-endian field length.</summary>
    /// <param name="reader">Borrowed pack reader.</param>
    /// <param name="maximum">Inclusive byte-count limit.</param>
    /// <param name="field">Field label for diagnostics.</param>
    /// <returns>The validated byte count.</returns>
    private static int ReadLength(BinaryReader reader, int maximum, string field)
    {
        var length = reader.ReadInt32();
        ValidateLength(length, maximum, field);
        return length;
    }

    /// <summary>Rejects negative or oversized field lengths before payload allocation.</summary>
    /// <param name="length">Declared byte count.</param>
    /// <param name="maximum">Inclusive allowed byte count.</param>
    /// <param name="field">Field label for diagnostics.</param>
    private static void ValidateLength(int length, int maximum, string field)
    {
        if (length < 0 || length > maximum)
        {
            throw new InvalidDataException(
                $"Shader bytecode pack {field} length {length} is invalid (limit {maximum}).");
        }
    }

    /// <summary>Reads an exact owned field or identifies truncation.</summary>
    /// <param name="reader">Borrowed pack reader.</param>
    /// <param name="count">Previously bounded field byte count.</param>
    /// <returns>A newly allocated byte array.</returns>
    private static byte[] ReadExact(BinaryReader reader, int count)
    {
        var bytes = reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw new EndOfStreamException();
        }

        return bytes;
    }

    /// <summary>Checks only the DXBC container signature, without interpreting executable bytecode.</summary>
    /// <param name="bytecode">Entry payload.</param>
    /// <param name="key">Entry identity for diagnostics.</param>
    private static void ValidateDxbc(ReadOnlySpan<byte> bytecode, string key)
    {
        if (bytecode.Length < DxbcMagic.Length || !bytecode[..DxbcMagic.Length].SequenceEqual(DxbcMagic))
        {
            throw new InvalidDataException($"Shader bytecode pack entry '{key}' is not a DXBC container.");
        }
    }

    /// <summary>Hashes the format-1 length-prefixed key and bytecode fields.</summary>
    /// <param name="key">Exact strict UTF-8 key bytes.</param>
    /// <param name="bytecode">Exact entry payload.</param>
    /// <returns>The newly allocated SHA-256 entry digest.</returns>
    private static byte[] ComputeEntryDigest(ReadOnlySpan<byte> key, ReadOnlySpan<byte> bytecode)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendBytes(hash, key);
        AppendBytes(hash, bytecode);
        return hash.GetHashAndReset();
    }

    /// <summary>Appends one length-prefixed strict UTF-8 string to a fingerprint.</summary>
    /// <param name="hash">Borrowed incremental SHA-256 state.</param>
    /// <param name="value">Exact source or policy text.</param>
    private static void AppendString(IncrementalHash hash, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        AppendBytes(hash, Utf8.GetBytes(value));
    }

    /// <summary>Appends a signed 32-bit little-endian byte count and the exact bytes.</summary>
    /// <param name="hash">Borrowed incremental SHA-256 state.</param>
    /// <param name="bytes">Field payload.</param>
    private static void AppendBytes(IncrementalHash hash, ReadOnlySpan<byte> bytes)
    {
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
        hash.AppendData(length);
        hash.AppendData(bytes);
    }
}
