// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete placement composition through shared resource identity, actual poses, and original metadata.</summary>
public sealed class ModelSceneComposerTests
{
    /// <summary>Repeated source objects share resources while identically named independent documents retain distinct domains.</summary>
    [Fact]
    public void DuplicateNamesPreservePlacementIdentityAndExactResourceSharing()
    {
        var source = Source();
        var independent = Source();
        var result = Compose(new ModelScenePlacement("first", source, Matrix4x4.CreateTranslation(10, 0, 0)),
            new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(20, 0, 0)),
            new ModelScenePlacement("third", independent, Matrix4x4.CreateTranslation(30, 0, 0)));
        var output = result.Document;

        Assert.Equal(3, result.Placements.Count);
        Assert.Equal(2, output.Meshes.Count);
        Assert.Equal(2, output.Materials.Count);
        Assert.Equal(2, output.Images.Count);
        Assert.Equal(4, output.Samplers.Count);
        Assert.Equal(3, output.Skins.Count);
        Assert.Equal(result.Placements[0].MeshOffset, result.Placements[1].MeshOffset);
        Assert.NotEqual(result.Placements[0].MeshOffset, result.Placements[2].MeshOffset);
        Assert.NotEqual(result.Placements[0].NodeOffset, result.Placements[1].NodeOffset);
        foreach (var map in result.Placements)
        {
            var original = map.Placement.Model;
            var material = output.Materials[map.MaterialOffset];
            Assert.Equal(new SceneTextureBinding(map.ImageOffset, map.SamplerOffset), material.Texture);
            Assert.Equal(new SceneTextureBinding(map.ImageOffset, map.SamplerOffset + 1), material.NormalTexture);
            Assert.Equal(original.Materials[0].SpecularFactor, material.SpecularFactor);
            Assert.Same(original.Images[0], output.Images[map.ImageOffset]);
            var primitive = output.Meshes[map.MeshOffset].Primitives[0];
            Assert.Same(original.Meshes[0].Primitives[0].Vertices, primitive.Vertices);
            Assert.Same(original.Meshes[0].Primitives[0].Indices, primitive.Indices);
            Assert.Same(original.Meshes[0].Primitives[0].SkinInfluences, primitive.SkinInfluences);
            Assert.Equal(5, primitive.SkinInfluences!.InfluencesPerVertex);
            Assert.Equal(map.MaterialOffset, primitive.MaterialIndex);
            Assert.Equal(map.MeshOffset, output.Nodes[map.NodeOffset].MeshIndex);
            Assert.Equal(map.SkinOffset, output.Nodes[map.NodeOffset].SkinIndex);
            Assert.Equal(Enumerable.Range(map.NodeOffset + 2, 5), output.Skins[map.SkinOffset].JointNodeIndices);
            Assert.Equal(map.NodeOffset + 1, output.Skins[map.SkinOffset].SkeletonRootNodeIndex);
            Assert.Equal(original.Skins[0].InverseBindMatrices, output.Skins[map.SkinOffset].InverseBindMatrices);
        }

        Assert.Equal(["first", "second", "third"], result.Placements.Select(map => map.Placement.Identity));
        Assert.Equal(source.Images[0].CopyContent(), independent.Images[0].CopyContent());
        Assert.NotSame(source.Images[0], independent.Images[0]);
    }

    /// <summary>Selected scenes control visibility while other source roots and their joints retain the placement transform.</summary>
    [Fact]
    public void AlternativeScenesAndOutsideSelectionJointsRetainCorrectWorldPoses()
    {
        var source = Source();
        var result = Compose(new ModelScenePlacement("alternative", source, Matrix4x4.CreateTranslation(10, 0, 0), 1),
            new ModelScenePlacement("primary", source, Matrix4x4.CreateTranslation(20, 0, 0)));
        var first = result.Placements[0];
        var second = result.Placements[1];
        Assert.Equal(5, result.Document.Scenes.Count);
        var evaluator = new ScenePoseEvaluator(result.Document, TestContext.Current.CancellationToken);
        var combined = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(combined, TestContext.Current.CancellationToken);

        Assert.Equal(2, combined.Instances.Count);
        Assert.DoesNotContain(combined.Instances, instance => instance.NodeIndex == first.NodeOffset);
        var rigid = combined.Instances.Select((instance, index) => (instance, index))
            .Single(item => item.instance.NodeIndex == first.NodeOffset + 7);
        Assert.Equal(new Vector3(7.5f, 0, 0), combined.GetWorldPositions(rigid.index).Span[0]);
        var skinned = combined.Instances.Select((instance, index) => (instance, index))
            .Single(item => item.instance.NodeIndex == second.NodeOffset);
        // Base X=1 plus default morph1, then exact weighted joint X=2.75 and placement20.
        Assert.Equal(new Vector3(24.75f, 2, 0), combined.GetWorldPositions(skinned.index).Span[0]);
        Assert.Equal(new Vector3(14, 2, 0), combined.WorldMatrices.Span[first.NodeOffset + 6].Translation);

        var retainedPrimary = evaluator.CreateWorkspace(first.SceneOffset, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(retainedPrimary, TestContext.Current.CancellationToken);
        Assert.Equal(first.NodeOffset, Assert.Single(retainedPrimary.Instances).NodeIndex);
        Assert.Equal(new Vector3(14.75f, 2, 0), retainedPrimary.GetWorldPositions(0).Span[0]);
        Assert.Equal(new SceneElementRef(SceneElementKind.Scene, first.SceneOffset + 1),
            first.Map(new SceneElementRef(SceneElementKind.Scene, 1)));
        Assert.Equal([0, 1, 8, 9, 10], source.Scenes[0].RootNodeIndices);
    }

    /// <summary>Each placement has independent channel targets while every immutable key and matrix buffer remains shared.</summary>
    [Fact]
    public void AnimationTargetsAreIndependentWithoutCopyingKeyPayloads()
    {
        var source = Source();
        var result = Compose(new ModelScenePlacement("first", source, Matrix4x4.CreateTranslation(10, 0, 0)),
            new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(20, 0, 0)));
        var original = source.Animations[0];
        foreach (var map in result.Placements)
        {
            var clip = result.Document.Animations[map.AnimationOffset];
            Assert.Equal(original.Name, clip.Name);
            Assert.Equal(original.DurationSeconds, clip.DurationSeconds);
            Assert.Equal(original.ExtrasJson, clip.ExtrasJson);
            var morph = Assert.Single(clip.MorphTracks);
            Assert.Equal(map.NodeOffset, morph.NodeIndex);
            Assert.Same(original.MorphTracks[0].Times, morph.Times);
            Assert.Same(original.MorphTracks[0].Weights, morph.Weights);
            Assert.Equal(original.MorphTracks[0].Interpolation, morph.Interpolation);
            var transform = Assert.Single(clip.TransformTracks);
            Assert.Equal(map.NodeOffset + 2, transform.NodeIndex);
            Assert.Same(original.TransformTracks[0].Times, transform.Times);
            Assert.Same(original.TransformTracks[0].Values, transform.Values);
            Assert.Equal(original.TransformTracks[0].Property, transform.Property);
            var matrix = Assert.Single(clip.MatrixTracks);
            Assert.Equal(map.NodeOffset + 8, matrix.NodeIndex);
            Assert.Same(original.MatrixTracks[0].Times, matrix.Times);
            Assert.Same(original.MatrixTracks[0].Matrices, matrix.Matrices);
            Assert.Equal(original.MatrixTracks[0].Interpolation, matrix.Interpolation);
            Assert.Equal(original.MatrixTracks[0].CurveDurationSeconds, matrix.CurveDurationSeconds);
            Assert.Equal(map.NodeOffset + 3, Assert.Single(clip.TransformBases).NodeIndex);
            Assert.Equal(original.TransformBases[0].PostTransform, clip.TransformBases[0].PostTransform);
        }

        var evaluator = new ScenePoseEvaluator(result.Document, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(pose, result.Placements[1].AnimationOffset, 1, TestContext.Current.CancellationToken);
        Assert.Equal(10, pose.WorldMatrices.Span[result.Placements[0].NodeOffset + 8].Translation.X);
        Assert.Equal(28, pose.WorldMatrices.Span[result.Placements[1].NodeOffset + 8].Translation.X);
        Assert.Equal(.5f, pose.GetMorphWeights(result.Placements[0].NodeOffset).Span[0]);
        Assert.Equal(1f, pose.GetMorphWeights(result.Placements[1].NodeOffset).Span[0]);
        Assert.Equal(new Vector3(20, 6, 0), pose.WorldMatrices.Span[result.Placements[1].NodeOffset + 2].Translation);
    }

    /// <summary>
    ///     Opaque source indices remain unchanged while typed native targets and the composition carrier describe their
    ///     output scope.
    /// </summary>
    [Fact]
    public void NativeRowsAndDocumentMetadataRetainOriginalScopeAndProvenance()
    {
        var source = Source();
        var result = Compose(new ModelScenePlacement("first", source, Matrix4x4.Identity),
            new ModelScenePlacement("second", source, Matrix4x4.Identity));
        var carrier = JsonNode.Parse(result.Document.ExtrasJson!)!["multitoolComposition"]!;
        Assert.Equal(2, carrier["version"]!.GetValue<int>());
        var sources = carrier["sources"]!.AsArray();
        Assert.Single(sources);
        for (var index = 0; index < result.Placements.Count; index++)
        {
            var map = result.Placements[index];
            var nativeDocument = result.Document.NativeStates[map.NativeStateOffset];
            var nativeNode = result.Document.NativeStates[map.NativeStateOffset + 1];
            Assert.Equal(new SceneElementRef(SceneElementKind.Document), nativeDocument.Target);
            Assert.Equal(new SceneElementRef(SceneElementKind.Node, map.NodeOffset), nativeNode.Target);
            Assert.Equal(source.NativeStates[0].PayloadJson, nativeDocument.PayloadJson);
            Assert.Equal(source.NativeStates[1].PayloadJson, nativeNode.PayloadJson);
            Assert.Same(source.NativeStates[1].SourceLocation, nativeNode.SourceLocation);
            Assert.Equal(source.NativeStates[1].CopyRawContent(), nativeNode.CopyRawContent());
            Assert.Equal(source.Nodes[0].ExtrasJson, result.Document.Nodes[map.NodeOffset].ExtrasJson);
            Assert.Same(source.Diagnostics[0], result.Document.Diagnostics[map.DiagnosticOffset]);
            var metadata = carrier["placements"]![index]!;
            Assert.Equal(map.Placement.Identity, metadata["identity"]!.GetValue<string>());
            Assert.Equal(0, metadata["source"]!.GetValue<int>());
            var declaration = sources[metadata["source"]!.GetValue<int>()]!;
            Assert.Equal(source.SourceIdentity, declaration["sourceIdentity"]!.GetValue<string>());
            Assert.Equal(source.ExtrasJson, declaration["sourceExtrasJson"]!.GetValue<string>());
            Assert.Equal(source.SourceProvenance!.RelativePath,
                declaration["sourceProvenance"]!["relativePath"]!.GetValue<string>());
            Assert.Equal(source.SourceProvenance.Sha256,
                declaration["sourceProvenance"]!["sha256"]!.GetValue<string>());
            Assert.Equal(map.NodeOffset, metadata["ranges"]!["nodes"]![0]!.GetValue<int>());
            Assert.Equal(source.Nodes.Count, metadata["ranges"]!["nodes"]![1]!.GetValue<int>());
            Assert.Equal(map.NativeStateOffset, metadata["ranges"]!["nativeStates"]![0]!.GetValue<int>());
            Assert.Equal(new SceneElementRef(SceneElementKind.MorphTarget, map.MeshOffset, 0, 0),
                map.Map(new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0)));
            foreach (var reference in new[]
                     {
                         new SceneElementRef(SceneElementKind.Primitive, 0, 0),
                         new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0)
                     })
            {
                Assert.True(map.TryGetSource(map.Map(reference), out var original));
                Assert.Equal(reference, original);
            }

            Assert.True(map.TryGetSource(nativeNode.Target, out var originalNode));
            Assert.Equal(source.NativeStates[1].Target, originalNode);
            Assert.False(map.TryGetSource(new SceneElementRef(SceneElementKind.Node,
                map.NodeOffset + source.Nodes.Count), out var helper));
            Assert.Null(helper);
            Assert.False(map.TryGetSource(new SceneElementRef(SceneElementKind.Node,
                result.Document.Nodes.Count), out var outside));
            Assert.Null(outside);
        }

        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 0), source.NativeStates[1].Target);
        Assert.Equal("{\"sourceNode\":0}", source.NativeStates[1].PayloadJson);
        Assert.Equal(new byte[] { 9, 8, 7 }, source.NativeStates[1].CopyRawContent());
        Assert.Equal("source-generation:3/occurrence:2", source.SourceIdentity);
    }

    /// <summary>
    ///     Layer IDs, exclusive groups and flipbook groups are placement-qualified while their original members and
    ///     timing survive.
    /// </summary>
    [Fact]
    public void LayersAndFlipbooksRemainIndependentAcrossPlacements()
    {
        var source = Source(true);
        var result = Compose(new ModelScenePlacement("first", source, Matrix4x4.Identity),
            new ModelScenePlacement("second", source, Matrix4x4.Identity));
        Assert.Equal(4, result.Document.LayerSets.Count);
        Assert.Equal(4, result.Document.LayerSets.Select(layer => layer.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(2,
            result.Document.LayerSets.Select(layer => layer.ExclusiveGroup).Distinct(StringComparer.Ordinal).Count());
        var groups = new List<string>();
        foreach (var map in result.Placements)
        {
            var world = Assert.Single(result.Document.LayerSets,
                layer => layer.Members.SequenceEqual(new[] { map.NodeOffset, map.NodeOffset + 7, map.NodeOffset }));
            Assert.Equal("same", world.Label);
            Assert.True(world.DefaultOn);
            Assert.Equal("fixture.world", world.SourceKind);
            var first = result.Document.Nodes[map.NodeOffset + 9].Presentation!.Flipbook!;
            var second = result.Document.Nodes[map.NodeOffset + 10].Presentation!.Flipbook!;
            Assert.Equal(first.GroupIdentity, second.GroupIdentity);
            Assert.Equal(0, first.FrameIndex);
            Assert.Equal(1, second.FrameIndex);
            Assert.Equal(2, first.FrameCount);
            Assert.Equal(.8192, first.PeriodSeconds);
            groups.Add(first.GroupIdentity);
        }

        Assert.NotEqual(groups[0], groups[1]);
        SceneValidation.ValidateStructure(result.Document, TestContext.Current.CancellationToken);
        var withoutLayers = Source();
        var flipbookOnly = Compose(new ModelScenePlacement("first", withoutLayers, Matrix4x4.Identity),
            new ModelScenePlacement("second", withoutLayers, Matrix4x4.Identity));
        _ = new ScenePresentationWorkspace(flipbookOnly.Document, 0, TestContext.Current.CancellationToken);
        Assert.Equal("spin", source.Nodes[9].Presentation!.Flipbook!.GroupIdentity);
        Assert.Equal("world", source.LayerSets[0].Id);
        Assert.Equal("choices", source.LayerSets[0].ExclusiveGroup);
    }

    /// <summary>
    ///     Invalid placements, cancellation, and bounded enumeration leave source payloads unchanged and release the
    ///     producer.
    /// </summary>
    [Fact]
    public void CancellationAndDuplicatePlacementIdsLeaveSourceUntouched()
    {
        var source = Source();
        var placement = new ModelScenePlacement("same-id", source, Matrix4x4.Identity);
        var geometry = source.Meshes[0].Primitives[0].Vertices;
        var keys = source.Animations[0].MatrixTracks[0].Matrices;
        var bytes = source.Images[0].CopyContent();
        Assert.ThrowsAny<ArgumentException>(() => Compose(placement, placement));
        Assert.Throws<OperationCanceledException>(() => ModelSceneComposer.Compose("canceled", [placement],
            new SceneUnits(1, SceneValueProvenance.Authored), cancellationToken: new CancellationToken(true)));
        Assert.Throws<ArgumentException>(() => new ModelScenePlacement("root-flipbook", source, Matrix4x4.Identity,
            presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("root", 0, 1, 1))));

        var tiny = new ModelDocument("fixture", "empty", [new SceneDefinition("empty", [0])],
            [new SceneNode("empty", Matrix4x4.Identity)], []);
        var disposed = false;
        var produced = 0;
        Assert.Throws<NotSupportedException>(() => ModelSceneComposer.Compose("too many", TooMany(),
            new SceneUnits(1, SceneValueProvenance.Authored),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(ModelSceneComposer.MaximumPlacements + 1, produced);
        Assert.True(disposed);

        Assert.Equal(11, source.Nodes.Count);
        Assert.Equal([0, 1, 8, 9, 10], source.Scenes[0].RootNodeIndices);
        Assert.Same(geometry, source.Meshes[0].Primitives[0].Vertices);
        Assert.Same(keys, source.Animations[0].MatrixTracks[0].Matrices);
        Assert.Equal(bytes, source.Images[0].CopyContent());
        Assert.Equal(0, source.Animations[0].MorphTracks[0].NodeIndex);

        // <summary>Supplies one over-limit placement without retaining an array and records enumerator retirement.</summary>
        // <returns>A finite source sequence whose finally block runs when admission stops early.</returns>
        IEnumerable<ModelScenePlacement> TooMany()
        {
            try
            {
                for (var index = 0; index <= ModelSceneComposer.MaximumPlacements; index++)
                {
                    produced++;
                    yield return new ModelScenePlacement(index.ToString(CultureInfo.InvariantCulture), tiny,
                        Matrix4x4.Identity);
                }
            }
            finally
            {
                disposed = true;
            }
        }
    }

    /// <summary>Composes the supplied source occurrences with an explicit output coordinate declaration.</summary>
    /// <param name="placements">Exact source objects and occurrence identities, including deliberately duplicate test inputs.</param>
    /// <returns>The actual public composition result without an exporter or rendering intermediate.</returns>
    private static ModelCompositionResult Compose(params ModelScenePlacement[] placements)
    {
        return ModelSceneComposer.Compose("combined", placements, new SceneUnits(1, SceneValueProvenance.Authored),
            new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored), "composition:fixture",
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Builds a compact complete source with alternative scenes, five skin lanes, independent channels, and opaque
    ///     metadata.
    /// </summary>
    /// <param name="includeLayers">
    ///     Whether to retain source layers for composition-only checks, outside legacy pose
    ///     interpretation.
    /// </param>
    /// <returns>An independently owned model whose equal labels never serve as resource or placement identities.</returns>
    private static ModelDocument Source(bool includeLayers = false)
    {
        var influences = new SceneSkinInfluences(5,
            [0, 1, 2, 3, 4, 0, 1, 2, 3, 4, 0, 1, 2, 3, 4],
            [
                .125f, .125f, .125f, .125f, .5f, .125f, .125f, .125f, .125f, .5f,
                .125f, .125f, .125f, .125f, .5f
            ]);
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 1, 0), Vector3.UnitX, Vector4.One, Vector2.UnitX),
            new(new Vector3(1, 0, 1), Vector3.UnitX, Vector4.One, Vector2.UnitY)
        ];
        var morph = new SceneMorphTarget("same", Enumerable.Repeat(new Vector3(2, 0, 0), 3));
        var mesh = new SceneMesh("same", [
            new ScenePrimitive("same", vertices, [0, 1, 2], 0,
                morphTargets: [morph], skinInfluences: influences)
        ], morphWeights: [.25f]);
        var nodes = new List<SceneNode>
        {
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(100)), meshIndex: 0, skinIndex: 0,
                morphWeights: [.5f], extrasJson: "{\"nodeOpaque\":{\"joint\":2}}"),
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [2, 3, 4, 5, 6])
        };
        for (var index = 0; index < 5; index++)
        {
            nodes.Add(new SceneNode("same", new SceneTrs(new Vector3(index, 2, 0), Quaternion.Identity, Vector3.One)));
        }

        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(-4, 0, 0), meshIndex: 0));
        var shear = Matrix4x4.Identity;
        shear.M12 = .25f;
        nodes.Add(new SceneNode("same", shear));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity,
            presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("spin", 0, 2, .8192))));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity,
            presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("spin", 1, 2, .8192))));
        var endpoint = shear;
        endpoint.M41 = 8;
        var clip = new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])],
            "{\"clipOpaque\":{\"node\":8}}",
            [new SceneTransformTrack(2, SceneTransformProperty.Translation, [0, 1], [0, 2, 0, 0, 6, 0])],
            [new SceneMatrixTrack(8, [0, 1], [shear, endpoint], SceneMatrixInterpolation.LinearClamped)],
            1.75f, [new SceneTransformBasis(3, shear)]);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
        var location = new SceneSourceLocation("source-generation:3/occurrence:2", "shape:12", 64, 3);
        return new ModelDocument("fixture", "same", [
                    new SceneDefinition("same", [0, 1, 8, 9, 10]),
                    new SceneDefinition("same", [7, 8, 9, 10])
                ], nodes, [mesh],
                [
                    new SceneMaterial("same", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)
                    {
                        NormalTexture = new SceneTextureBinding(0, 1), SpecularTexture = new SceneTextureBinding(0, 0),
                        SpecularFactor = .5f
                    }
                ],
                [new SceneImage("same", png)], [
                    new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                    new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)
                ], [clip],
                sourceIdentity: "source-generation:3/occurrence:2",
                extrasJson: "{\"opaque\":{\"node\":0,\"keep\":true}}",
                skins: [new SceneSkin("same", [2, 3, 4, 5, 6], Enumerable.Repeat(Matrix4x4.Identity, 5), 1)],
                diagnostics: [new SceneDiagnostic("fixture.notice", DocumentText.Raw("Retain original diagnostic."))],
                units: new SceneUnits(1, SceneValueProvenance.ReverseEngineered, "Source units remain source-scoped."),
                sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                    provenance: SceneValueProvenance.Authored),
                nativeStates:
                [
                    new SceneNativeState(new SceneElementRef(SceneElementKind.Document), "fixture.document", 1,
                        "{\"sourceNode\":0}"),
                    new SceneNativeState(new SceneElementRef(SceneElementKind.Node, 0), "fixture.node", 1,
                        "{\"sourceNode\":0}", location, new byte[] { 9, 8, 7 })
                ],
                layerSets: includeLayers
                    ?
                    [
                        new SceneLayerSet("world", "same", [0, 7, 0], true, "fixture.world", "choices"),
                        new SceneLayerSet("icons", "same", [9, 10], false, "fixture.icons", "choices")
                    ]
                    : [])
            { SourceProvenance = new SceneSourceProvenance("level/source.fixture", new string('b', 64)) };
    }
}
