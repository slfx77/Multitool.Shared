// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Preserves existing GLB publication while making unsupported anisotropic appearance explicit.</summary>
public sealed class ModelGlbSamplerAnisotropyTests
{
    /// <summary>No cap is mistaken for a rendered error bound or a new reason to refuse an otherwise valid export.</summary>
    /// <param name="maximum">The unchanged authored maximum, or an unspecified request.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(32)]
    public async Task PublicationKeepsStandardFieldsAndReportsUnboundedLoss(int? maximum)
    {
        var token = TestContext.Current.CancellationToken;
        var sampler = new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
        {
            Anisotropy = new SceneTextureAnisotropy(maximum)
        };
        var source = Document(sampler);
        var writer = new ModelGlbWriter();
        var registry = new ModelWriterRegistry([writer]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = registry.Plan(source, environment, options, token);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, value => value.FeatureId == "filter/anisotropy");
        Assert.Equal(new SceneElementRef(SceneElementKind.Sampler, 0), row.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.Contains("Appearance loss is unbounded", row.Description, StringComparison.Ordinal);
        Assert.Contains(maximum?.ToString(CultureInfo.InvariantCulture) ?? "unspecified",
            row.Description, StringComparison.Ordinal);
        var output = Path.Combine(Path.GetTempPath(), "mt-anisotropy-" + Guid.NewGuid().ToString("N") + ".glb");
        try
        {
            await registry.WriteAsync(new ModelWriteRequest(plan, output), token);
            using var stream = File.OpenRead(output);
            var json = JsonNode.Parse(ReadContext.ReadJson(stream))!.AsObject();
            var written = json["samplers"]![0]!;
            Assert.Equal(33648, written["wrapS"]!.GetValue<int>());
            Assert.Equal(33071, written["wrapT"]!.GetValue<int>());
            Assert.Equal(9987, written["minFilter"]!.GetValue<int>());
            Assert.Equal(9728, written["magFilter"]!.GetValue<int>());
            Assert.Null(written["anisotropy"]);
            Assert.DoesNotContain("KHR_materials_anisotropy", json.ToJsonString(), StringComparison.Ordinal);
            var retained = Assert.Single(json["extras"]!["multitoolFidelity"]!["rows"]!.AsArray(),
                value => value!["reasonCode"]?.GetValue<string>() == "sampler.anisotropy-standard-unsupported");
            Assert.Contains("unbounded", retained!["description"]!.GetValue<string>(), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(output);
        }
    }

    /// <summary>An ordinary sampler does not acquire a new anisotropy loss row.</summary>
    [Fact]
    public void OrdinarySamplerHasNoAnisotropyLoss()
    {
        var source = Document(new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Linear, SceneTextureFilter.Nearest));
        Assert.Empty(ModelGltfSamplerFidelity.Rows(source, TestContext.Current.CancellationToken));
        using var stream = new MemoryStream(GlbImportFixture.Encode(source), false);
        var sampler = JsonNode.Parse(ReadContext.ReadJson(stream))!["samplers"]![0]!;
        Assert.Equal(9729, sampler["minFilter"]!.GetValue<int>());
        Assert.Equal(9728, sampler["magFilter"]!.GetValue<int>());
        Assert.Null(sampler["extras"]);
    }

    /// <summary>The legacy raw builder writes exact intent/cap metadata without claiming supported anisotropic appearance.</summary>
    /// <param name="maximum">The original numerical cap, or an unspecified request.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(7)]
    [InlineData(32)]
    public void RawBuilderRetainsExplicitUnqualifiedIntent(int? maximum)
    {
        var source = Document(new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.LinearMipmapLinear, SceneTextureFilter.Nearest)
        {
            Anisotropy = new SceneTextureAnisotropy(maximum)
        });
        var bytes = GlbImportFixture.Encode(source);
        using var stream = new MemoryStream(bytes, false);
        var json = JsonNode.Parse(ReadContext.ReadJson(stream))!;
        var sampler = json["samplers"]![0]!;
        Assert.Equal(9987, sampler["minFilter"]!.GetValue<int>());
        Assert.Equal(9728, sampler["magFilter"]!.GetValue<int>());
        var retained = sampler["extras"]!["multitoolAnisotropy"]!;
        Assert.Equal(maximum, retained["maximum"]?.GetValue<int>());
        Assert.Equal("StandardSamplerOnly", retained["projection"]!.GetValue<string>());
        Assert.Equal("Unbounded", retained["appearanceLoss"]!.GetValue<string>());
        Assert.False(retained["renderedFidelityQualified"]!.GetValue<bool>());
        Assert.False(retained["roundTripFidelityQualified"]!.GetValue<bool>());
        Assert.DoesNotContain("KHR_materials_anisotropy", json.ToJsonString(), StringComparison.Ordinal);
    }

    /// <summary>One actual textured triangle keeps the sampler reachable through real GLB resource selection.</summary>
    private static ModelDocument Document(SceneSampler sampler)
    {
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        return new ModelDocument("test", "anisotropy", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("surface", Vector4.One, new SceneTextureBinding(0, 0))],
            [new SceneImage("pixel", PngExporter.WritePngToMemory(1, 1, [255, 255, 255, 255]))], [sampler]);
    }
}
