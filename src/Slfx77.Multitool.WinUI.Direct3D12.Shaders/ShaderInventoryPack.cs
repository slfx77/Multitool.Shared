// SPDX-License-Identifier: 0BSD

using System.Collections.Frozen;
using System.Security.Cryptography;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Pack format 2: the compiled bytecode of every permutation of one inventory, as one file beside the executable.</summary>
/// <remarks>
///     <para>
///         Layout, all integers little-endian: the magic <c>MTSHPACK</c>; format 2; the inventory identifier; the
///         32-byte fingerprint (<see cref="ShaderInventoryFingerprint" />); the count of compiler identities, then each
///         family and identity, ordered by family; the count of entries, then per entry in ordinal key order its key, its
///         bytecode and the SHA-256 of both. Strings are length-prefixed strict UTF-8. Nothing follows the last entry.
///     </para>
///     <para>
///         A pack is read against the inventory of the running code: the identifier, the compilers the inventory's
///         shader models decide, the exact key set and the fingerprint over the recorded compiler identities, today's
///         source texts and today's permutations must all agree, and every entry must pass its digest. Packs are build
///         outputs, so no older pack stays readable: a stale pack is rebuilt, never repaired. One pack may hold FXC and
///         DXC bytecode while an inventory is ported.
///     </para>
///     <para>
///         Format 1 (<see cref="ShaderBytecodePack" />, magic <c>BMTDXBC1</c>) stays for BMT until BMT reads format 2.
///         A pack is immutable and safe from any thread; it owns its bytecode.
///     </para>
/// </remarks>
public sealed class ShaderInventoryPack
{
    /// <summary>The format this type reads and writes.</summary>
    public const int FormatVersion = 2;

    private static readonly byte[] Magic = "MTSHPACK"u8.ToArray();

    private readonly FrozenDictionary<string, byte[]> _entries;

    /// <summary>Keeps a validated pack.</summary>
    /// <param name="inventoryIdentifier">The inventory.</param>
    /// <param name="origin">Where the pack was read from.</param>
    /// <param name="compilers">The recorded compiler identities.</param>
    /// <param name="entries">The validated entries, owned by this pack.</param>
    private ShaderInventoryPack(string inventoryIdentifier, string origin, ShaderCompilerIdentity[] compilers,
        Dictionary<string, byte[]> entries)
    {
        InventoryIdentifier = inventoryIdentifier;
        Origin = origin;
        Compilers = compilers;
        _entries = entries.ToFrozenDictionary(StringComparer.Ordinal);
        BytecodeBytes = entries.Values.Sum(static bytecode => (long)bytecode.Length);
    }

    /// <summary>Gets the inventory the pack belongs to.</summary>
    public string InventoryIdentifier { get; }

    /// <summary>Gets where the pack was read from, named in every error about it.</summary>
    public string Origin { get; }

    /// <summary>Gets the compilers that produced the entries, one per family, ordered by family.</summary>
    public IReadOnlyList<ShaderCompilerIdentity> Compilers { get; }

    /// <summary>Gets the number of entries.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets the bytecode bytes of all entries, held in memory for the pack's life.</summary>
    public long BytecodeBytes { get; }

    /// <summary>Gets the file name of an inventory's pack beside the executable.</summary>
    /// <param name="inventoryIdentifier">The inventory identifier.</param>
    /// <returns>For example <c>neutral.shaderpack</c>.</returns>
    /// <exception cref="ArgumentException">The identifier is blank.</exception>
    public static string GetFileName(string inventoryIdentifier)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inventoryIdentifier);
        return inventoryIdentifier + ".shaderpack";
    }

    /// <summary>Looks up an entry's bytecode without copying it.</summary>
    /// <param name="key">The exact key.</param>
    /// <param name="bytecode">The pack's read-only bytes, or empty when the key is absent.</param>
    /// <returns>True when the pack holds the key.</returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public bool TryGetBytecode(string key, out ReadOnlyMemory<byte> bytecode)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_entries.TryGetValue(key, out var bytes))
        {
            bytecode = bytes;
            return true;
        }

        bytecode = default;
        return false;
    }

    /// <summary>Writes a pack for an inventory, leaving the stream open.</summary>
    /// <param name="output">The destination; it need not seek.</param>
    /// <param name="inventory">The inventory compiled.</param>
    /// <param name="compilers">The identity of each compiler used, one per family the inventory's shader models decide.</param>
    /// <param name="entries">The bytecode of every permutation by key; read, never changed.</param>
    /// <exception cref="ArgumentNullException">An argument or a bytecode array is null.</exception>
    /// <exception cref="ArgumentException">The compilers or the key set differ from what the inventory needs.</exception>
    /// <exception cref="InvalidDataException">A source does not resolve, or an entry is not a container or exceeds a limit.</exception>
    /// <remarks>A failure may leave partial output; writing the file atomically is the caller's.</remarks>
    public static void Write(Stream output, ShaderInventory inventory, IEnumerable<ShaderCompilerIdentity> compilers,
        IReadOnlyDictionary<string, byte[]> entries)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(compilers);
        ArgumentNullException.ThrowIfNull(entries);
        var recorded = compilers.OrderBy(static compiler => compiler.Family).ToArray();
        if (!recorded.Select(static compiler => compiler.Family).SequenceEqual(inventory.Compilers))
        {
            throw new ArgumentException(
                $"The inventory '{inventory.Identifier}' needs one identity for each of {string.Join(", ", inventory.Compilers)}.",
                nameof(compilers));
        }

        if (entries.Count != inventory.Permutations.Count ||
            inventory.Permutations.Any(permutation => !entries.ContainsKey(permutation.Key)))
        {
            throw new ArgumentException(
                $"The entries must be exactly the {inventory.Permutations.Count} keys of '{inventory.Identifier}'.",
                nameof(entries));
        }

        var fingerprint = ShaderInventoryFingerprint.Compute(inventory, recorded, inventory.LoadSourceTexts());
        using var writer = new BinaryWriter(output, ShaderPackWire.Utf8, true);
        writer.Write(Magic);
        writer.Write(FormatVersion);
        ShaderPackWire.WriteString(writer, inventory.Identifier, "inventory identifier");
        writer.Write(fingerprint);
        writer.Write(recorded.Length);
        foreach (var compiler in recorded)
        {
            writer.Write((int)compiler.Family);
            ShaderPackWire.WriteString(writer, compiler.Text, "compiler identity");
        }

        writer.Write(inventory.Permutations.Count);
        long payload = 0;
        foreach (var permutation in inventory.Permutations)
        {
            var bytecode = entries[permutation.Key];
            ArgumentNullException.ThrowIfNull(bytecode, nameof(entries));
            ShaderPackWire.CheckLength(bytecode.Length, ShaderPackWire.MaxBytecodeBytes, "bytecode");
            ShaderPackWire.CheckContainer(bytecode, permutation.Key);
            var key = ShaderPackWire.WriteString(writer, permutation.Key, "key");
            payload = checked(payload + key.Length + bytecode.Length);
            if (payload > ShaderPackWire.MaxPayloadBytes)
            {
                throw new InvalidDataException($"The shader pack exceeds {ShaderPackWire.MaxPayloadBytes} bytes.");
            }

            writer.Write(bytecode.Length);
            writer.Write(bytecode);
            writer.Write(ShaderPackWire.EntryDigest(key, bytecode));
        }

        writer.Flush();
    }

    /// <summary>Reads a pack file beside the executable or elsewhere, turning every failure into one named error.</summary>
    /// <param name="path">The pack file.</param>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <returns>The validated pack.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ShaderPackException">The file is missing, unreadable, damaged or stale; the reason is named.</exception>
    public static ShaderInventoryPack ReadFile(string path, ShaderInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(inventory);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024,
                FileOptions.SequentialScan);
            return Read(stream, inventory, path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ShaderPackException(inventory.Identifier, path, null, "the pack file is missing", exception);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or
                                              UnauthorizedAccessException)
        {
            throw new ShaderPackException(inventory.Identifier, path, null, exception.Message, exception);
        }
    }

    /// <summary>Reads a pack and accepts it only when it is whole and current for the inventory.</summary>
    /// <param name="input">The pack at its current position; it need not seek and stays open.</param>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <param name="origin">Where the pack comes from, such as its path, named in errors.</param>
    /// <returns>The validated pack, owning copies of its bytecode.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">The pack is damaged, truncated, of another inventory or stale.</exception>
    /// <remarks>
    ///     The fingerprint is computed from the compiler identities the pack records, so the application never needs a
    ///     compiler of its own; the source texts and permutations are the running code's. Reads through the end of the
    ///     stream and rejects trailing bytes.
    /// </remarks>
    public static ShaderInventoryPack Read(Stream input, ShaderInventory inventory, string origin)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentException.ThrowIfNullOrWhiteSpace(origin);
        try
        {
            using var reader = new BinaryReader(input, ShaderPackWire.Utf8, true);
            var compilers = ReadHeader(reader, inventory);
            var entries = ReadEntries(reader, inventory);
            if (input.ReadByte() != -1)
            {
                throw new InvalidDataException("The shader pack has bytes after its last entry.");
            }

            return new ShaderInventoryPack(inventory.Identifier, origin, compilers, entries);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("The shader pack is truncated.", exception);
        }
    }

    /// <summary>Reads and checks everything before the entries.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <returns>The recorded compiler identities.</returns>
    /// <exception cref="InvalidDataException">The header is damaged, of another inventory or stale.</exception>
    private static ShaderCompilerIdentity[] ReadHeader(BinaryReader reader, ShaderInventory inventory)
    {
        if (!ShaderPackWire.ReadExact(reader, Magic.Length).AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("The file is not a shader pack (wrong magic).");
        }

        var version = reader.ReadInt32();
        if (version != FormatVersion)
        {
            throw new InvalidDataException($"The shader pack has format {version}; this code reads format {FormatVersion}.");
        }

        var identifier = ShaderPackWire.ReadString(reader, "inventory identifier", out _);
        if (!string.Equals(identifier, inventory.Identifier, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"The shader pack holds the inventory '{identifier}', not '{inventory.Identifier}'.");
        }

        var fingerprint = ShaderPackWire.ReadExact(reader, ShaderInventoryFingerprint.Length);
        var count = reader.ReadInt32();
        if (count < 1 || count > Enum.GetValues<ShaderCompilerFamily>().Length)
        {
            throw new InvalidDataException($"The shader pack records {count} compilers.");
        }

        var compilers = new ShaderCompilerIdentity[count];
        for (var index = 0; index < count; index++)
        {
            var family = (ShaderCompilerFamily)reader.ReadInt32();
            var text = ShaderPackWire.ReadString(reader, "compiler identity", out _);
            if (!Enum.IsDefined(family) || string.IsNullOrWhiteSpace(text) || text.AsSpan().ContainsAny('\r', '\n') ||
                (index > 0 && family <= compilers[index - 1].Family))
            {
                throw new InvalidDataException("The shader pack's compiler identities are damaged.");
            }

            compilers[index] = new ShaderCompilerIdentity(family, text);
        }

        if (!compilers.Select(static compiler => compiler.Family).SequenceEqual(inventory.Compilers))
        {
            throw new InvalidDataException(
                $"The shader pack was compiled by {string.Join(", ", compilers.Select(static compiler => compiler.Family))}; the inventory needs {string.Join(", ", inventory.Compilers)}. Rebuild the pack.");
        }

        var expected = ShaderInventoryFingerprint.Compute(inventory, compilers, inventory.LoadSourceTexts());
        if (!CryptographicOperations.FixedTimeEquals(fingerprint, expected))
        {
            throw new InvalidDataException(
                "The shader pack is stale: its fingerprint does not match this build's sources, keys and options. Rebuild the pack.");
        }

        return compilers;
    }

    /// <summary>Reads every entry and checks the key set and each digest.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <returns>The entries by key.</returns>
    /// <exception cref="InvalidDataException">An entry is damaged, or the key set is not the inventory's.</exception>
    private static Dictionary<string, byte[]> ReadEntries(BinaryReader reader, ShaderInventory inventory)
    {
        var count = reader.ReadInt32();
        if (count != inventory.Permutations.Count)
        {
            throw new InvalidDataException(
                $"The shader pack has {count} entries; the inventory has {inventory.Permutations.Count}.");
        }

        var entries = new Dictionary<string, byte[]>(count, StringComparer.Ordinal);
        long payload = 0;
        foreach (var permutation in inventory.Permutations)
        {
            var key = ShaderPackWire.ReadString(reader, "key", out var keyBytes);
            if (!string.Equals(key, permutation.Key, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"The shader pack holds '{key}' where the inventory's next key is '{permutation.Key}'.");
            }

            var length = ShaderPackWire.ReadLength(reader, ShaderPackWire.MaxBytecodeBytes, "bytecode");
            payload = checked(payload + keyBytes.Length + length);
            if (payload > ShaderPackWire.MaxPayloadBytes)
            {
                throw new InvalidDataException($"The shader pack exceeds {ShaderPackWire.MaxPayloadBytes} bytes.");
            }

            var bytecode = ShaderPackWire.ReadExact(reader, length);
            ShaderPackWire.CheckContainer(bytecode, key);
            var digest = ShaderPackWire.ReadExact(reader, ShaderPackWire.DigestLength);
            if (!CryptographicOperations.FixedTimeEquals(digest, ShaderPackWire.EntryDigest(keyBytes, bytecode)))
            {
                throw new InvalidDataException($"The shader pack entry '{key}' fails its digest.");
            }

            entries.Add(key, bytecode);
        }

        return entries;
    }
}
