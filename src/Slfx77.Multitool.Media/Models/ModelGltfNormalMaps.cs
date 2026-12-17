// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts declared normal green direction and packs a compatible scalar companion into normal-map alpha.</summary>
/// <remarks>
///     Readers identify the normal and scalar channels. This implementation never recognizes a game,
///     filename suffix or native-state kind. Pixel inputs already include any separately admitted Z reconstruction.
///     Both inputs must be data samples, with no color transfer applied. The caller retains source ownership.
/// </remarks>
internal static class ModelGltfNormalMaps
{
    /// <summary>Checks exact sampling compatibility without reading or decoding an image.</summary>
    /// <param name="materialIndex">The source material index used in every result row.</param>
    /// <param name="normal">The normal texture's source image and sampling identity.</param>
    /// <param name="green">The declared source convention; absence remains an explicit unknown assumption.</param>
    /// <param name="specular">An optional scalar companion to merge into the output alpha channel.</param>
    /// <param name="channel">The source component to merge; Red supports decoded BC4 companions.</param>
    /// <param name="cancellationToken">Cancels before and after metadata admission.</param>
    /// <returns>A fixed-key plan; dimensions and exact samples remain pending until application.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An identity or channel is invalid.</exception>
    /// <exception cref="InvalidDataException">A declared texture transform is invalid.</exception>
    internal static ModelGltfNormalMapPlan Plan(int materialIndex, SceneTextureBinding normal,
        SceneNormalGreenConvention? green, SceneTextureBinding? specular = null,
        SceneTextureChannel channel = SceneTextureChannel.Red, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(materialIndex);
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        Validate(normal);
        string? limitation = null;
        if (specular is { } scalar)
        {
            Validate(scalar);
            if (!SameSampling(normal, scalar))
            {
                limitation =
                    "Normal and scalar companion use different sampler identities, coordinate sets or transforms; one packed image cannot retain both bindings.";
            }
        }

        var rows = new List<ModelFidelityRow> { GreenRow(materialIndex, green) };
        if (specular is not null)
        {
            rows.Add(Row(materialIndex, "normal-map/specular-alpha",
                limitation is null ? null : ModelFidelityOutcome.Degraded,
                limitation is null ? "normal-map.merge-pending" : "normal-map.incompatible-sampling",
                limitation ??
                "Sampling identities agree; equal decoded dimensions and exact scalar-to-alpha packing remain pending."));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfNormalMapPlan(materialIndex, normal, specular, channel, green, limitation,
            rows.AsReadOnly());
    }

    /// <summary>
    ///     Preserves red and blue, optionally flips green, and replaces alpha only when a scalar companion was explicitly
    ///     planned.
    /// </summary>
    /// <param name="plan">The immutable sampling and interpretation decision.</param>
    /// <param name="normal">Stable prepared RGBA8 data samples matching the plan's normal occurrence.</param>
    /// <param name="specular">Stable data samples for the planned companion, or null when no merge was requested.</param>
    /// <param name="maximumWorkingBytes">Inclusive byte budget for both borrowed input payloads plus the owned output.</param>
    /// <param name="cancellationToken">Cancels admission and every 1,024 pixels; no partial result is returned.</param>
    /// <returns>One owned image with resolved fixed-key fidelity rows; inputs remain unchanged.</returns>
    /// <exception cref="ArgumentException">The companion's presence differs from the plan.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The working byte budget is not positive.</exception>
    /// <exception cref="NotSupportedException">Sampling domains or decoded dimensions cannot share one image.</exception>
    /// <exception cref="InvalidDataException">The conservative simultaneous pixel allocation exceeds the budget.</exception>
    /// <remarks>
    ///     No resize, interpolation, normal renormalization or source-alpha multiplication occurs.
    ///     PNG encoding and its additional working memory belong to the enclosing image pipeline.
    /// </remarks>
    internal static ModelGltfNormalMapResult Apply(ModelGltfNormalMapPlan plan, DecodedImage normal,
        DecodedImage? specular = null, long maximumWorkingBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(normal);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(plan.Limitation);
        }

        if (plan.Specular is not null != specular is not null)
        {
            throw new ArgumentException("The supplied scalar companion must match the plan's presence.",
                nameof(specular));
        }

        if (specular is not null && (normal.Width != specular.Width || normal.Height != specular.Height))
        {
            throw new NotSupportedException(
                "Normal and scalar companion dimensions differ; packing would require an unapproved resampling step.");
        }

        var bytes = (long)normal.Pixels.Length * 2 + (specular?.Pixels.Length ?? 0);
        if (bytes > maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "Normal-map channel preparation exceeds its simultaneous pixel-byte budget.");
        }

        var output = new byte[normal.Pixels.Length];
        var input = normal.Pixels.Span;
        var scalar = specular is null ? [] : specular.Pixels.Span;
        var invert = plan.Green?.Green == SceneNormalGreen.Down;
        for (var offset = 0; offset < output.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            output[offset] = input[offset];
            output[offset + 1] = invert ? (byte)(255 - input[offset + 1]) : input[offset + 1];
            output[offset + 2] = input[offset + 2];
            output[offset + 3] = specular is null ? input[offset + 3] : Select(scalar, offset, plan.Channel);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfNormalMapResult(new DecodedImage(normal.Width, normal.Height, output),
            ResolvedFidelity(plan, false));
    }

    /// <summary>Reflects green and copies a declared scalar using complete sixteen-bit words without narrowing.</summary>
    /// <param name="plan">The exact sampling and channel decision.</param>
    /// <param name="normal">Prepared RGBA16 normal data.</param>
    /// <param name="specular">An optional equal-sized RGBA16 scalar source, including exact RGBA8 promotion.</param>
    /// <param name="maximumWorkingBytes">Inclusive borrowed inputs and owned output allowance.</param>
    /// <param name="cancellationToken">Cancels admission and every 1,024 pixels.</param>
    /// <returns>An independently owned RGBA16 image with resolved green and scalar rows.</returns>
    internal static ModelGltfNormalMap16Result Apply(ModelGltfNormalMapPlan plan, Rgba16Image normal,
        Rgba16Image? specular = null, long maximumWorkingBytes = 512L * 1024 * 1024,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(normal);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(plan.Limitation);
        }

        if (plan.Specular is not null != specular is not null)
        {
            throw new ArgumentException("The supplied scalar companion must match the plan's presence.",
                nameof(specular));
        }

        if (specular is not null && (normal.Width != specular.Width || normal.Height != specular.Height))
        {
            throw new NotSupportedException(
                "Normal and scalar companion dimensions differ; packing would require an unapproved resampling step.");
        }

        if ((long)normal.Pixels.Length * 2 + (specular?.Pixels.Length ?? 0) > maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "Normal-map channel preparation exceeds its simultaneous pixel-byte budget.");
        }

        var output = normal.Pixels.ToArray();
        var scalar = specular is null ? [] : specular.Pixels.Span;
        var invert = plan.Green?.Green == SceneNormalGreen.Down;
        for (var offset = 0; offset < output.Length; offset += 8)
        {
            if ((offset & 8191) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (invert)
            {
                var green = BinaryPrimitives.ReadUInt16LittleEndian(output.AsSpan(offset + 2));
                BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(offset + 2), (ushort)(ushort.MaxValue - green));
            }

            if (specular is not null)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(output.AsSpan(offset + 6),
                    Select16(scalar, offset, plan.Channel));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfNormalMap16Result(new Rgba16Image(normal.Width, normal.Height, output),
            ResolvedFidelity(plan, true));
    }

    /// <summary>Creates occurrence-local evidence after exact normal/scalar inputs have been successfully prepared.</summary>
    /// <param name="plan">The requesting material's own green convention, provenance and scalar declaration.</param>
    /// <param name="wide">Whether the successful output used complete RGBA16 words rather than RGBA8 bytes.</param>
    /// <returns>Fresh rows with the requesting material identity and unchanged precision-specific descriptions.</returns>
    /// <remarks>Call only after application or a cache hit for the same immutable input bindings and pixel operation.</remarks>
    internal static IReadOnlyList<ModelFidelityRow> ResolvedFidelity(ModelGltfNormalMapPlan plan, bool wide)
    {
        var rows = new List<ModelFidelityRow> { GreenRow(plan.MaterialIndex, plan.Green) };
        if (plan.Specular is not null)
        {
            rows.Add(Row(plan.MaterialIndex, "normal-map/specular-alpha", ModelFidelityOutcome.Converted,
                "normal-map.scalar-packed", wide
                    ? "Equal-sized data samples share one sampling domain. The declared scalar word is copied exactly into RGBA16 alpha; any RGBA8 promotion is exact over 65535. RGB retains only the declared green reflection, without further quantization."
                    : "Equal-sized data samples share one sampling domain. The declared scalar channel is copied byte-for-byte into normal-map alpha; RGB retains only the declared green conversion."));
        }

        return rows.AsReadOnly();
    }

    /// <summary>Compares original sampler identity and exact UV operations without rounding distinct transforms together.</summary>
    /// <param name="first">The normal texture binding.</param>
    /// <param name="second">The proposed scalar companion binding.</param>
    /// <returns>Whether one packed image can use both original sampling operations.</returns>
    private static bool SameSampling(SceneTextureBinding first, SceneTextureBinding second)
    {
        var a = first.Transform ?? SceneTextureTransform.Identity;
        var b = second.Transform ?? SceneTextureTransform.Identity;
        return first.SamplerIndex == second.SamplerIndex &&
               first.EffectiveTextureCoordinateSet == second.EffectiveTextureCoordinateSet &&
               a.Offset == b.Offset && a.Scale == b.Scale && a.Rotation == b.Rotation;
    }

    /// <summary>Validates binding-local identities and transform fields without requiring an application document.</summary>
    /// <param name="binding">The source binding to validate.</param>
    /// <exception cref="ArgumentOutOfRangeException">An image, sampler or coordinate-set index is negative.</exception>
    /// <exception cref="InvalidDataException">The transform contains invalid parameters.</exception>
    private static void Validate(SceneTextureBinding binding)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(binding.ImageIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(binding.SamplerIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(binding.TextureCoordinateSet);
        if (binding.Transform is { } transform)
        {
            _ = transform.ToMatrix();
        }
    }

    /// <summary>Resolves the exact scalar channel or constant selected by the reader.</summary>
    /// <param name="pixels">The companion's tightly packed RGBA8 pixels.</param>
    /// <param name="offset">The current pixel's first byte.</param>
    /// <param name="channel">The explicitly selected component or constant.</param>
    /// <returns>The exact output alpha byte.</returns>
    private static byte Select(ReadOnlySpan<byte> pixels, int offset, SceneTextureChannel channel)
    {
        return channel switch
        {
            SceneTextureChannel.Red => pixels[offset], SceneTextureChannel.Green => pixels[offset + 1],
            SceneTextureChannel.Blue => pixels[offset + 2], SceneTextureChannel.Alpha => pixels[offset + 3],
            SceneTextureChannel.Zero => 0, SceneTextureChannel.One => 255,
            _ => throw new InvalidDataException("The scalar channel is not admitted.")
        };
    }

    /// <summary>Reads the selected full-width scalar or exact unsigned sixteen-bit constant.</summary>
    /// <param name="pixels">Tightly packed little-endian RGBA16.</param>
    /// <param name="offset">The current pixel's first byte.</param>
    /// <param name="channel">The declared scalar component or constant.</param>
    /// <returns>The exact scalar word.</returns>
    private static ushort Select16(ReadOnlySpan<byte> pixels, int offset, SceneTextureChannel channel)
    {
        if (channel == SceneTextureChannel.Zero)
        {
            return 0;
        }

        if (channel == SceneTextureChannel.One)
        {
            return ushort.MaxValue;
        }

        var component = channel switch
        {
            SceneTextureChannel.Red => 0, SceneTextureChannel.Green => 2,
            SceneTextureChannel.Blue => 4, SceneTextureChannel.Alpha => 6,
            _ => throw new InvalidDataException("The scalar channel is not admitted.")
        };
        return BinaryPrimitives.ReadUInt16LittleEndian(pixels[(offset + component)..]);
    }

    /// <summary>Classifies the declared channel conversion separately from whether its source interpretation is established.</summary>
    /// <param name="materialIndex">The original material identity.</param>
    /// <param name="green">The declared direction and evidence, if available.</param>
    /// <returns>A fixed-key green interpretation row without source pixels.</returns>
    private static ModelFidelityRow GreenRow(int materialIndex, SceneNormalGreenConvention? green)
    {
        var known = green is { Provenance: not SceneValueProvenance.Unknown };
        var invert = green?.Green == SceneNormalGreen.Down;
        var description = invert
            ? "Green is reflected across its full unsigned sample range (one minus normalized green); red, blue and existing alpha remain unchanged before any companion packing."
            : "Prepared normal samples retain their green channel; the output uses glTF's increasing-green tangent Y convention.";
        if (!known)
        {
            description +=
                " Source convention evidence is Unknown; the selected handling is not verified game interpretation.";
        }
        else
        {
            description += " Source interpretation provenance: " + green!.Provenance + ".";
        }

        return Row(materialIndex, "normal-map/green", !known ? ModelFidelityOutcome.Degraded :
            invert ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact,
            !known ? "normal-map.green-unknown" : invert ? "normal-map.green-inverted" : "normal-map.green-preserved",
            description);
    }

    /// <summary>Creates a bounded result keyed to the original material rather than its display label.</summary>
    /// <param name="materialIndex">The original material identity.</param>
    /// <param name="feature">The stable feature key within this material.</param>
    /// <param name="outcome">The established result, or null while pixel evidence is pending.</param>
    /// <param name="reason">The invariant classification reason.</param>
    /// <param name="description">The concrete behavior or limitation.</param>
    /// <returns>A source-material fidelity row.</returns>
    private static ModelFidelityRow Row(int materialIndex, string feature, ModelFidelityOutcome? outcome,
        string reason, string description)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, materialIndex),
            feature, outcome, reason, description);
    }
}
