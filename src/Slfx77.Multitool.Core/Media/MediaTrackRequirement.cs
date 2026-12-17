// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Media;

/// <summary>Identifies one source track that must be selected and supported before playback is admitted.</summary>
public sealed record MediaTrackRequirement
{
    /// <summary>Records an adapter-established requirement without opening or identifying media.</summary>
    /// <param name="kind">The required selected audio or video kind.</param>
    /// <param name="nativeId">Optional original stream identity, compared ordinally rather than by display label.</param>
    /// <param name="codec">Optional invariant decoding interpretation, compared ordinally.</param>
    /// <exception cref="ArgumentException">A supplied identity or codec is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not audio or video.</exception>
    public MediaTrackRequirement(DecodedMediaKind kind, string? nativeId = null, string? codec = null)
    {
        if (kind is not (DecodedMediaKind.Audio or DecodedMediaKind.Video))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (nativeId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nativeId);
        }

        if (codec is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(codec);
        }

        Kind = kind;
        NativeId = nativeId;
        Codec = codec;
    }

    /// <summary>The kind that must be selected.</summary>
    public DecodedMediaKind Kind { get; }

    /// <summary>The optional original stream identity; a count or label cannot establish it.</summary>
    public string? NativeId { get; }

    /// <summary>The optional invariant codec interpretation required for that occurrence.</summary>
    public string? Codec { get; }
}
