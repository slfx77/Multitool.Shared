// SPDX-License-Identifier: 0BSD
using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns a named original palette auxiliary table without interpreting ramps, ranges or native values.</summary>
public sealed class ScenePaletteTable
{
    /// <summary>The maximum UTF-16 length of the table's reader-declared storage encoding.</summary>
    public const int MaximumEncodingCharacters = 256;
    private readonly byte[] _content;

    /// <summary>Checks metadata and byte budgets before copying and hashing the exact source table.</summary>
    /// <param name="name">A nonblank source table name; repeated names remain separate ordered declarations.</param>
    /// <param name="encoding">A nonblank reader-defined storage encoding, preserved without interpretation.</param>
    /// <param name="container">The original container identity, independent of the table's name or encoding.</param>
    /// <param name="content">Exact original bytes, including an explicitly empty table.</param>
    /// <param name="location">Optional original source location; a known byte length must match this content.</param>
    /// <param name="interpretation">Optional rule and evidence for the table's meaning; never executed by Shared.</param>
    /// <exception cref="ArgumentException">A name or declaration is blank, or the source extent conflicts.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A byte or text budget is exceeded.</exception>
#pragma warning disable SYSLIB1225 // Model dumps use the registered write-only converter, never generated constructor binding.
    public ScenePaletteTable(string name, string encoding, string container, ReadOnlySpan<byte> content,
        SceneSourceLocation? location = null, ScenePaletteRule? interpretation = null)
    {
        var characters = ScenePaletteValidation.Text(name, nameof(name), ScenePalette.MaximumNameCharacters) +
            ScenePaletteValidation.Text(encoding, nameof(encoding), MaximumEncodingCharacters) +
            ScenePaletteValidation.Text(container, nameof(container), ScenePalette.MaximumNameCharacters) +
            ScenePaletteValidation.Location(location, content.Length) + (interpretation?.RetainedTextCharacters ?? 0);
        if (content.Length > ScenePalette.MaximumRawBytes)
            throw new ArgumentOutOfRangeException(nameof(content), "The palette table exceeds its byte budget.");
        if (characters > ScenePalette.MaximumTextCharacters)
            throw new ArgumentOutOfRangeException(nameof(name), "The palette table exceeds its text budget.");
        Name = name;
        Encoding = encoding;
        Container = container;
        Location = location;
        Interpretation = interpretation;
        RetainedTextCharacters = characters;
        _content = content.ToArray();
        Sha256 = Convert.ToHexStringLower(SHA256.HashData(_content));
    }
#pragma warning restore SYSLIB1225

    /// <summary>The original table name; duplicate names do not merge table occurrences.</summary>
    public string Name { get; }
    /// <summary>The exact declared storage encoding; no values are converted.</summary>
    public string Encoding { get; }
    /// <summary>The original source container identity.</summary>
    public string Container { get; }
    /// <summary>Original byte and asset-occurrence provenance, without a retained source handle.</summary>
    public SceneSourceLocation? Location { get; }
    /// <summary>Optional table interpretation and supporting evidence.</summary>
    public ScenePaletteRule? Interpretation { get; }
    /// <summary>The exact retained source-byte count.</summary>
    public int ByteLength => _content.Length;
    /// <summary>The lowercase SHA-256 of the owned bytes.</summary>
    public string Sha256 { get; }
    /// <summary>Borrows exact source bytes without allocating another copy.</summary>
#pragma warning disable SYSLIB1225 // ModelDumpPaletteTableJsonConverter writes the exact span through bounded output.
    public ReadOnlySpan<byte> Content => _content;
#pragma warning restore SYSLIB1225
    /// <summary>Retained text charged to the containing palette's aggregate budget.</summary>
    internal long RetainedTextCharacters { get; }

    /// <summary>Returns independent source bytes; mutations cannot change the owned table.</summary>
    /// <returns>The complete source table in caller-owned storage.</returns>
    public byte[] CopyContent() => (byte[])_content.Clone();
}
