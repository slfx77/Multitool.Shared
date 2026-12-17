// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.IO;

/// <summary>Retains decoded text and provenance from the same complete encoded read, without retaining encoded bytes.</summary>
public sealed class SourceTextReadResult
{
    /// <summary>Captures the owned text and completed raw-byte digest after decoding and extent validation succeed.</summary>
    /// <param name="text">The complete strictly decoded UTF-8 text, including any leading U+FEFF.</param>
    /// <param name="byteCount">The number of original encoded bytes included in the digest.</param>
    /// <param name="sha256">The lowercase hexadecimal SHA-256 of those original bytes.</param>
    internal SourceTextReadResult(string text, int byteCount, string sha256)
    {
        Text = text;
        ByteCount = byteCount;
        Sha256 = sha256;
    }

    /// <summary>Gets the complete decoded text; a leading UTF-8 BOM is retained as U+FEFF.</summary>
    public string Text { get; }

    /// <summary>Gets the original encoded byte count, including any BOM.</summary>
    public int ByteCount { get; }

    /// <summary>Gets the lowercase SHA-256 of the original encoded bytes, including any BOM.</summary>
    public string Sha256 { get; }
}
