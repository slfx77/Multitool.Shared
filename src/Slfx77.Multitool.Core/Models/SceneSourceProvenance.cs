// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an adapter-supplied relative source path and the digest of its original model bytes.</summary>
/// <remarks>
///     This is a declaration, not a filesystem lookup or a replacement for asset occurrence identity.
///     The reader must compute the digest from the same original input it interpreted; writers never infer it
///     from display labels, native metadata, prepared images or another writer's output.
/// </remarks>
public sealed record SceneSourceProvenance
{
    /// <summary>The maximum relative path length retained in one document.</summary>
    public const int MaximumPathCharacters = 16384;

    /// <summary>Validates portable provenance without opening the input or hashing another copy.</summary>
    /// <param name="relativePath">A nonrooted path within the input source; slash separators are canonicalized.</param>
    /// <param name="sha256">The original model payload's exactly 64 hexadecimal SHA-256 digits.</param>
    /// <exception cref="ArgumentException">
    ///     The path is empty, rooted, contains traversal/control components,
    ///     exceeds its budget, or the digest is malformed.
    /// </exception>
    public SceneSourceProvenance(string relativePath, string sha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        if (relativePath.Length > MaximumPathCharacters || relativePath[0] is '/' or '\\' ||
            (relativePath.Length > 1 && relativePath[1] == ':') || relativePath.Any(char.IsControl))
        {
            throw new ArgumentException(
                "Source provenance requires a bounded relative path without root or control characters.",
                nameof(relativePath));
        }

        var normalized = relativePath.Replace('\\', '/');
        if (normalized.Split('/').Any(static part => part.Length == 0 || part is "." or ".."))
        {
            throw new ArgumentException("Source provenance cannot contain empty or traversal path components.",
                nameof(relativePath));
        }

        if (sha256.Length != 64 || sha256.Any(static value => !Uri.IsHexDigit(value)))
        {
            throw new ArgumentException("Source provenance requires exactly 64 hexadecimal SHA-256 digits.",
                nameof(sha256));
        }

        RelativePath = normalized;
        Sha256 = sha256.ToLowerInvariant();
    }

    /// <summary>The canonical slash-separated path relative to the original asset source.</summary>
    public string RelativePath { get; }

    /// <summary>The lowercase SHA-256 digest declared by the reader for the original model payload.</summary>
    public string Sha256 { get; }
}
