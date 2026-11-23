using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves the original source occurrence and optional element/byte location without retaining parser handles.</summary>
public sealed class SceneSourceLocation
{
    /// <summary>Retains declared provenance without inferring identity from labels or resolving another source.</summary>
    /// <param name="sourceIdentity">The reader's exact stable source identity.</param>
    /// <param name="elementIdentity">An optional original block, record or other element identity within that source.</param>
    /// <param name="byteOffset">Optional nonnegative offset in the decoded source byte stream.</param>
    /// <param name="byteLength">Optional nonnegative byte extent; requires an offset and must not overflow it.</param>
    /// <param name="assetReference">
    ///     The existing asset reference when available, retaining archive occurrence and resource
    ///     identity.
    /// </param>
    /// <exception cref="ArgumentException">Identity is blank or a byte range is inconsistent.</exception>
    public SceneSourceLocation(string sourceIdentity, string? elementIdentity = null,
        long? byteOffset = null, long? byteLength = null, AssetReference? assetReference = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceIdentity);
        if (byteOffset < 0 || byteLength < 0 || (byteLength.HasValue && !byteOffset.HasValue) ||
            (byteLength.HasValue && (Int128)byteOffset!.Value + byteLength.Value > long.MaxValue))
        {
            throw new ArgumentException("The source byte range is negative, unanchored or unrepresentable.",
                nameof(byteOffset));
        }

        SourceIdentity = sourceIdentity;
        ElementIdentity = elementIdentity;
        ByteOffset = byteOffset;
        ByteLength = byteLength;
        AssetReference = assetReference;
    }

    /// <summary>The declared original source identity.</summary>
    public string SourceIdentity { get; }

    /// <summary>The original block or record identity, without interpreting its text as a display name.</summary>
    public string? ElementIdentity { get; }

    /// <summary>The original decoded-stream offset, or null when unknown.</summary>
    public long? ByteOffset { get; }

    /// <summary>The original decoded-stream byte extent, or null when unknown.</summary>
    public long? ByteLength { get; }

    /// <summary>The retained immutable asset occurrence, if the reader has one.</summary>
    public AssetReference? AssetReference { get; }
}
