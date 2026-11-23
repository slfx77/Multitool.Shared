// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Slfx77.Multitool.Media.Processing.Images;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Admits one adapter-produced BC5 signed Float32 projection after comparing it to the original block equations.</summary>
internal static class BlendSnormImageAdmission
{
    /// <summary>The requested projection's provenance label; actual source-derived sample comparison admits its bytes.</summary>
    internal const string Recipe = "dds-bc5-snorm-float32-v1";

    /// <summary>The exact-rational to nearest Float32 component bound in [-1, 1], independent of rendered normals.</summary>
    internal const double ComponentBound = 1d / 33554432;

    /// <summary>Validates exact original and produced identities, complete source extents and the bounded numeric profile.</summary>
    internal static void Require(SceneImageSource source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var original = source.Original!;
        var bytes = original.Content;
        var descriptor = source.Descriptor;
        var dx10 = Word(bytes, 84) == 0x30315844;
        var header = dx10 ? 148 : 128;
        Check(Word(bytes, 0) == 0x20534444 && Word(bytes, 4) == 124 && Word(bytes, 76) == 32 &&
              (Word(bytes, 80) & 4) != 0 && (Word(bytes, 8) & 0x1007) == 0x1007 &&
              (Word(bytes, 108) & 0x1000) != 0, "The BC5 SNORM DDS surface header is inconsistent.");
        Check(dx10 ? Word(bytes, 128) == 84 : Word(bytes, 84) == 0x53354342,
            "Only explicit DXGI84 or legacy BC5S is admitted as signed BC5.");
        Check(descriptor.PixelFormatNamespace == (dx10 ? "DXGI" : "FourCC") &&
              descriptor.PixelFormatCode == (dx10 ? "84" : "BC5S"),
            "The BC5 SNORM descriptor must explicitly match its original format identity.");
        var width = Word(bytes, 16);
        var height = Word(bytes, 12);
        Check(width is > 0 and <= 32768 && height is > 0 and <= 32768 && (long)width * height <= 32L * 1024 * 1024,
            "The BC5 SNORM surface exceeds its pixel allowance.");
        Check(Word(bytes, 24) <= 1 && (Word(bytes, 112) & 0x20fe00) == 0 &&
              (!dx10 || (Word(bytes, 132) == 3 && Word(bytes, 140) == 1 && (Word(bytes, 136) & 4) == 0)),
            "The BC5 SNORM projection supports one 2D surface, not arrays, cubes or volumes.");
        Check(descriptor.Width == width && descriptor.Height == height && descriptor.Depth is null or 1 &&
              descriptor.ArrayLayers is null or 1 && descriptor.IsCube == false && descriptor.BitsPerPixel == 8 &&
              descriptor.Channels == SceneTextureChannels.Rg &&
              descriptor.ColorSpace is SceneColorSpace.Unknown or SceneColorSpace.Linear,
            "The BC5 SNORM source descriptor must retain the exact signed data surface.");
        var count = Math.Max(1u, Word(bytes, 28));
        Check(count <= 1 + BitOperations.Log2(Math.Max(width, height)) && descriptor.MipLevels.Count == count,
            "The BC5 SNORM mip coverage is absent or inconsistent.");
        Check(count == 1 || ((Word(bytes, 8) & 0x20000) != 0 && (Word(bytes, 108) & 0x400008) == 0x400008),
            "The BC5 SNORM mip chain omits its DDS mip or complex-surface flags.");
        long extent = header;
        for (var level = 0; level < count; level++)
        {
            token.ThrowIfCancellationRequested();
            var w = Math.Max(1u, width >> level);
            var h = Math.Max(1u, height >> level);
            extent += ((long)w + 3) / 4 * (((long)h + 3) / 4) * 16;
            var mip = descriptor.MipLevels[level];
            Check(mip.Level == level && mip.Width == w && mip.Height == h && mip.Depth is null or 1 &&
                  mip.Presence is SceneTextureMipPresence.Unknown or SceneTextureMipPresence.Authored,
                "The BC5 SNORM mip descriptor differs from the original complete chain.");
        }

        Check(bytes.Length == extent, "The BC5 SNORM DDS has missing or unaccounted source mip bytes.");
        Check(
            source.DisplayTransforms.Count == 1 && source.DisplayTransforms[0] is SceneNormalZReconstruction
            {
                InputSigned: true
            },
            "Signed BC5 normal use requires one explicit signed NormalZ source declaration.");
        var derived = source.Derivation;
        Check(derived?.Recipe == Recipe && derived.Payload is not null && derived.Descriptor is not null &&
              derived.DetailsJson is not null && derived.InputImageIndices.Count == 0,
            "BC5 SNORM remains unsupported without its source-bound numeric derivation.");
        var output = derived!.Payload!;
        var selected = derived.Descriptor!;
        Check(output.Container.Equals("exr", StringComparison.OrdinalIgnoreCase) &&
              selected.PixelFormatNamespace == "OpenEXR" && selected.PixelFormatCode == "FLOAT" &&
              selected.BitsPerPixel == 128 && selected.Channels == SceneTextureChannels.Rgba &&
              selected.ColorSpace == SceneColorSpace.Linear && selected.AlphaMeaning == SceneAlphaMeaning.Opaque &&
              selected.Width == width && selected.Height == height && selected.MipLevels.Count == 1,
            "The signed projection must explicitly retain linear RG in an opaque RGBA FLOAT EXR.");
        using var details = JsonDocument.Parse(derived.DetailsJson!);
        var info = details.RootElement;
        Check(Text(info, "sourceSha256") == original.Sha256 && Text(info, "outputSha256") == output.Sha256 &&
              Text(info, "reference") == "dds-bc5-snorm-rational-v1" && Text(info, "sampleDomain") == "signed-rg" &&
              Text(info, "normalZ") == "not-baked" &&
              info.TryGetProperty("maximumAbsoluteComponentError", out var bound) &&
              bound.ValueKind == JsonValueKind.Number && bound.TryGetDouble(out var maximum) &&
              maximum == ComponentBound,
            "The signed projection's hashes, decoder reference or component error declaration do not match this source.");
        BlendImageFormatAdmission.RequireExr(output.Content, selected, (int)width, (int)height, true, token);
        // The fixed, structurally checked EXR places A/B/G/R planes in each increasing-Y scanline.
        var rowBytes = checked((int)width * 16);
        var at = checked(output.ByteLength - (int)height * (rowBytes + 8));
        for (var y = 0; y < height; y++, at += rowBytes + 8)
        {
            token.ThrowIfCancellationRequested();
            for (var plane = 0; plane < 4; plane++)
            for (var x = 0; x < width; x++)
            {
                if ((x & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var value = BitConverter.Int32BitsToSingle((int)Word(output.Content,
                    checked(at + 8 + (plane * (int)width + x) * 4)));
                Check(
                    float.IsFinite(value) &&
                    (plane == 0 ? value == 1 : plane == 1 ? value == 0 : value is >= -1 and <= 1),
                    "The signed FLOAT EXR contains invalid RG samples or fabricated B/alpha channels.");
            }
        }

        // For denominators 127, 635 or 889, every nonzero rational has magnitude >=1/889 >2^-10.
        // Its distance from a Float32 midpoint is at least 1/(889*2^34), unless it is an exact integer.
        // This exceeds binary64 division error (2^-53), so double-to-float cannot double-round across
        // a midpoint. Matching these Float32 words therefore establishes the exact-rational 2^-25 bound.
        Span<double> decoded = stackalloc double[64];
        var blocksWide = ((int)width + 3) / 4;
        var firstRow = checked(output.ByteLength - (int)height * (rowBytes + 8));
        for (var blockY = 0; blockY < ((int)height + 3) / 4; blockY++)
        for (var blockX = 0; blockX < blocksWide; blockX++)
        {
            token.ThrowIfCancellationRequested();
            Bc5SnormBlockDecoder.Decode(bytes.Slice(header + (blockY * blocksWide + blockX) * 16, 16), decoded, token);
            for (var localY = 0; localY < 4 && blockY * 4 + localY < height; localY++)
            for (var localX = 0; localX < 4 && blockX * 4 + localX < width; localX++)
            for (var channel = 0; channel < 2; channel++)
            {
                var row = blockY * 4 + localY;
                var column = blockX * 4 + localX;
                var offset = firstRow + row * (rowBytes + 8) + 8 + ((3 - channel) * (int)width + column) * 4;
                var stored = Word(output.Content, offset);
                var expected = decoded[(localY * 4 + localX) * 4 + channel];
                Check(stored == unchecked((uint)BitConverter.SingleToInt32Bits((float)expected)) &&
                      Math.Abs(BitConverter.Int32BitsToSingle(unchecked((int)stored)) - expected) <= ComponentBound,
                    "The signed FLOAT EXR sample differs from the original BC5 reference decode.");
            }
        }
    }

    /// <summary>Refuses normal equations whose signed inputs cannot retain the existing unsigned-normal interpretation.</summary>
    internal static void RequireNormalLayers(ModelDocument document, SceneMaterial material,
        IReadOnlyList<BlenderPackageImagePacking> packing)
    {
        if (material.Source is not { } source)
        {
            return;
        }

        foreach (var role in new[] { SceneTextureLayerRole.Normal, SceneTextureLayerRole.ClearcoatNormal })
        {
            var layers = source.Layers.Where(layer => layer.Role == role).ToArray();
            if (!layers.Any(layer => packing[layer.Binding.ImageIndex] == BlenderPackageImagePacking.Derivation &&
                                     document.Images[layer.Binding.ImageIndex].Source?.Derivation?.Recipe == Recipe))
            {
                continue;
            }

            if (layers.Length != 1 || layers[0].CoordinateGenerator is not null || layers[0].VertexFactor is not null ||
                layers[0].ClampSample || !SceneTextureLayerProjection.TryCreate(layers[0], 7, out var projection) ||
                Enumerable.Range(0, 3).Any(channel => projection.GetComponent(channel).Multiplier != 1))
            {
                throw new NotSupportedException(
                    "Signed BC5 normals require one unscaled identity-channel normal layer; mixed or transformed normal-layer programs remain unsupported.");
            }
        }
    }

    /// <summary>Reads only explicit string fields; malformed numeric/provenance values never become defaults.</summary>
    private static string? Text(JsonElement value, string name)
    {
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var item) &&
               item.ValueKind == JsonValueKind.String
            ? item.GetString()
            : null;
    }

    private static uint Word(ReadOnlySpan<byte> bytes, int offset)
    {
        Check(offset >= 0 && offset <= bytes.Length - 4, "The signed texture header or scanline is truncated.");
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
    }

    private static void Check(bool valid, string reason)
    {
        if (!valid)
        {
            throw new InvalidDataException(reason);
        }
    }
}
