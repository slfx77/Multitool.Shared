// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Reads bounded encoded-image metadata without decoding pixels or retaining encoded payloads.</summary>
public static class ModelTextureInspector
{
    /// <summary>Copies exact source declarations or inspects the legacy PNG header without cloning image bytes.</summary>
    /// <param name="image">The borrowed immutable image, retained only during this call.</param>
    /// <param name="index">The nonnegative image index in the containing model document.</param>
    /// <param name="cancellationToken">Cancels before inspection and after encoded hashing.</param>
    /// <returns>Independent metadata with explicit unknown fields; malformed legacy headers are not repaired.</returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The image index is negative.</exception>
    /// <exception cref="OperationCanceledException">Inspection was canceled.</exception>
    /// <remarks>
    ///     Source descriptors remain adapter-owned interpretations. No DDS or platform-layout inference occurs.
    ///     Legacy PNG metadata covers IHDR only; it does not prove chunk CRCs or the complete image valid.
    ///     Source metadata takes constant space apart from at most 31 copied mip declarations. Legacy hashing reads
    ///     all encoded bytes once with constant auxiliary space; its synchronous hash checks cancellation on either side.
    /// </remarks>
    public static ModelTextureInfo Inspect(SceneImage image, int index, CancellationToken cancellationToken = default)
    {
        return Inspect(image, index, null, cancellationToken);
    }

    /// <summary>Inspects an exact document image and resolves its explicit palette ordinal to the original label.</summary>
    /// <param name="index">The image ordinal in the supplied document.</param>
    /// <param name="document">The borrowed document supplying independent image and palette domains.</param>
    /// <param name="cancellationToken">Cancels before inspection and after encoded hashing.</param>
    /// <returns>Payload-free texture metadata with an exact palette index and, when bound, its original label.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The image index is outside the document.</exception>
    /// <exception cref="InvalidDataException">The image's palette index is outside the document.</exception>
    public static ModelTextureInfo Inspect(int index, ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if ((uint)index >= (uint)document.Images.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var image = document.Images[index];
        string? palette = null;
        if (image.Source?.PaletteIndex is { } paletteIndex)
        {
            if ((uint)paletteIndex >= (uint)document.Palettes.Count)
            {
                throw new InvalidDataException("An image refers outside the model palette domain.");
            }

            palette = document.Palettes[paletteIndex].Name;
        }

        return Inspect(image, index, palette, cancellationToken);
    }

    /// <summary>Copies declarations with an already resolved optional label, retaining no document or payload reference.</summary>
    private static ModelTextureInfo Inspect(SceneImage image, int index, string? palette,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        cancellationToken.ThrowIfCancellationRequested();
        if (image.Source is { } source)
        {
            var result = new ModelTextureInfo(index, image.Name, source.Descriptor, source.MissingReason,
                source.Container, source.Original?.Sha256, source.PaletteIndex, palette);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        var content = image.LegacyContent;
        var descriptor = ReadPngDescriptor(image, content);
        var hash = Convert.ToHexStringLower(SHA256.HashData(content));
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelTextureInfo(index, image.Name, descriptor, null, descriptor is null ? null : "PNG", hash);
    }

    /// <summary>Reads valid PNG storage declarations from IHDR while leaving invalid headers entirely unknown.</summary>
    /// <param name="image">The borrowed image supplying already declared legacy lower mip dimensions.</param>
    /// <param name="content">The borrowed legacy encoded content.</param>
    /// <returns>A header-derived storage descriptor, or null if a required IHDR field is invalid.</returns>
    /// <remarks>No pixel decode, chunk traversal, CRC check, palette inference, or color-space assumption occurs.</remarks>
    private static SceneTextureDescriptor? ReadPngDescriptor(SceneImage image, ReadOnlySpan<byte> content)
    {
        int width;
        int height;
        try
        {
            (width, height) = SceneImagePngHeader.Dimensions(content);
        }
        catch (InvalidDataException)
        {
            return null;
        }

        if (content[26] != 0 || content[27] != 0 || content[28] > 1)
        {
            return null;
        }

        var depth = content[24];
        var colorType = content[25];
        var (channels, componentCount) = colorType switch
        {
            0 when depth is 1 or 2 or 4 or 8 or 16 => (SceneTextureChannels.Luminance, 1),
            2 when depth is 8 or 16 => (SceneTextureChannels.Rgb, 3),
            3 when depth is 1 or 2 or 4 or 8 => (SceneTextureChannels.Indexed, 1),
            4 when depth is 8 or 16 => (SceneTextureChannels.LuminanceAlpha, 2),
            6 when depth is 8 or 16 => (SceneTextureChannels.Rgba, 4),
            _ => (SceneTextureChannels.Unknown, 0)
        };
        if (componentCount == 0)
        {
            return null;
        }

        var levels = new List<SceneTextureMip>(image.MipLevels.Count + 1)
        {
            new(0, SceneTextureMipPresence.Authored, width, height)
        };
        var previousWidth = width;
        var previousHeight = height;
        for (var index = 0; index < image.MipLevels.Count; index++)
        {
            var mip = image.MipLevels[index];
            if (mip.Width > previousWidth || mip.Height > previousHeight)
            {
                return null;
            }

            levels.Add(new SceneTextureMip(index + 1, SceneTextureMipPresence.Authored, mip.Width, mip.Height));
            previousWidth = mip.Width;
            previousHeight = mip.Height;
        }

        return new SceneTextureDescriptor(width, height, mipLevels: levels, bitsPerPixel: depth * componentCount,
            channels: channels, compression: "None");
    }
}
