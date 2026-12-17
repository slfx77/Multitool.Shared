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
        Assert.Null(metadata["flipbook"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SourceExtras)!["source"], first.Extras["source"]));
        Assert.Equal(AuthoredTransform, first.LocalMatrix);
        Assert.Equal(Matrix4x4.Identity, second.LocalMatrix);
        Assert.Equal(first.Name, second.Name);
        Assert.Same(first.Mesh, second.Mesh);
        Assert.Null(second.Extras);
        Assert.Equal(SourceExtras, document.Nodes[0].ExtrasJson);
        Assert.Equal("fixture:placement-effects",
            restored.Extras!["multitoolSceneSource"]!["identity"]!.GetValue<string>());
    }

    /// <summary>Any existing value at the reserved key causes a visible failure instead of source metadata loss.</summary>
    /// <param name="extras">A source-owned reserved entry, including null or an already matching object.</param>
    [Theory]
    [InlineData("{\"multitoolNodePresentation\":null}")]
    [InlineData("{\"multitoolNodePresentation\":\"native meaning\"}")]
    [InlineData("{\"multitoolNodePresentation\":{\"version\":1,\"isSky\":true,\"billboard\":\"none\"}}")]
    public void AuthoredEffectsRejectReservedKeyCollisions(string extras)
    {
        var document = Document(new SceneNodePresentation(true), extras);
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

    /// <summary>Flipbook-only and combined effects retain their exact group, frame order and double-precision period in GLB.</summary>
    /// <param name="intent">The existing graph export policy.</param>
    /// <param name="combinedEffects">Whether sky and billboard metadata accompany the flipbook.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange, false)]
    [InlineData(GltfExportIntent.Viewer, false)]
    [InlineData(GltfExportIntent.Interchange, true)]
    [InlineData(GltfExportIntent.Viewer, true)]
    public void FlipbookFramesRoundTripWithExactTiming(GltfExportIntent intent, bool combinedEffects)
    {
        const double period = 0.123456789012345;
        var document = FlipbookDocument(combinedEffects, SourceExtras, period);
        var restored = RoundTrip(document, intent);
        Assert.Equal(3, restored.LogicalNodes.Count);
        for (var index = 0; index < 3; index++)
        {
            var node = restored.LogicalNodes[index];
            var metadata = node.Extras!["multitoolNodePresentation"]!;
            var flipbook = metadata["flipbook"]!;
            Assert.Equal(1, metadata["version"]!.GetValue<int>());
            Assert.Equal(combinedEffects, metadata["isSky"]!.GetValue<bool>());
            Assert.Equal(combinedEffects ? "axial-y" : "none", metadata["billboard"]!.GetValue<string>());
            Assert.Equal("source:group/37", flipbook["groupIdentity"]!.GetValue<string>());
            Assert.Equal(index, flipbook["frameIndex"]!.GetValue<int>());
            Assert.Equal(3, flipbook["frameCount"]!.GetValue<int>());
            Assert.Equal(period, flipbook["periodSeconds"]!.GetValue<double>());
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SourceExtras)!["source"], node.Extras["source"]));
            Assert.Equal(AuthoredTransform, node.LocalMatrix);
            Assert.Same(restored.LogicalNodes[0].Mesh, node.Mesh);
            Assert.Equal(SourceExtras, document.Nodes[index].ExtrasJson);
        }
    }

    /// <summary>A flipbook alone reserves the same metadata key and cannot overwrite source-owned rendering data.</summary>
    [Fact]
    public void FlipbookOnlyRejectsReservedMetadataCollision()
    {
        const string extras = "{\"multitoolNodePresentation\":{\"flipbook\":\"source-owned\"}}";
        var document = FlipbookDocument(false, extras, 0.5);
        var exception = Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.Build(document,
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
        Assert.Contains("multitoolNodePresentation", exception.Message, StringComparison.Ordinal);
        Assert.Equal(extras, document.Nodes[0].ExtrasJson);
    }

    /// <summary>
    ///     Presentation clocks retain explicit intervals and duplicate-name source identities without empty standard
    ///     animations.
    /// </summary>
    /// <param name="intent">The existing glTF export policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    public void PresentationOnlyClipsRetainIntervalsAndSourceIdentity(GltfExportIntent intent)
    {
        const float duration = 0.8192f;
        const string clipExtras = "{\"sourceClip\":37,\"label\":\"authored clock\"}";
        var source = FlipbookDocument(false, SourceExtras, duration);
        var document = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            source.Meshes, animations:
            [
                new SceneAnimation("presentation", [], clipExtras, durationSeconds: duration),
                new SceneAnimation("presentation", [], durationSeconds: duration)
            ], extrasJson: SourceExtras);
        var restored = RoundTrip(document, intent);
        Assert.Empty(restored.LogicalAnimations);
        var metadata = restored.Extras!["multitoolPresentationAnimations"]!;
        Assert.Equal(1, metadata["version"]!.GetValue<int>());
        var clips = metadata["clips"]!.AsArray();
        Assert.Equal(2, clips.Count);
        for (var index = 0; index < clips.Count; index++)
        {
            Assert.Equal(index, clips[index]!["clip"]!.GetValue<int>());
            Assert.Equal("presentation", clips[index]!["name"]!.GetValue<string>());
            Assert.Equal(duration, clips[index]!["duration"]!.GetValue<float>());
        }

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(clipExtras), clips[0]!["extras"]));
        Assert.Null(clips[1]!["extras"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SourceExtras)!["source"], restored.Extras["source"]));
        Assert.Equal(duration, restored.LogicalNodes[0].Extras!["multitoolNodePresentation"]!
            ["flipbook"]!["periodSeconds"]!.GetValue<double>());
        Assert.Equal(clipExtras, document.Animations[0].ExtrasJson);
    }

    /// <summary>A required presentation-clock sidecar rejects an existing root key without overwriting source metadata.</summary>
    [Fact]
    public void PresentationClockRejectsRootMetadataCollision()
    {
        const string extras = "{\"multitoolPresentationAnimations\":null}";
        var source = FlipbookDocument(false, SourceExtras, 0.5);
        var document = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes,
            source.Meshes, animations: [new SceneAnimation("presentation", [], durationSeconds: 0.5f)],
            extrasJson: extras);
        var exception = Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.Build(document,
            GltfExportIntent.Interchange, TestContext.Current.CancellationToken));
        Assert.Contains("multitoolPresentationAnimations", exception.Message, StringComparison.Ordinal);
        Assert.Equal(extras, document.ExtrasJson);
    }

    /// <summary>Creates all three frame placements of one typed flipbook group without changing shared geometry.</summary>
    /// <param name="combinedEffects">Whether each frame additionally uses sky and axial billboard presentation.</param>
    /// <param name="extras">Source metadata retained separately on each placement.</param>
    /// <param name="period">The exact authored time interval to preserve.</param>
    /// <returns>A complete small flipbook scene with stable frame and group identities.</returns>
    private static ModelDocument FlipbookDocument(bool combinedEffects, string extras, double period)
    {
        var source = Document(null, extras);
        var nodes = new SceneNode[3];
        for (var index = 0; index < nodes.Length; index++)
        {
            nodes[index] = new SceneNode("duplicate", AuthoredTransform, meshIndex: 0, extrasJson: extras,
                presentation: new SceneNodePresentation(combinedEffects,
                    combinedEffects ? SceneBillboardMode.AxialY : SceneBillboardMode.None,
                    new SceneFlipbookFrame("source:group/37", index, nodes.Length, period)));
        }

        return new ModelDocument("fixture", "flipbook", [new SceneDefinition("scene", [0, 1, 2])],
            nodes, source.Meshes);
    }

    /// <summary>Writes and parses the actual GLB using the same shared exporter as application operations.</summary>
    /// <param name="document">The owned source fixture.</param>
    /// <param name="intent">The production export policy to exercise.</param>
    /// <returns>A separately parsed graph with serialized extras and exact placement identities.</returns>
    private static ModelRoot RoundTrip(ModelDocument document, GltfExportIntent intent)
    {
        var graph = SceneGltfBuilder.Build(document, intent, TestContext.Current.CancellationToken);
        return ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates two identically named placements of one mesh with effects on only the first placement.</summary>
    /// <param name="presentation">The first placement's optional rendering semantics.</param>
    /// <param name="extras">The first placement's immutable source metadata.</param>
    /// <returns>A tiny portable triangle scene with exact source and placement identities.</returns>
    private static ModelDocument Document(SceneNodePresentation? presentation, string extras)
    {
        return new ModelDocument("fixture", "node-presentation", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("duplicate", AuthoredTransform, meshIndex: 0, extrasJson: extras,
                    presentation: presentation),
                new SceneNode("duplicate", Matrix4x4.Identity, meshIndex: 0)
            ],
            [
                new SceneMesh("shared", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            sourceIdentity: "fixture:placement-effects");
    }
}
