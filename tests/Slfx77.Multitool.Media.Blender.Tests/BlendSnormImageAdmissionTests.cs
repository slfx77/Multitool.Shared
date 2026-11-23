// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Independent signed DDS/EXR fixtures distinguish stored pixels, provenance and rendering qualification.</summary>
public sealed class BlendSnormImageAdmissionTests
{
    /// <summary>Both source identities and authored mip chains preserve originals while packing only the numeric level zero.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task SignedProjectionPacksActualFloatPixelsAndRetainsOriginal(bool legacy, bool mips)
    {
        var source = Source(legacy, mips);
        var result = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.True(result.Packing == BlenderPackageImagePacking.Derivation, result.Detail);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(source));
        var image = package.Root.GetProperty("images")[0];
        Assert.Equal("Derivation", image.GetProperty("packing").GetString());
        Assert.Equal("FLOAT", image.GetProperty("payloadDescriptor").GetProperty("pixelFormatCode").GetString());
        Assert.Equal(source.Derivation!.Payload!.CopyContent(), package.Read(image.GetProperty("path").GetString()!));
        var fidelity = package.Root.GetProperty("fidelity").EnumerateArray().ToArray();
        Assert.Contains(fidelity, row => row.GetProperty("featureId").GetString() == "packing" &&
                                         row.GetProperty("outcome").GetString() == "Approximated");
        Assert.Contains(fidelity, row => row.GetProperty("featureId").GetString() == "nativePixels" &&
                                         row.GetProperty("outcome").GetString() == "Degraded");
        Assert.Equal(mips,
            fidelity.Any(row => row.GetProperty("reasonCode").GetString() == "image-bc5-authored-mips-retained"));
        using var snapshot = JsonDocument.Parse(package.Read("source/model-document.json"));
        var original = snapshot.RootElement.GetProperty("document").GetProperty("images")[0].GetProperty("source")
            .GetProperty("original").GetProperty("content").GetBytesFromBase64();
        Assert.Equal(source.Original!.CopyContent(), original);
    }

    /// <summary>A matching recipe and fresh hashes cannot certify unrelated, rounded-again or fabricated numeric samples.</summary>
    [Theory]
    [InlineData("different-pixels")]
    [InlineData("adjacent-float")]
    [InlineData("fabricated-z")]
    [InlineData("nan")]
    [InlineData("wrong-source-hash")]
    [InlineData("wrong-output-hash")]
    [InlineData("wrong-bound")]
    [InlineData("shortened-bound")]
    [InlineData("missing-normal-rule")]
    [InlineData("unsigned-normal-rule")]
    [InlineData("descriptor-unsigned")]
    [InlineData("truncated-mip")]
    [InlineData("extra-data")]
    public void InvalidProjectionKeepsOriginalUnsupported(string mutation)
    {
        var source = Source(false, mutation == "truncated-mip", mutation);
        var result = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.Equal(BlenderPackageImagePacking.Original, result.Packing);
    }

    /// <summary>Cancellation precedes any signed block comparison or package publication.</summary>
    [Fact]
    public void CanceledAdmissionDoesNotReturnProjection()
    {
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => BlendImageFormatAdmission.Select(Source(), cancel.Token));
    }

    /// <summary>Header-proven coverage does not rewrite unknown source metadata into authored declarations.</summary>
    [Fact]
    public void ProvenHeaderRetainsUnknownSourceDeclarations()
    {
        var source = Source(true, true, "unknown-metadata");
        var result = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.True(result.Packing == BlenderPackageImagePacking.Derivation, result.Detail);
        Assert.Null(source.Descriptor.ArrayLayers);
        Assert.Equal(SceneColorSpace.Unknown, source.Descriptor.ColorSpace);
        Assert.All(source.Descriptor.MipLevels, mip => Assert.Equal(SceneTextureMipPresence.Unknown, mip.Presence));
    }

    /// <summary>Both interpolation branches and all selectors reach the correct independently authored row and channel.</summary>
    [Fact]
    public void IndexedPaletteRowsAgreeWithIndependentLiteralFractions()
    {
        var result =
            BlendImageFormatAdmission.Select(Source(mutation: "indexed"), TestContext.Current.CancellationToken)!.Value;
        Assert.True(result.Packing == BlenderPackageImagePacking.Derivation, result.Detail);
    }

    /// <summary>Ordinary normal use is admitted, while a second occurrence cannot silently change signed composition.</summary>
    [Fact]
    public async Task SingleNormalLayerIsSupportedAndRepeatedSignedLayersAreRefused()
    {
        var source = Source();
        var result = BlendImageFormatAdmission.Select(source, TestContext.Current.CancellationToken)!.Value;
        Assert.True(result.Packing == BlenderPackageImagePacking.Derivation, result.Detail);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0),
            SceneTextureSwizzle.Identity, replace, replace, Vector4.One, Vector4.One);

        ModelDocument Make(params SceneTextureLayer[] layers)
        {
            return BlendTestDocuments.Single(
                materials:
                [
                    SceneMaterial.FromSource("signed normal", new SceneMaterialSource(Vector4.One, false,
                        SceneLightingModel.MetallicRoughness, layers))
                ],
                images: [new SceneImage("signed", source)], samplers: [new SceneSampler()],
                units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.ZUp);
        }

        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Make(layer));
        Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "image-bc5-snorm-float32" &&
                                                   row.Bounds is { IsWithinLimit: true });
        await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, Make(layer, layer)));
    }

    /// <summary>Creates two exact endpoint values, R=-1 and G=64/127, without invoking the production decoder.</summary>
    private static SceneImageSource Source(bool legacy = false, bool mips = false, string? mutation = null)
    {
        const int width = 4, height = 4;
        var count = mips ? 3 : 1;
        var dds = new byte[(legacy ? 128 : 148) + 16 * count];
        Put(dds, 0, 0x20534444);
        Put(dds, 4, 124);
        Put(dds, 8, mips ? 0x21007u : 0x1007u);
        Put(dds, 12, height);
        Put(dds, 16, width);
        Put(dds, 28, (uint)count);
        Put(dds, 76, 32);
        Put(dds, 80, 4);
        Put(dds, 84, legacy ? 0x53354342u : 0x30315844u);
        Put(dds, 108, mips ? 0x401008u : 0x1000u);
        if (!legacy)
        {
            Put(dds, 128, 84);
            Put(dds, 132, 3);
            Put(dds, 140, 1);
        }

        for (var i = 0; i < count; i++)
        {
            var at = (legacy ? 128 : 148) + i * 16;
            dds[at] = 0x81;
            dds[at + 1] = 0x7f; // index zero chooses signed -127 -> -1.
            dds[at + 8] = 64;
            dds[at + 9] = 0; // index zero chooses 64/127.
        }

        if (mutation == "indexed")
        {
            var at = legacy ? 128 : 148;
            ulong red = 0, green = 0;
            for (var pixel = 0; pixel < 16; pixel++)
            {
                red |= (ulong)(pixel % 8) << (pixel * 3);
                green |= (ulong)((15 - pixel) % 8) << (pixel * 3);
            }

            BinaryPrimitives.WriteUInt64LittleEndian(dds.AsSpan(at), (red << 16) | 0x817f);
            BinaryPrimitives.WriteUInt64LittleEndian(dds.AsSpan(at + 8), (green << 16) | 0x7f81);
        }

        if (mutation == "truncated-mip")
        {
            Array.Resize(ref dds, dds.Length - 1);
        }

        if (mutation == "extra-data")
        {
            Array.Resize(ref dds, dds.Length + 1);
        }

        var original = new SceneImagePayload("dds", dds);
        var exr = Exr(width, height, mutation);
        var payload = new SceneImagePayload("exr", exr);
        var descriptor = new SceneTextureDescriptor(width, height,
            arrayLayers: mutation == "unknown-metadata" ? null : 1, isCube: false,
            mipLevels: Enumerable.Range(0, count).Select(i => new SceneTextureMip(i,
                mutation == "unknown-metadata" ? SceneTextureMipPresence.Unknown : SceneTextureMipPresence.Authored,
                Math.Max(1, width >> i), Math.Max(1, height >> i))),
            pixelFormatNamespace: legacy ? "FourCC" : "DXGI",
            pixelFormatCode: mutation == "descriptor-unsigned" ? "83" : legacy ? "BC5S" : "84",
            bitsPerPixel: 8, channels: SceneTextureChannels.Rg,
            colorSpace: mutation == "unknown-metadata" ? SceneColorSpace.Unknown : SceneColorSpace.Linear);
        var selected = new SceneTextureDescriptor(width, height, arrayLayers: 1, isCube: false,
            mipLevels: [new SceneTextureMip(0, SceneTextureMipPresence.Authored, width, height)],
            pixelFormatNamespace: "OpenEXR", pixelFormatCode: "FLOAT", bitsPerPixel: 128,
            channels: SceneTextureChannels.Rgba, colorSpace: SceneColorSpace.Linear,
            alphaMeaning: SceneAlphaMeaning.Opaque);
        var details = JsonSerializer.Serialize(new
        {
            sourceSha256 = mutation == "wrong-source-hash" ? new string('0', 64) : original.Sha256,
            outputSha256 = mutation == "wrong-output-hash" ? new string('0', 64) : payload.Sha256,
            reference = "dds-bc5-snorm-rational-v1", sampleDomain = "signed-rg", normalZ = "not-baked",
            maximumAbsoluteComponentError = mutation switch
            {
                "wrong-bound" => 1d,
                "shortened-bound" => Math.BitDecrement(1d / 33554432),
                _ => 1d / 33554432
            }
        }, new JsonSerializerOptions
        {
            TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
            Converters = { new BlenderPackageDoubleConverter() }
        });
        return new SceneImageSource("dds", descriptor, original,
            derivation: new SceneImageDerivation("dds-bc5-snorm-float32-v1", [], details, "numeric lowering", payload,
                selected),
            displayTransforms: mutation == "missing-normal-rule"
                ? []
                :
                [
                    new SceneNormalZReconstruction(mutation != "unsigned-normal-rule", true,
                        SceneValueProvenance.Authored)
                ]);
    }

    private static ModelDocument Document(SceneImageSource source)
    {
        return BlendTestDocuments.Single(
            images: [new SceneImage("signed numeric source", source)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.ZUp);
    }

    /// <summary>Writes literal planar A/B/G/R floats; output mutations receive valid new hashes in the source fixture.</summary>
    private static byte[] Exr(int width, int height, string? mutation)
    {
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory, Encoding.ASCII, true);
        writer.Write(20000630u);
        writer.Write(2u);
        using var channels = new MemoryStream();
        using (var values = new BinaryWriter(channels, Encoding.ASCII, true))
        {
            foreach (var name in "ABGR")
            {
                values.Write((byte)name);
                values.Write((byte)0);
                values.Write(2);
                values.Write(0);
                values.Write(1);
                values.Write(1);
            }

            values.Write((byte)0);
        }

        Attribute(writer, "channels", "chlist", channels.ToArray());
        Attribute(writer, "compression", "compression", [0]);
        var box = new byte[16];
        Put(box, 8, (uint)(width - 1));
        Put(box, 12, (uint)(height - 1));
        Attribute(writer, "dataWindow", "box2i", box);
        Attribute(writer, "displayWindow", "box2i", box);
        Attribute(writer, "lineOrder", "lineOrder", [0]);
        Attribute(writer, "pixelAspectRatio", "float", [0, 0, 128, 63]);
        Attribute(writer, "screenWindowCenter", "v2f", new byte[8]);
        Attribute(writer, "screenWindowWidth", "float", [0, 0, 128, 63]);
        writer.Write((byte)0);
        var start = memory.Position + height * 8;
        for (var row = 0; row < height; row++)
        {
            writer.Write((ulong)(start + row * (8 + width * 16)));
        }

        for (var row = 0; row < height; row++)
        {
            writer.Write(row);
            writer.Write(width * 16);
            for (var plane = 0; plane < 4; plane++)
            for (var x = 0; x < width; x++)
            {
                var value = plane switch { 0 => 1f, 1 => 0f, 2 => (float)(64d / 127), _ => -1f };
                if (mutation == "indexed" && plane >= 2)
                {
                    ReadOnlySpan<double> red = [1, -1, 5d / 7, 3d / 7, 1d / 7, -1d / 7, -3d / 7, -5d / 7];
                    ReadOnlySpan<double> green = [-1, 1, -.6, -.2, .2, .6, -1, 1];
                    var pixel = row * width + x;
                    value = (float)(plane == 3 ? red[pixel % 8] : green[(15 - pixel) % 8]);
                }

                if (row == 0 && x == 0)
                {
                    value = mutation switch
                    {
                        "different-pixels" when plane == 3 => 0.5f,
                        "adjacent-float" when plane == 2 => MathF.BitIncrement(value),
                        "fabricated-z" when plane == 1 => 1,
                        "nan" when plane == 3 => float.NaN,
                        _ => value
                    };
                }

                writer.Write(value);
            }
        }

        return memory.ToArray();
    }

    private static void Attribute(BinaryWriter writer, string name, string type, byte[] bytes)
    {
        writer.Write(Encoding.ASCII.GetBytes(name));
        writer.Write((byte)0);
        writer.Write(Encoding.ASCII.GetBytes(type));
        writer.Write((byte)0);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    private static void Put(byte[] bytes, int at, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at), value);
    }
}
