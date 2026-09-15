using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks node rendering metadata in actual GLB output, including source identity and collision policy.</summary>
public sealed class SceneGltfPresentationTests
{
    private const string SourceExtras = "{\"source\":{\"id\":37,\"labels\":[\"sky\",\"billboard\"]}}";
    private static readonly Matrix4x4 AuthoredTransform = Matrix4x4.CreateRotationY(0.4f) *
        Matrix4x4.CreateTranslation(12, 34, 56);

    /// <summary>Both export intents retain each supported effect without baking a view or changing shared mesh identity.</summary>
    /// <param name="intent">The existing graph export policy.</param>
    /// <param name="isSky">Whether the first placement uses sky presentation.</param>
    /// <param name="billboard">The first placement's authored billboard mode.</param>
    /// <param name="wireMode">The stable serialized mode independently expected from the source semantics.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange, true, SceneBillboardMode.None, "none")]
    [InlineData(GltfExportIntent.Viewer, true, SceneBillboardMode.None, "none")]
    [InlineData(GltfExportIntent.Interchange, false, SceneBillboardMode.AxialY, "axial-y")]
    [InlineData(GltfExportIntent.Viewer, false, SceneBillboardMode.AxialY, "axial-y")]
    [InlineData(GltfExportIntent.Interchange, true, SceneBillboardMode.CameraPlane, "camera-plane")]
    [InlineData(GltfExportIntent.Viewer, true, SceneBillboardMode.CameraPlane, "camera-plane")]
    public void RenderEffectsRoundTripPerPlacement(GltfExportIntent intent, bool isSky,
        SceneBillboardMode billboard, string wireMode)
    {
        var document = Document(new SceneNodePresentation(isSky, billboard), SourceExtras);
        var restored = RoundTrip(document, intent);
        var first = restored.LogicalNodes[0];
        var second = restored.LogicalNodes[1];
        var metadata = first.Extras!["multitoolNodePresentation"]!;
        Assert.Equal(1, metadata["version"]!.GetValue<int>());
        Assert.Equal(isSky, metadata["isSky"]!.GetValue<bool>());
        Assert.Equal(wireMode, metadata["billboard"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SourceExtras)!["source"], first.Extras["source"]));
        Assert.Equal(AuthoredTransform, first.LocalMatrix);
        Assert.Equal(Matrix4x4.Identity, second.LocalMatrix);
        Assert.Equal(first.Name, second.Name);
        Assert.Same(first.Mesh, second.Mesh);
        Assert.Null(second.Extras);
        Assert.Equal(SourceExtras, document.Nodes[0].ExtrasJson);
        Assert.Equal("fixture:placement-effects", restored.Extras!["multitoolSceneSource"]!["identity"]!.GetValue<string>());
    }

    /// <summary>Any existing value at the reserved key causes a visible failure instead of source metadata loss.</summary>
    /// <param name="extras">A source-owned reserved entry, including null or an already matching object.</param>
    [Theory]
    [InlineData("{\"multitoolNodePresentation\":null}")]
    [InlineData("{\"multitoolNodePresentation\":\"native meaning\"}")]
    [InlineData("{\"multitoolNodePresentation\":{\"version\":1,\"isSky\":true,\"billboard\":\"none\"}}")]
    public void AuthoredEffectsRejectReservedKeyCollisions(string extras)
    {
        var document = Document(new SceneNodePresentation(isSky: true), extras);
        var exception = Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.Build(document,
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
        Assert.Contains("multitoolNodePresentation", exception.Message, StringComparison.Ordinal);
        Assert.Equal(extras, document.Nodes[0].ExtrasJson);
    }

    /// <summary>Absent and explicitly neutral presentation keep all source extras without adding or reserving a key.</summary>
    /// <param name="explicitNeutral">Whether the source explicitly constructs neutral presentation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NeutralPresentationLeavesSourceMetadataUnchanged(bool explicitNeutral)
    {
        const string extras = "{\"multitoolNodePresentation\":\"source-owned\",\"other\":[3,2,1]}";
        var document = Document(explicitNeutral ? new SceneNodePresentation() : null, extras);
        var restored = RoundTrip(document, GltfExportIntent.Interchange);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(extras), restored.LogicalNodes[0].Extras));
        Assert.Null(restored.LogicalNodes[1].Extras);
    }

    /// <summary>Writes and parses the actual GLB using the same shared exporter as application operations.</summary>
    /// <param name="document">The owned source fixture.</param>
    /// <param name="intent">The production export policy to exercise.</param>
    /// <returns>A separately parsed graph with serialized extras and exact placement identities.</returns>
    private static ModelRoot RoundTrip(SceneDocument document, GltfExportIntent intent)
    {
        var graph = SceneGltfBuilder.Build(document, intent, TestContext.Current.CancellationToken);
        return ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates two identically named placements of one mesh with effects on only the first placement.</summary>
    /// <param name="presentation">The first placement's optional rendering semantics.</param>
    /// <param name="extras">The first placement's immutable source metadata.</param>
    /// <returns>A tiny portable triangle scene with exact source and placement identities.</returns>
    private static SceneDocument Document(SceneNodePresentation? presentation, string extras) =>
        new("fixture", "node-presentation", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("duplicate", AuthoredTransform, meshIndex: 0, extrasJson: extras,
                 presentation: presentation),
             new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("shared", [new ScenePrimitive("triangle",
                [new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                 new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                 new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)], [0, 1, 2])])],
            sourceIdentity: "fixture:placement-effects");
}
