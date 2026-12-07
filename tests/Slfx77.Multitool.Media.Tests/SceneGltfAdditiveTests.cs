using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks additive and subtractive semantics and source metadata in actual GLB output.</summary>
public sealed class SceneGltfAdditiveTests
{
    private static readonly Vector4 Color = new(.2f, .4f, .6f, .5f);

    /// <summary>Both export intents retain exact additive factors while identifying standard BLEND as a limited fallback.</summary>
    /// <param name="intent">The existing graph export policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    public void AdditivePolicyRoundTripsWithExplicitFallback(GltfExportIntent intent)
    {
        const string extras = "{\"source\":{\"mode\":5,\"label\":\"particle\"}}";
        var source = Document(SceneAlphaMode.Additive, extras);
        var material = RoundTrip(source, intent).LogicalMaterials[0];
        Assert.Equal(AlphaMode.BLEND, material.Alpha);
        Assert.Equal(Color, material.FindChannel("BaseColor")!.Value.Color);
        Assert.True(material.DoubleSided);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(extras)!["source"], material.Extras!["source"]));
        var policy = material.Extras["multitoolMaterialPresentation"]!;
        Assert.Equal(1, policy["version"]!.GetValue<int>());
        Assert.Equal("additive", policy["alphaMode"]!.GetValue<string>());
        Assert.Equal("source-alpha", policy["sourceColorFactor"]!.GetValue<string>());
        Assert.Equal("one", policy["destinationColorFactor"]!.GetValue<string>());
        Assert.Equal("add", policy["colorOperation"]!.GetValue<string>());
        Assert.Equal("one", policy["sourceAlphaFactor"]!.GetValue<string>());
        Assert.Equal("one", policy["destinationAlphaFactor"]!.GetValue<string>());
        Assert.Equal("add", policy["alphaOperation"]!.GetValue<string>());
        Assert.True(policy["depthTest"]!.GetValue<bool>());
        Assert.False(policy["depthWrite"]!.GetValue<bool>());
        Assert.Equal("after-transparency", policy["renderPass"]!.GetValue<string>());
        Assert.Equal("BLEND", policy["interchangeFallback"]!.GetValue<string>());
        Assert.Equal(extras, source.Materials[0].ExtrasJson);
        Assert.Equal(SceneAlphaMode.Additive, source.Materials[0].AlphaMode);
    }

    /// <summary>
    ///     Both export intents record reverse subtraction that keeps destination alpha, with the same standard BLEND
    ///     fallback and effect pass as Additive.
    /// </summary>
    /// <param name="intent">The existing graph export policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    public void SubtractivePolicyRoundTripsWithExplicitFallback(GltfExportIntent intent)
    {
        const string extras = "{\"source\":{\"mode\":6,\"label\":\"shadow\"}}";
        var source = Document(SceneAlphaMode.Subtractive, extras);
        var material = RoundTrip(source, intent).LogicalMaterials[0];
        Assert.Equal(AlphaMode.BLEND, material.Alpha);
        Assert.Equal(Color, material.FindChannel("BaseColor")!.Value.Color);
        Assert.True(material.DoubleSided);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(extras)!["source"], material.Extras!["source"]));
        var policy = material.Extras["multitoolMaterialPresentation"]!;
        Assert.Equal(1, policy["version"]!.GetValue<int>());
        Assert.Equal("subtractive", policy["alphaMode"]!.GetValue<string>());
        Assert.Equal("source-alpha", policy["sourceColorFactor"]!.GetValue<string>());
        Assert.Equal("one", policy["destinationColorFactor"]!.GetValue<string>());
        Assert.Equal("reverse-subtract", policy["colorOperation"]!.GetValue<string>());
        Assert.Equal("zero", policy["sourceAlphaFactor"]!.GetValue<string>());
        Assert.Equal("one", policy["destinationAlphaFactor"]!.GetValue<string>());
        Assert.Equal("add", policy["alphaOperation"]!.GetValue<string>());
        Assert.True(policy["depthTest"]!.GetValue<bool>());
        Assert.False(policy["depthWrite"]!.GetValue<bool>());
        Assert.Equal("after-transparency", policy["renderPass"]!.GetValue<string>());
        Assert.Equal("BLEND", policy["interchangeFallback"]!.GetValue<string>());
        Assert.Equal(extras, source.Materials[0].ExtrasJson);
        Assert.Equal(SceneAlphaMode.Subtractive, source.Materials[0].AlphaMode);
    }

    /// <summary>Even a null source-owned reserved value causes explicit failure instead of being replaced.</summary>
    [Fact]
    public void AdditiveMetadataRejectsSourceKeyCollision()
    {
        const string extras = "{\"multitoolMaterialPresentation\":null,\"source\":17}";
        var source = Document(SceneAlphaMode.Additive, extras);
        var exception = Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.Build(source,
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
        Assert.Contains("multitoolMaterialPresentation", exception.Message, StringComparison.Ordinal);
        Assert.Equal(extras, source.Materials[0].ExtrasJson);
    }

    /// <summary>Ordinary surfaces retain their original standard alpha policy and leave arbitrary source extras untouched.</summary>
    /// <param name="mode">An existing portable alpha policy.</param>
    /// <param name="expected">Its established standard glTF representation.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, AlphaMode.OPAQUE)]
    [InlineData(SceneAlphaMode.Mask, AlphaMode.MASK)]
    [InlineData(SceneAlphaMode.Blend, AlphaMode.BLEND)]
    public void ExistingPoliciesDoNotReserveNewMetadata(SceneAlphaMode mode, AlphaMode expected)
    {
        const string extras = "{\"multitoolMaterialPresentation\":\"source-owned\",\"other\":[1,2]}";
        var material = RoundTrip(Document(mode, extras), GltfExportIntent.Interchange).LogicalMaterials[0];
        Assert.Equal(expected, material.Alpha);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(extras), material.Extras));
    }

    /// <summary>Encodes and parses production GLB output without a separate metadata serializer.</summary>
    /// <param name="source">The immutable fixture.</param>
    /// <param name="intent">The production export policy.</param>
    /// <returns>The separately decoded exported graph.</returns>
    private static ModelRoot RoundTrip(ModelDocument source, GltfExportIntent intent)
    {
        return ModelRoot.ParseGLB(GltfExporter.Encode(SceneGltfBuilder.Build(source, intent,
            TestContext.Current.CancellationToken), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates one real triangle using the exact material policy and source extras under test.</summary>
    /// <param name="mode">The source alpha policy.</param>
    /// <param name="extras">Immutable source material metadata.</param>
    /// <returns>A complete small scene suitable for normal GLB encoding.</returns>
    private static ModelDocument Document(SceneAlphaMode mode, string extras)
    {
        return new ModelDocument("fixture", "additive", [new SceneDefinition("scene", [0])],
            [new SceneNode("instance", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2], 0)
                ])
            ],
            [new SceneMaterial("particle", Color, alphaMode: mode, doubleSided: true, extrasJson: extras)]);
    }
}
