// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Retains encoded texture metadata without retaining images, descriptors, or encoded payloads.</summary>
/// <remarks>Unknown metadata remains explicit. Mip rows describe declared levels and do not prove a complete chain.</remarks>
public sealed class ModelTextureInfo
{
    /// <summary>Copies metadata and immutable mip declarations without retaining their source descriptor.</summary>
    /// <param name="index">The exact image index in its model document.</param>
    /// <param name="name">The original image label, independent of identity.</param>
    /// <param name="descriptor">Original storage declarations, or absent metadata for an invalid legacy header.</param>
    /// <param name="missingReason">The reader's explicit unresolved-content reason.</param>
    /// <param name="container">The original container declaration or a recognized legacy container.</param>
    /// <param name="sha256">The original encoded content digest, never a replacement payload's digest.</param>
    /// <param name="paletteIndex">The exact source palette ordinal, even when its label cannot be resolved.</param>
    /// <param name="palette">The palette's label resolved from the containing document, or null without that context.</param>
    internal ModelTextureInfo(int index, string name, SceneTextureDescriptor? descriptor,
        string? missingReason, string? container, string? sha256, int? paletteIndex = null, string? palette = null)
    {
        Index = index;
        Name = name;
        Width = descriptor?.Width;
        Height = descriptor?.Height;
        BitsPerPixel = descriptor?.BitsPerPixel;
        Channels = descriptor?.Channels ?? SceneTextureChannels.Unknown;
        Compression = descriptor?.Compression;
        MissingReason = missingReason;
        Container = container;
        Layout = descriptor?.Layout;
        MipLevels = Array.AsReadOnly(descriptor?.MipLevels.ToArray() ?? []);
        ColorSpace = descriptor?.ColorSpace;
        ColorSpaceProvenance = descriptor?.ColorSpaceProvenance;
        ColorSpaceEvidence = descriptor?.ColorSpaceEvidence;
        Sha256 = sha256;
        PaletteIndex = paletteIndex;
        Palette = palette;
    }

    /// <summary>The image's exact document index; duplicate labels remain separate entries.</summary>
    public int Index { get; }

    /// <summary>The original image label.</summary>
    public string Name { get; }

    /// <summary>The original width, or null when unknown.</summary>
    public int? Width { get; }

    /// <summary>The original height, or null when unknown.</summary>
    public int? Height { get; }

    /// <summary>The stored sample bits per pixel, independent of encoded file length and padding.</summary>
    public double? BitsPerPixel { get; }

    /// <summary>The original stored channels, without display-channel reconstruction.</summary>
    public SceneTextureChannels Channels { get; }

    /// <summary>The stored sample compression, or null when unknown; container compression is separate.</summary>
    public string? Compression { get; }

    /// <summary>
    ///     The reader's explicit missing-content reason, or null; absent original bytes alone do not imply missing
    ///     content.
    /// </summary>
    public string? MissingReason { get; }

    /// <summary>The original container, independent of lossless or generated replacement containers.</summary>
    public string? Container { get; }

    /// <summary>The original storage layout, or null when unknown.</summary>
    public string? Layout { get; }

    /// <summary>An owned list of immutable declared mip rows, preserving gaps and each presence classification.</summary>
    public IReadOnlyList<SceneTextureMip> MipLevels { get; }

    /// <summary>The source color-space declaration, including Unknown, or null without metadata.</summary>
    public SceneColorSpace? ColorSpace { get; }

    /// <summary>The evidence category for the original color-space declaration, or null without metadata.</summary>
    public SceneValueProvenance? ColorSpaceProvenance { get; }

    /// <summary>The reader's color-space evidence, preserved verbatim.</summary>
    public string? ColorSpaceEvidence { get; }

    /// <summary>The lowercase original content SHA-256 digest, or null when no original payload exists.</summary>
    public string? Sha256 { get; }

    /// <summary>The exact document palette ordinal; duplicate palette labels remain independent identities.</summary>
    public int? PaletteIndex { get; }

    /// <summary>The bound palette's original label, or null without a palette binding or containing document.</summary>
    public string? Palette { get; }
}
