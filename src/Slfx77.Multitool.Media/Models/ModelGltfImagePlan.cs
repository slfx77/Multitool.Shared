// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains one metadata-only image recipe and its exact borrowed immutable source.</summary>
internal sealed class ModelGltfImagePlan
{
    /// <summary>Freezes a supported recipe or explicit limitation without allocating pixel or encoded-output storage.</summary>
    /// <param name="source">The exact immutable source image retained during preparation.</param>
    /// <param name="sourceImageIndex">Its unchanged original document index.</param>
    /// <param name="payload">The selected payload, or null for legacy PNG content.</param>
    /// <param name="recipe">The shared preparation identity; unsupported plans are never executed.</param>
    /// <param name="width">Validated level-zero width, or zero for an unsupported plan.</param>
    /// <param name="height">Validated level-zero height, or zero for an unsupported plan.</param>
    /// <param name="requiredWorkingBytes">Conservative inclusive input/output memory admission.</param>
    /// <param name="requiredPixelWorkingBytes">
    ///     Separate admission for decoding and later re-encoding, including PNG copy
    ///     recipes.
    /// </param>
    /// <param name="maximumPngBytes">The encoded PNG output allocation bound.</param>
    /// <param name="normal">The explicitly admitted signed or unsigned normal-Z rule, if present.</param>
    /// <param name="dds">Selected DDS encoded metadata, if applicable.</param>
    /// <param name="limitationCode">A concrete unsupported reason, or null for a supported recipe.</param>
    /// <param name="pixelLimitationCode">A limitation specific to RGBA8 preparation, independent of encoded preservation.</param>
    /// <param name="description">The bounded description of supported handling or its limitation.</param>
    /// <param name="fidelity">Small pending or resolved rows, copied independently of payload bytes.</param>
    internal ModelGltfImagePlan(SceneImage source, int sourceImageIndex, SceneImagePayload? payload,
        string recipe, int width, int height, long requiredWorkingBytes, long requiredPixelWorkingBytes,
        long maximumPngBytes,
        SceneNormalZReconstruction? normal, DdsImageInfo? dds, string? limitationCode, string? pixelLimitationCode,
        string description, IEnumerable<ModelFidelityRow> fidelity)
    {
        Source = source;
        SourceImageIndex = sourceImageIndex;
        Payload = payload;
        Recipe = recipe;
        Width = width;
        Height = height;
        RequiredWorkingBytes = requiredWorkingBytes;
        RequiredPixelWorkingBytes = requiredPixelWorkingBytes;
        MaximumPngBytes = maximumPngBytes;
        Normal = normal;
        Dds = dds;
        LimitationCode = limitationCode;
        Description = description;
        PixelLimitationCode = pixelLimitationCode;
        Fidelity = Array.AsReadOnly(fidelity.ToArray());
    }

    /// <summary>The exact source image retained by the full document; no source owner is acquired.</summary>
    internal SceneImage Source { get; }

    /// <summary>The original document image index used by every fidelity row.</summary>
    internal int SourceImageIndex { get; }

    /// <summary>The selected original, standard or derived payload; null selects the legacy PNG bytes.</summary>
    internal SceneImagePayload? Payload { get; }

    /// <summary>The explicit preservation, integer conversion or signed-normal PNG16 recipe.</summary>
    internal string Recipe { get; }

    /// <summary>The validated level-zero width.</summary>
    internal int Width { get; }

    /// <summary>The validated level-zero height.</summary>
    internal int Height { get; }

    /// <summary>
    ///     Conservative working-byte admission, including retained source payloads and simultaneously owned conversion
    ///     buffers.
    /// </summary>
    internal long RequiredWorkingBytes { get; }

    /// <summary>Separate conservative decoding and later encoding admission; a PNG copy requires only RequiredWorkingBytes.</summary>
    internal long RequiredPixelWorkingBytes { get; }

    /// <summary>The conservative encoded-output bound, covering preserved PNG or sample-precision-matched PNG encoding.</summary>
    internal long MaximumPngBytes { get; }

    /// <summary>The single explicitly admitted RG normal reconstruction rule, if any.</summary>
    internal SceneNormalZReconstruction? Normal { get; }

    /// <summary>The selected DDS metadata, without a source payload owner.</summary>
    internal DdsImageInfo? Dds { get; }

    /// <summary>Whether Apply may execute this recipe; false never permits placeholder pixels.</summary>
    internal bool IsSupported => LimitationCode is null;

    /// <summary>Whether the selected recipe admits RGBA8 preparation, independently of encoded preservation support.</summary>
    internal bool CanPreparePixels => IsSupported && PixelLimitationCode is null;

    /// <summary>Whether DDS16 or explicitly interpreted signed BC5 admits independent RGBA16 preparation.</summary>
    internal bool CanPreparePixels16 => IsSupported && Recipe is "dds16-to-png" or "dds-snorm-normal-to-png16";

    /// <summary>Whether normal channel processing can retain the selected sample precision.</summary>
    internal bool CanPrepareNormalPixels => CanPreparePixels || CanPreparePixels16;

    /// <summary>An explicit higher-precision or allocation limitation for pixel preparation, or null.</summary>
    internal string? PixelLimitationCode { get; }

    /// <summary>The exact unsupported-image reason, or null.</summary>
    internal string? LimitationCode { get; }

    /// <summary>The supported handling or concrete limitation.</summary>
    internal string Description { get; }

    /// <summary>The planned classifications, with pixel conversion and normal measurement left pending.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>The exact borrowed bytes used for planning and application.</summary>
    internal ReadOnlySpan<byte> Content => Payload is { } payload ? payload.Content : Source.LegacyContent;
}
