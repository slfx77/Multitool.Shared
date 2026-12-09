// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Computes the format-2 fingerprint of a pack: its inventory, compilers, source texts and permutations.</summary>
/// <remarks>
///     SHA-256 over length-prefixed strict UTF-8 fields and little-endian integers, in this order: the domain string
///     <c>Multitool shader pack format 2</c>; the inventory identifier; every compiler identity, ordered by family; every
///     root and include text with its canonical name, ordered ordinally by name; every permutation, ordered ordinally by
///     key, with its key, source, entry point, stage, profile, ordered definitions, ordered prepended definitions and
///     canonical options. Every field is prefixed, so no two different inputs share an encoding.
/// </remarks>
internal static class ShaderInventoryFingerprint
{
    /// <summary>The fingerprint's length in bytes.</summary>
    internal const int Length = 32;

    /// <summary>The domain string that starts every format-2 fingerprint.</summary>
    private const string Domain = "Multitool shader pack format 2";

    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>Computes the fingerprint.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="compilers">The compiler identities, one per family, ordered by family.</param>
    /// <param name="sourceTexts">The inventory's root and include texts by canonical name, ordered ordinally by name.</param>
    /// <returns>A new 32-byte fingerprint.</returns>
    internal static byte[] Compute(ShaderInventory inventory, IReadOnlyList<ShaderCompilerIdentity> compilers,
        IReadOnlyDictionary<string, string> sourceTexts)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hash, Domain);
        AppendString(hash, inventory.Identifier);
        AppendInt32(hash, compilers.Count);
        foreach (var compiler in compilers)
        {
            AppendInt32(hash, (int)compiler.Family);
            AppendString(hash, compiler.Text);
        }

        AppendInt32(hash, sourceTexts.Count);
        foreach (var (name, text) in sourceTexts.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            AppendString(hash, name);
            AppendString(hash, text);
        }

        AppendInt32(hash, inventory.Permutations.Count);
        foreach (var permutation in inventory.Permutations)
        {
            AppendString(hash, permutation.Key);
            AppendString(hash, permutation.SourceName);
            AppendString(hash, permutation.EntryPoint);
            AppendInt32(hash, (int)permutation.Stage);
            AppendString(hash, permutation.Profile);
            AppendDefinitions(hash, permutation.Definitions);
            AppendDefinitions(hash, permutation.PrependedDefinitions);
            AppendString(hash, permutation.Options.ToString());
        }

        return hash.GetHashAndReset();
    }

    /// <summary>Appends a count, then each definition's name and value; a missing value is written as -1.</summary>
    /// <param name="hash">The hash state.</param>
    /// <param name="definitions">The definitions in order.</param>
    private static void AppendDefinitions(IncrementalHash hash, IReadOnlyList<ShaderMacro> definitions)
    {
        AppendInt32(hash, definitions.Count);
        foreach (var definition in definitions)
        {
            AppendString(hash, definition.Name ?? string.Empty);
            if (definition.Definition is null)
            {
                AppendInt32(hash, -1);
            }
            else
            {
                AppendString(hash, definition.Definition);
            }
        }
    }

    /// <summary>Appends a string's strict UTF-8 byte count and bytes.</summary>
    /// <param name="hash">The hash state.</param>
    /// <param name="value">The string.</param>
    private static void AppendString(IncrementalHash hash, string value)
    {
        var bytes = Utf8.GetBytes(value);
        AppendInt32(hash, bytes.Length);
        hash.AppendData(bytes);
    }

    /// <summary>Appends a little-endian 32-bit integer.</summary>
    /// <param name="hash">The hash state.</param>
    /// <param name="value">The integer.</param>
    private static void AppendInt32(IncrementalHash hash, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.AppendData(bytes);
    }
}
