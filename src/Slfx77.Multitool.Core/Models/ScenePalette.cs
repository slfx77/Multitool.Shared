// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns exact source palette data and reader-expanded colors with independent interpretation evidence.</summary>
/// <remarks>
///     Entry order, duplicate colors and auxiliary table occurrences remain significant. Shared never
///     decodes the original encoding, executes a rule, cycles entries or applies transparency to expanded colors.
/// </remarks>
public sealed class ScenePalette
{
    /// <summary>The inclusive maximum number of expanded source entries.</summary>
    public const int MaximumEntries = 65536;

    /// <summary>The inclusive maximum number of ordered auxiliary table occurrences.</summary>
    public const int MaximumAuxiliaryTables = 64;

    /// <summary>The inclusive aggregate byte bound for original content and auxiliary table content.</summary>
    public const int MaximumRawBytes = 64 * 1024 * 1024;

    /// <summary>The inclusive aggregate UTF-16 character bound for all retained palette metadata.</summary>
    public const int MaximumTextCharacters = 1024 * 1024;

    /// <summary>The inclusive UTF-16 bound for display labels, container identities and each source-location string.</summary>
    public const int MaximumNameCharacters = 4096;

    private readonly byte[] _original;

    /// <summary>Snapshots bounded original content, expanded entries and source interpretations without running them.</summary>
    /// <param name="name">The source display label, possibly empty; it is not a palette identity.</param>
    /// <param name="encoding">The declared original storage encoding, including explicit Unknown.</param>
    /// <param name="container">The nonblank original container identity.</param>
    /// <param name="original">Original bytes copied once; null means absent, distinct from an explicitly empty buffer.</param>
    /// <param name="entries">Expanded RGBA entries in original order; an empty unresolved domain is permitted.</param>
    /// <param name="expansionRule">The explicit expansion interpretation and its evidence category.</param>
    /// <param name="location">Original source provenance; a known extent must match retained original bytes.</param>
    /// <param name="transparentIndices">Distinct expanded-entry indices in declared order; no alpha bytes are changed.</param>
    /// <param name="transparencyRule">
    ///     Required for nonempty transparent indices. Empty indices with no rule remain
    ///     unspecified.
    /// </param>
    /// <param name="auxiliaryTables">Ordered original tables; repeated names and repeated table objects are retained.</param>
    /// <exception cref="ArgumentException">
    ///     An interpretation is missing, metadata is blank, indices repeat, or a range
    ///     conflicts.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An enum, transparent index, byte, text or enumeration bound is invalid.</exception>
    /// <remarks>
    ///     Lazy producers are bounded during enumeration and disposed on failure. Encoded length is never
    ///     inferred from Encoding; native headers, padding and reader-specific storage remain exact source data.
    /// </remarks>
    public ScenePalette(string name, ScenePaletteEncoding encoding, string container, ReadOnlyMemory<byte>? original,
        IEnumerable<ScenePaletteEntry> entries, ScenePaletteRule expansionRule, SceneSourceLocation? location = null,
        IEnumerable<int>? transparentIndices = null, ScenePaletteRule? transparencyRule = null,
        IEnumerable<ScenePaletteTable>? auxiliaryTables = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(expansionRule);
        if (!Enum.IsDefined(encoding))
        {
            throw new ArgumentOutOfRangeException(nameof(encoding));
        }

        long rawBytes = original?.Length ?? 0;
        if (rawBytes > MaximumRawBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(original), "The palette original exceeds its byte budget.");
        }

        var characters = ScenePaletteValidation.Text(name, nameof(name), MaximumNameCharacters, true) +
                         ScenePaletteValidation.Text(container, nameof(container), MaximumNameCharacters) +
                         ScenePaletteValidation.Location(location, original?.Length) +
                         expansionRule.RetainedTextCharacters +
                         (transparencyRule?.RetainedTextCharacters ?? 0);
        CheckTextBudget(characters);
        var copiedEntries = CopyEntries(entries);
        var copiedTransparent = CopyTransparency(transparentIndices, transparencyRule, copiedEntries.Count);
        var tables = new List<ScenePaletteTable>();
        foreach (var table in auxiliaryTables ?? [])
        {
            if (tables.Count == MaximumAuxiliaryTables)
            {
                throw new ArgumentOutOfRangeException(nameof(auxiliaryTables),
                    "The palette auxiliary-table count exceeds its budget.");
            }

            if (table is null)
            {
                throw new ArgumentException("A palette auxiliary table cannot be null.", nameof(auxiliaryTables));
            }

            rawBytes += table.ByteLength;
            if (rawBytes > MaximumRawBytes)
            {
                throw new ArgumentOutOfRangeException(nameof(auxiliaryTables),
                    "The palette original and tables exceed their combined byte budget.");
            }

            characters += table.RetainedTextCharacters;
            CheckTextBudget(characters);
            tables.Add(table);
        }

        Name = name;
        Encoding = encoding;
        Container = container;
        Location = location;
        Entries = copiedEntries;
        ExpansionRule = expansionRule;
        TransparentIndices = copiedTransparent;
        TransparencyRule = transparencyRule;
        AuxiliaryTables = tables.AsReadOnly();
        HasOriginalContent = original.HasValue;
        _original = original?.ToArray() ?? [];
        OriginalSha256 = HasOriginalContent ? Convert.ToHexStringLower(SHA256.HashData(_original)) : null;
        RetainedByteLength = rawBytes + 4L * (Entries.Count + TransparentIndices.Count);
        RetainedTextCharacters = characters;
    }

    /// <summary>The original display label; duplicate labels remain distinct document occurrences.</summary>
    public string Name { get; }

    /// <summary>The reader-declared original encoding, independent of its expanded entries.</summary>
    public ScenePaletteEncoding Encoding { get; }

    /// <summary>The original container identity, retained even when original content is absent.</summary>
    public string Container { get; }

    /// <summary>Original source location without a retained parser or stream.</summary>
    public SceneSourceLocation? Location { get; }

    /// <summary>Owned expanded RGBA entries in original order, including duplicate colors.</summary>
    public IReadOnlyList<ScenePaletteEntry> Entries { get; }

    /// <summary>The declared expansion rule and evidence; never executed by Shared.</summary>
    public ScenePaletteRule ExpansionRule { get; }

    /// <summary>Owned distinct source-entry indices in declaration order; they do not modify Entries.</summary>
    public IReadOnlyList<int> TransparentIndices { get; }

    /// <summary>Optional transparency interpretation; null with empty indices means unspecified.</summary>
    public ScenePaletteRule? TransparencyRule { get; }

    /// <summary>Immutable table occurrences retaining order and duplicate names.</summary>
    public IReadOnlyList<ScenePaletteTable> AuxiliaryTables { get; }

    /// <summary>Whether original bytes were supplied, including an explicitly empty buffer.</summary>
    public bool HasOriginalContent { get; }

    /// <summary>The retained original byte count; presence is reported independently.</summary>
    public int OriginalByteLength => _original.Length;

    /// <summary>The lowercase SHA-256 of retained original bytes, or null when original content is absent.</summary>
    public string? OriginalSha256 { get; }

    /// <summary>Borrows original bytes without copying; absence and empty content both expose an empty span.</summary>
    public ReadOnlySpan<byte> OriginalContent => _original;

    /// <summary>Aggregate raw/table bytes plus four bytes per expanded entry and transparent index.</summary>
    internal long RetainedByteLength { get; }

    /// <summary>Aggregate retained UTF-16 metadata characters, including rule, table and source-location text.</summary>
    internal long RetainedTextCharacters { get; }

    /// <summary>Returns an independent original-byte copy without changing the separate content-presence declaration.</summary>
    /// <returns>The exact source bytes, or an empty array when absent or explicitly empty.</returns>
    public byte[] CopyOriginalContent()
    {
        return (byte[])_original.Clone();
    }

    /// <summary>Copies at most the declared entry limit while preserving order and repeated colors.</summary>
    private static ReadOnlyCollection<ScenePaletteEntry> CopyEntries(IEnumerable<ScenePaletteEntry> entries)
    {
        var result = new List<ScenePaletteEntry>();
        foreach (var entry in entries)
        {
            if (result.Count == MaximumEntries)
            {
                throw new ArgumentOutOfRangeException(nameof(entries),
                    "Expanded palette entries exceed their count budget.");
            }

            result.Add(entry);
        }

        return result.AsReadOnly();
    }

    /// <summary>Copies distinct in-range indices without sorting them or inferring an alpha policy.</summary>
    private static ReadOnlyCollection<int> CopyTransparency(IEnumerable<int>? indices, ScenePaletteRule? rule,
        int entryCount)
    {
        var result = new List<int>();
        var seen = new HashSet<int>();
        foreach (var index in indices ?? [])
        {
            if (rule is null)
            {
                throw new ArgumentException("Declared transparent indices require a transparency rule.", nameof(rule));
            }

            if ((uint)index >= (uint)entryCount)
            {
                throw new ArgumentOutOfRangeException(nameof(indices),
                    "A transparent index is outside the expanded palette domain.");
            }

            if (!seen.Add(index))
            {
                throw new ArgumentException("A palette transparent index cannot repeat.", nameof(indices));
            }

            result.Add(index);
        }

        return result.AsReadOnly();
    }

    /// <summary>Rejects aggregate text before copying any original palette bytes.</summary>
    private static void CheckTextBudget(long characters)
    {
        if (characters > MaximumTextCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(characters),
                "Palette metadata exceeds its aggregate text budget.");
        }
    }
}
