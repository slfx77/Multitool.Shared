// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Owns a decoded PNG default image, optional animation, and unmodified source metadata payloads.</summary>
internal sealed class PngImageSequence
{
    /// <summary>Gets the full canvas width.</summary>
    internal int Width { get; init; }

    /// <summary>Gets the full canvas height.</summary>
    internal int Height { get; init; }

    /// <summary>Gets the output sample size, either eight or sixteen bits.</summary>
    internal int BitsPerSample { get; init; }

    /// <summary>Gets the original PNG color type for metadata interpretation.</summary>
    internal byte SourceColorType { get; init; }

    /// <summary>Gets the original PNG sample or palette-index depth.</summary>
    internal byte SourceBitDepth { get; init; }

    /// <summary>Gets whether an animation control chunk was present, including a single-frame animation.</summary>
    internal bool HasAnimation { get; init; }

    /// <summary>Gets whether Frames[0], the PNG default image, also belongs to the animation.</summary>
    internal bool AnimateRootFrame { get; init; }

    /// <summary>Gets the original number of animation plays; zero means indefinite playback.</summary>
    internal uint RepeatCount { get; init; }

    /// <summary>Gets owned complete canvases, including an excluded default image at index zero when present.</summary>
    internal List<PngImageFrame> Frames { get; } = [];

    /// <summary>Gets source ancillary chunks and PLTE in their original order, without animation or image-data chunks.</summary>
    internal List<(string Type, byte[] Data)> Metadata { get; } = [];

    /// <summary>Gets indices of metadata originally following IDAT, preserving unknown safe-chunk ordering.</summary>
    internal HashSet<int> MetadataAfterImageData { get; } = [];

    /// <summary>
    ///     Gets or sets an explicitly converted eight-bit RGB background suggestion, separate from original metadata
    ///     layout.
    /// </summary>
    internal byte[]? ConvertedBackground { get; set; }

    /// <summary>Gets or sets whether root alpha was replaced, invalidating its original alpha significant-bit declaration.</summary>
    internal bool AlphaWasReplaced { get; set; }
}
