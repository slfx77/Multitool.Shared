// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks that only selected ordinary draws retain output resources and that original identities remain explicit.</summary>
public sealed class ModelGltfDrawSelectionTests
{
    /// <summary>
    ///     Layer-hidden and disconnected source nodes cannot pull unused meshes, primitives, materials, or images into
    ///     output.
    /// </summary>
    [Fact]
    public void MapsUseOriginalOrderAndExcludeHiddenAndNonRenderResources()
    {
        SceneMesh[] meshes =
        [
            new("same", [Primitive(0)]), new("same", [Primitive(1)]),
            new("same", [Primitive(1, ScenePrimitivePurpose.Collision), Primitive(3), Primitive(2)]),
            new("same", [Primitive(0)])
        ];
        SceneMaterial[] materials = [Material(0), Material(2), Material(3), Material(1)];
        var source = new ModelDocument("fixture", "selection", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", Matrix4x4.Identity, [1, 2]),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 2),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("orphan", Matrix4x4.Identity, meshIndex: 3)
            ],
            meshes, materials, Images(4), [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            layerSets: [new SceneLayerSet("off", "same", [2], false, "opaque")]);
        var layers = ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken);

        var plan = ModelGltfDrawSelection.Plan(source, layers, TestContext.Current.CancellationToken);

        Assert.True(plan.IsSupported);
        Assert.True(plan.HasDrawableGeometry);
        Assert.Equal([-1, -1, 0, -1], plan.MeshMap);
        Assert.Equal([-1, -1, 0, 1], plan.MaterialMap);
        Assert.Equal([-1, 0, -1, 1], plan.ImageMap);
        Assert.Equal([2], plan.UsedMeshIndices);
        Assert.Equal([2, 3], plan.UsedMaterialIndices);
        Assert.Equal([1, 3], plan.UsedImageIndices);
        Assert.Equal([1, 2], plan.KeptPrimitiveIndices[2]);
        Assert.Empty(plan.KeptPrimitiveIndices[0]);
        Assert.Empty(plan.KeptPrimitiveIndices[1]);
        Assert.Empty(plan.KeptPrimitiveIndices[3]);
        Assert.Equal(new int?[] { null, 0, null, null }, plan.NodeMeshIndices);
        Assert.True(layers.Nodes[2].KeepMesh);
        Assert.Same(source, plan.Source);
        Assert.Same(layers, plan.Layers);
        var purpose = Assert.Single(plan.Fidelity,
            row => row.Target == new SceneElementRef(SceneElementKind.Primitive, 2, 0));
        Assert.Equal("draw/primitive-purpose", purpose.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Dropped, purpose.Outcome);
        Assert.Contains("Collision", purpose.Description, StringComparison.Ordinal);
        Assert.Contains(plan.Fidelity,
            row => row.Target == new SceneElementRef(SceneElementKind.Mesh, 3) && row.FeatureId == "draw/mesh");
        Assert.Contains(plan.Fidelity,
            row => row.Target == new SceneElementRef(SceneElementKind.Material, 1) && row.FeatureId == "draw/material");
        Assert.Contains(plan.Fidelity,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 2) && row.FeatureId == "draw/image");
        Assert.Equal(4, source.Meshes.Count);
        Assert.Equal(3, source.Meshes[2].Primitives.Count);
    }

    /// <summary>Source roles suppress only their own mesh; ordinary descendants retain independently selected resources.</summary>
    /// <param name="role">The parent node's source role.</param>
    /// <param name="ordinary">Whether its own Render geometry should be retained.</param>
    [Theory]
    [InlineData(null, true)]
    [InlineData(SceneNodeRole.Transform, true)]
    [InlineData(SceneNodeRole.Joint, true)]
    [InlineData(SceneNodeRole.Helper, false)]
    [InlineData(SceneNodeRole.Marker, false)]
    [InlineData(SceneNodeRole.Collision, false)]
    [InlineData(SceneNodeRole.NoDraw, false)]
    public void NodeRoleDoesNotInventSubtreeVisibility(SceneNodeRole? role, bool ordinary)
    {
        var source = new ModelDocument("fixture", "roles", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", Matrix4x4.Identity, [1], 0) { Role = role },
                new SceneNode("child", Matrix4x4.Identity, meshIndex: 1)
            ],
            [new SceneMesh("same", [Primitive()]), new SceneMesh("same", [Primitive()])]);

        var plan = Plan(source);

        Assert.True(plan.IsSupported);
        int[] expectedMeshes = ordinary ? [0, 1] : [1];
        Assert.Equal(expectedMeshes, plan.UsedMeshIndices);
        Assert.Equal(ordinary ? 0 : null, plan.NodeMeshIndices[0]);
        Assert.Equal(ordinary ? 1 : 0, plan.NodeMeshIndices[1]);
        Assert.Equal([1], plan.Layers.Nodes[0].Children);
        if (!ordinary)
        {
            Assert.Contains(plan.Fidelity, row => row.Target == new SceneElementRef(SceneElementKind.Node, 0) &&
                                                  row.FeatureId == "draw/node-role" &&
                                                  row.ReasonCode == "draw.node-role-suppressed");
        }
    }

    /// <summary>All seven current standard bindings are retained, while unprojected source-layer images remain unembedded.</summary>
    [Fact]
    public void StandardBindingsIncludeExactImageOccurrencesButNotUnprojectedLayers()
    {
        var copy = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var unprojected = new SceneTextureLayer(SceneTextureLayerRole.Parallax, new SceneTextureBinding(7, 0),
            SceneTextureSwizzle.Identity,
            copy, copy, Vector4.One, Vector4.One);
        var material = new SceneMaterial("same", Vector4.One, new SceneTextureBinding(6, 0), unlit: false)
        {
            NormalTexture = new SceneTextureBinding(5, 0), MetallicRoughnessTexture = new SceneTextureBinding(4, 0),
            SpecularTexture = new SceneTextureBinding(3, 0),
            SpecularColorTexture = new SceneTextureBinding(2, 0), OcclusionTexture = new SceneTextureBinding(1, 0),
            EmissiveTexture = new SceneTextureBinding(0, 0)
        };
        var sourceMaterial = SceneMaterial.FromSource("same",
            new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert, [unprojected]));
        var source = new ModelDocument("fixture", "bindings", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Primitive(0), Primitive(1)])],
            [material, sourceMaterial], Images(8),
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);

        var plan = Plan(source);

        Assert.True(plan.IsSupported);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], plan.UsedImageIndices);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, -1], plan.ImageMap);
        Assert.Equal(7, plan.UsedImageIndices.Count);
        Assert.Same(unprojected, source.Materials[1].Layers[0]);
        Assert.Contains(plan.Fidelity, row => row.Target == new SceneElementRef(SceneElementKind.Image, 7) &&
                                              row.ReasonCode == "draw.image-unsampled");
    }

    /// <summary>Suppressing an existing morph target is unsupported instead of silently deleting or redirecting its track.</summary>
    [Fact]
    public void SuppressedMorphTargetMakesPlanUnsupported()
    {
        var morph = new SceneMorphTarget("target", Enumerable.Repeat(Vector3.UnitZ, 3));
        var primitive = new ScenePrimitive("morph", Primitive().Vertices, [0, 1, 2], morphTargets: [morph]);
        var animation = new SceneAnimation("clip", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])]);
        var source = new ModelDocument("fixture", "morph", [new SceneDefinition("scene", [0])],
            [new SceneNode("hidden own mesh", Matrix4x4.Identity, meshIndex: 0) { Role = SceneNodeRole.NoDraw }],
            [new SceneMesh("mesh", [primitive])], animations: [animation]);

        var plan = Plan(source);

        Assert.False(plan.IsSupported);
        Assert.False(plan.HasDrawableGeometry);
        Assert.Null(plan.NodeMeshIndices[0]);
        Assert.Contains("morph", plan.Limitation, StringComparison.Ordinal);
        Assert.Contains(plan.Fidelity, row => row.Target == new SceneElementRef(SceneElementKind.Animation, 0) &&
                                              row.FeatureId == "draw/morph-targets/0" &&
                                              row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Same(animation, source.Animations[0]);
        Assert.Equal(0, animation.MorphTracks[0].NodeIndex);
    }

    /// <summary>
    ///     A selected mesh containing only non-render purposes yields a supported empty draw plan for writer skip
    ///     behavior.
    /// </summary>
    [Fact]
    public void EmptyDrawableGeometryIsSupportedWithoutResourceRetention()
    {
        var source = new ModelDocument("fixture", "empty draw", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("mesh",
                    [Primitive(0, ScenePrimitivePurpose.Collision), Primitive(0, ScenePrimitivePurpose.NoDraw)])
            ],
            [Material(0)], Images(1), [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);

        var plan = Plan(source);

        Assert.True(plan.IsSupported);
        Assert.False(plan.HasDrawableGeometry);
        Assert.Empty(plan.UsedMeshIndices);
        Assert.Empty(plan.UsedMaterialIndices);
        Assert.Empty(plan.UsedImageIndices);
        Assert.Equal([-1], plan.MeshMap);
        Assert.Equal([-1], plan.MaterialMap);
        Assert.Equal([-1], plan.ImageMap);
        Assert.Null(plan.NodeMeshIndices[0]);
        Assert.Equal(2, plan.Fidelity.Count(row => row.Target.Kind == SceneElementKind.Primitive));
    }

    /// <summary>Cancellation and mismatched source plans cannot return mappings for another source.</summary>
    [Fact]
    public void CancellationAndDocumentIdentityAreEnforced()
    {
        var source = new ModelDocument("fixture", "empty", [new SceneDefinition("scene", [])], [], []);
        var other = new ModelDocument("fixture", "empty", [new SceneDefinition("scene", [])], [], []);
        var layers = ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() =>
            ModelGltfDrawSelection.Plan(other, layers, TestContext.Current.CancellationToken));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfDrawSelection.Plan(source, layers, cancellation.Token));
    }

    /// <summary>Composes default layer planning with draw selection against the same exact source object.</summary>
    /// <param name="source">The source document.</param>
    /// <returns>The source-bound draw plan.</returns>
    private static ModelGltfDrawPlan Plan(ModelDocument source)
    {
        return ModelGltfDrawSelection.Plan(source,
            ModelGltfLayers.Plan(source, new ModelLayerSelection(), TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a small primitive with explicit material and source-purpose variations.</summary>
    /// <param name="material">The optional original material index.</param>
    /// <param name="purpose">The exact source geometry purpose.</param>
    /// <returns>A reusable triangle with no copied image or application state.</returns>
    private static ScenePrimitive Primitive(int? material = null,
        ScenePrimitivePurpose purpose = ScenePrimitivePurpose.Render)
    {
        return new ScenePrimitive("same", [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], material) { Purpose = purpose };
    }

    /// <summary>Creates one ordinary base-image material with a deliberately repeated label.</summary>
    /// <param name="image">The original image occurrence.</param>
    /// <returns>The immutable material.</returns>
    private static SceneMaterial Material(int image)
    {
        return new SceneMaterial("same", Vector4.One, new SceneTextureBinding(image, 0));
    }

    /// <summary>Creates repeated labels and repeated encoded bytes that still have distinct source occurrence indices.</summary>
    /// <param name="count">The source image domain size.</param>
    /// <returns>Distinct immutable image objects; draw selection never inspects their encoded payloads.</returns>
    private static SceneImage[] Images(int count)
    {
        return Enumerable.Range(0, count)
            .Select(_ => new SceneImage("same", new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })).ToArray();
    }
}
