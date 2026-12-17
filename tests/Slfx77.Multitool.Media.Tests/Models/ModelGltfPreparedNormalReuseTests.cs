// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks exact-input normal output reuse without merging distinct source identities or material evidence.</summary>
public sealed class ModelGltfPreparedNormalReuseTests
{
    /// <summary>Repeated material occurrences share encoded output while retaining their own evidence and exact samples.</summary>
    /// <param name="wide">Whether both inputs contain full-width unsigned sixteen-bit samples.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RepeatedMaterialsReuseOutputAndRegenerateTheirOwnFidelity(bool wide)
    {
        var normal = wide
            ? Dds16("normal-name", [0x1234, 0x2345, 0x3456, 0x4567])
            : Png("normal-name", [11, 22, 33, 44]);
        var scalar = wide
            ? Dds16("scalar", [0x5678, 0x6789, 0x789a, 0x89ab])
            : Png("scalar", [99, 1, 2, 3]);
        var normalBefore = SourceBytes(normal);
        var scalarBefore = SourceBytes(scalar);
        var workspace = Workspace([normal, scalar]);
        var firstPlan = NormalPlan(0, new(0, 0), new(1, 0), SceneTextureChannel.Red,
            SceneNormalGreen.Down, SceneValueProvenance.Unknown);
        var secondPlan = NormalPlan(1, new(0, 0), new(1, 0), SceneTextureChannel.Red,
            SceneNormalGreen.Down, SceneValueProvenance.Authored);
        var first = workspace.AddPreparedNormal(firstPlan, TestContext.Current.CancellationToken);
        var before = workspace.ReservedWorkingBytes;
        var second = workspace.AddPreparedNormal(secondPlan, TestContext.Current.CancellationToken);

        Assert.Equal(first.OutputImageIndex, second.OutputImageIndex);
        Assert.Equal(3, workspace.OutputImages.Count);
        Assert.Equal(before, workspace.ReservedWorkingBytes);
        Assert.Equal("normal-name", workspace.OutputImages[second.OutputImageIndex].Name);
        Assert.All(first.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Material, 0), row.Target));
        Assert.All(second.Fidelity, row => Assert.Equal(new SceneElementRef(SceneElementKind.Material, 1), row.Target));
        Assert.Equal(ModelFidelityOutcome.Degraded, first.Fidelity[0].Outcome);
        Assert.Equal(ModelFidelityOutcome.Converted, second.Fidelity[0].Outcome);
        Assert.Contains("Unknown", first.Fidelity[0].Description);
        Assert.Contains("Authored", second.Fidelity[0].Description);
        Assert.Equal(firstPlan.Fidelity.Select(row => row.FeatureId), first.Fidelity.Select(row => row.FeatureId));
        Assert.Equal(secondPlan.Fidelity.Select(row => row.FeatureId), second.Fidelity.Select(row => row.FeatureId));
        Assert.Contains(wide ? "scalar word" : "byte-for-byte", second.Fidelity[1].Description);
        Assert.Equal(normalBefore, SourceBytes(normal));
        Assert.Equal(scalarBefore, SourceBytes(scalar));
        Assert.True(workspace.HasDerivedOutput(0));
        Assert.True(workspace.HasDerivedOutput(1));

        using (var stream = new MemoryStream(workspace.OutputImages[second.OutputImageIndex].CopyContent(), false))
        {
            if (wide)
            {
                using var decoded = await Image.LoadAsync<Rgba64>(stream, TestContext.Current.CancellationToken);
                Assert.Equal(new Rgba64(0x1234, 0xdcba, 0x3456, 0x5678), decoded[0, 0]);
            }
            else
            {
                using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
                Assert.Equal(new Rgba32(11, 233, 33, 99), decoded[0, 0]);
            }
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => workspace.AddPreparedNormal(secondPlan, canceled.Token));
        Assert.Equal(before, workspace.ReservedWorkingBytes);
        Assert.Equal(3, workspace.OutputImages.Count);
        workspace.ReleasePixels();
        var released = workspace.ReservedWorkingBytes;
        var retained = workspace.AddPreparedNormal(secondPlan, TestContext.Current.CancellationToken);
        Assert.Equal(second.OutputImageIndex, retained.OutputImageIndex);
        Assert.Equal(released, workspace.ReservedWorkingBytes);
    }

    /// <summary>Changing an exact input or operation never aliases an earlier prepared normal output.</summary>
    /// <param name="difference">The independently changed source or operation component.</param>
    [Theory]
    [InlineData("normal")]
    [InlineData("scalar")]
    [InlineData("channel")]
    [InlineData("direction")]
    [InlineData("presence")]
    [InlineData("wide")]
    public async Task DifferentInputsAndOperationsRemainSeparate(string difference)
    {
        var workspace = Workspace([
            Png("same-name", [11, 22, 33, 44]), Png("scalar", [99, 1, 2, 3]),
            Png("same-name", [11, 22, 33, 44]), Png("scalar", [41, 42, 43, 44]),
            Dds16("scalar", [0x1234, 0x2345, 0x3456, 0x4567])
        ]);
        var normal = new SceneTextureBinding(difference == "normal" ? 2 : 0, 0);
        SceneTextureBinding? scalar = difference == "presence"
            ? null
            : new SceneTextureBinding(difference == "scalar" ? 3 : difference == "wide" ? 4 : 1, 0);
        var baseline = NormalPlan(0, new(0, 0), new(1, 0), SceneTextureChannel.Red,
            SceneNormalGreen.Down, SceneValueProvenance.Authored);
        var changed = NormalPlan(1, normal, scalar,
            difference == "channel" ? SceneTextureChannel.Green : SceneTextureChannel.Red,
            difference == "direction" ? SceneNormalGreen.Up : SceneNormalGreen.Down,
            SceneValueProvenance.Authored);
        var first = workspace.AddPreparedNormal(baseline, TestContext.Current.CancellationToken);
        var second = workspace.AddPreparedNormal(changed, TestContext.Current.CancellationToken);

        Assert.NotEqual(first.OutputImageIndex, second.OutputImageIndex);
        Assert.Equal(7, workspace.OutputImages.Count);
        var before = workspace.ReservedWorkingBytes;
        var repeated = workspace.AddPreparedNormal(changed, TestContext.Current.CancellationToken);
        Assert.Equal(second.OutputImageIndex, repeated.OutputImageIndex);
        Assert.Equal(before, workspace.ReservedWorkingBytes);
        using var stream = new MemoryStream(workspace.OutputImages[second.OutputImageIndex].CopyContent(), false);
        if (difference == "wide")
        {
            using var decoded = await Image.LoadAsync<Rgba64>(stream, TestContext.Current.CancellationToken);
            Assert.Equal(new Rgba64(11 * 257, 233 * 257, 33 * 257, 0x1234), decoded[0, 0]);
            Assert.Contains("scalar word", second.Fidelity[1].Description);
        }
        else
        {
            using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
            var green = (byte)(difference == "direction" ? 22 : 233);
            var alpha = (byte)(difference == "scalar" ? 41 :
                difference == "channel" ? 1 :
                difference == "presence" ? 44 : 99);
            Assert.Equal(new Rgba32(11, green, 33, alpha), decoded[0, 0]);
            if (difference == "normal")
            {
                Assert.Equal(workspace.OutputImages[first.OutputImageIndex].CopyContent(),
                    workspace.OutputImages[second.OutputImageIndex].CopyContent());
            }
        }

        workspace.ReleasePixels();
    }

    /// <summary>Plans one material occurrence while retaining its distinct interpretation evidence.</summary>
    /// <param name="material">The source material index.</param>
    /// <param name="normal">The exact normal binding.</param>
    /// <param name="scalar">The exact scalar binding.</param>
    /// <param name="channel">The scalar component copied to alpha.</param>
    /// <param name="green">The declared normal direction.</param>
    /// <param name="provenance">The requesting material's interpretation provenance.</param>
    /// <returns>The existing normal-map plan with pending dimensions and packing evidence.</returns>
    private static ModelGltfNormalMapPlan NormalPlan(int material, SceneTextureBinding normal,
        SceneTextureBinding? scalar, SceneTextureChannel channel, SceneNormalGreen green,
        SceneValueProvenance provenance)
    {
        return ModelGltfNormalMaps.Plan(material, normal,
            new SceneNormalGreenConvention(green, provenance, "occurrence-" + material), scalar, channel,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates an actual writer plan that selects every fixture image without merging equal bytes or names.</summary>
    /// <param name="images">Owned source images in their independent identity order.</param>
    /// <returns>A source-bound workspace with the existing 128 MiB fixture allowance.</returns>
    private static ModelGltfImageWorkspace Workspace(SceneImage[] images)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var materials = images.Select((_, i) => new SceneMaterial("material-" + i, Vector4.One,
            new SceneTextureBinding(i, 0), unlit: true)).ToArray();
        var primitives = images.Select((_, i) => new ScenePrimitive("triangle-" + i, vertices, [0, 1, 2], i)).ToArray();
        var sampler = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge);
        var document = new ModelDocument("fixture", "normal-output-reuse", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)],
            materials, images, [sampler, sampler], units: new SceneUnits(1, SceneValueProvenance.Authored));
        var writer = new ModelGlbWriter();
        var plan = ModelGltfAdmission.Plan(document, new ModelGlbEnvironment(writer, 128L * 1024 * 1024),
            new ModelConvertOptions(), TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, string.Join("; ", plan.Limitations));
        return new ModelGltfImageWorkspace(plan, 128L * 1024 * 1024, TestContext.Current.CancellationToken);
    }

    /// <summary>Authors independent one-pixel RGBA8 PNG bytes using the existing container fixture.</summary>
    /// <param name="name">The source label, never a cache identity.</param>
    /// <param name="samples">Four exact unsigned byte values.</param>
    /// <returns>An owned legacy PNG image.</returns>
    private static SceneImage Png(string name, ushort[] samples)
    {
        return new(name,
            Rgba16DdsFixture.Png(1, 1, 6, 8, samples));
    }

    /// <summary>Authors independent one-pixel DDS16 bytes without narrowing any source word.</summary>
    /// <param name="name">The source label.</param>
    /// <param name="samples">Four exact unsigned sixteen-bit values.</param>
    /// <returns>An owned source-form DDS image.</returns>
    private static SceneImage Dds16(string name, ushort[] samples)
    {
        return new(name,
            new SceneImageSource("DDS", new SceneTextureDescriptor(1, 1),
                new SceneImagePayload("DDS", Rgba16DdsFixture.Dds(1, 1, samples))));
    }

    /// <summary>Copies the exact fixture payload for an unchanged-input assertion.</summary>
    /// <param name="image">The source-form or legacy fixture image.</param>
    /// <returns>Owned original container bytes.</returns>
    private static byte[] SourceBytes(SceneImage image)
    {
        return image.Source is { } source
            ? source.Original!.Content.ToArray()
            : image.CopyContent();
    }
}
