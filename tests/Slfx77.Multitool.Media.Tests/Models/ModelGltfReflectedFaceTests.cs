// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks reflection visibility through published GLB indices, identities, animation and retained vertex
///     channels.
/// </summary>
public sealed class ModelGltfReflectedFaceTests : IDisposable
{
    private static readonly int[] OriginalIndices = [0, 1, 2];
    private static readonly int[] ReversedIndices = [0, 2, 1];
    private static readonly int[] JointNodeIndices = [1, 2, 3, 4, 5];
    private static readonly int[] InfluenceIndices = [0, 1, 2, 3, 4];
    private static readonly float[] InfluenceWeights = [.125f, .125f, .25f, .25f, .25f];
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-glb-reflection-").FullName;

    /// <summary>Removes only this fixture's verified temporary output directory.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-glb-reflection-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove an unowned reflection test directory.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Oppositely transformed placements retain their identities and exchange only the required triangle corners.</summary>
    /// <param name="clockwise">Whether the existing material conversion also reverses triangle corners.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedMeshPlacementsComposeMaterialAndReflectionReversal(bool clockwise)
    {
        var source = Document([Placement(1), Placement(-1), Placement(-1)], clockwise: clockwise);
        var original = source.Meshes[0].Primitives[0];
        var (graph, fidelity) = await Write(source);
        Assert.Equal(clockwise ? ReversedIndices : OriginalIndices, Indices(graph, 0));
        Assert.Equal(clockwise ? OriginalIndices : ReversedIndices, Indices(graph, 1));
        Assert.NotSame(graph.LogicalNodes[0].Mesh, graph.LogicalNodes[1].Mesh);
        Assert.Same(graph.LogicalNodes[1].Mesh, graph.LogicalNodes[2].Mesh);
        for (var node = 0; node < 3; node++)
        {
            Assert.Equal("same", graph.LogicalNodes[node].Name);
            var primitive = graph.LogicalNodes[node].Mesh!.Primitives[0];
            Assert.Equal(original.Vertices.Select(vertex => vertex.Position),
                primitive.GetVertexAccessor("POSITION").AsVector3Array());
            Assert.Equal(original.Vertices.Select(vertex => vertex.Normal),
                primitive.GetVertexAccessor("NORMAL").AsVector3Array());
            Assert.Equal("reflected-face-drawn-winding", Visibility(fidelity, node).ReasonCode);
            Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, node).Outcome);
        }

        Assert.Single(source.Meshes);
        Assert.Equal(ModelFidelityOutcome.Converted, Assert.Single(fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Primitive, 0, 0) &&
                   row.FeatureId == "geometry/triangles").Outcome);
        Assert.Equal(OriginalIndices, original.Indices);
        Assert.All(source.Nodes, node => Assert.Equal(0, node.MeshIndex));
    }

    /// <summary>Ancestor and output-coordinate reflections compose instead of inspecting only the mesh's local transform.</summary>
    /// <param name="reflectedAncestor">Whether the source parent contributes a negative determinant.</param>
    /// <param name="reflectedCoordinates">Whether the source basis requires a reflected output parent.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task FinalAncestryIncludesSourceAndCoordinateParents(bool reflectedAncestor, bool reflectedCoordinates)
    {
        var source = Document([
            new SceneNode("parent", Matrix4x4.CreateScale(reflectedAncestor ? -1 : 1, 1, 1), [1]),
            Placement(1)
        ], [0], leftHanded: reflectedCoordinates);
        var (graph, fidelity) = await Write(source);
        var negative = reflectedAncestor != reflectedCoordinates;
        Assert.Equal(negative, graph.LogicalNodes[1].WorldMatrix.GetDeterminant() < 0);
        Assert.Equal(negative ? ReversedIndices : OriginalIndices, Indices(graph, 1));
        Assert.Same(graph.LogicalNodes[0], graph.LogicalNodes[1].VisualParent);
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 1).Outcome);
    }

    /// <summary>Two-sided and explicitly nondrawn instances have no orientation-selective visibility to compensate.</summary>
    [Fact]
    public async Task TwoSidedAndNoDrawInstancesRemainInapplicable()
    {
        var source = Document([
            Placement(-1), new SceneNode("hidden", Matrix4x4.CreateScale(-1, 1, 1), meshIndex: 0)
                { Role = SceneNodeRole.NoDraw }
        ], doubleSided: true);
        var (graph, fidelity) = await Write(source);
        Assert.Equal(OriginalIndices, Indices(graph, 0));
        Assert.True(graph.LogicalNodes[0].Mesh!.Primitives[0].Material!.DoubleSided);
        Assert.Null(graph.LogicalNodes[1].Mesh);
        Assert.Equal(ModelFidelityOutcome.Metadata, Visibility(fidelity, 0).Outcome);
        Assert.Equal("reflected-face-inapplicable", Visibility(fidelity, 0).ReasonCode);
        Assert.DoesNotContain(fidelity.Rows, row => row.Target == new SceneElementRef(SceneElementKind.Node, 1) &&
                                                    row.FeatureId.StartsWith("reflectedFaces/",
                                                        StringComparison.Ordinal));
    }

    /// <summary>
    ///     The authored-front declaration retains native rigid compensation and never infers skin orientation from joint
    ///     signs.
    /// </summary>
    /// <param name="skinned">Whether the placement is deformed by a joint palette.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthoredFrontSeparatesRigidAndSkinnedSemantics(bool skinned)
    {
        var source = skinned
            ? Skinned(SceneReflectedFaceRule.AuthoredFront)
            : Document([Placement(-1)], rule: SceneReflectedFaceRule.AuthoredFront);
        var (graph, fidelity) = await Write(source);
        Assert.Equal(OriginalIndices, Indices(graph, 0));
        var row = Visibility(fidelity, 0);
        Assert.Equal(skinned ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Converted, row.Outcome);
        if (!skinned)
        {
            Assert.Equal("reflected-face-authored-front", row.ReasonCode);
        }
        else
        {
            Assert.Equal(1, row.Bounds!.ObservedError);
        }
    }

    /// <summary>Reflection handling keeps all five skin lanes, inverse binds, morph values and the original animation target.</summary>
    [Fact]
    public async Task DrawnSkinRetainsCompletePaletteMorphsAndAnimation()
    {
        var source = Skinned(SceneReflectedFaceRule.DrawnWinding);
        var (graph, fidelity) = await Write(source);
        Assert.Equal(ReversedIndices, Indices(graph, 0));
        var primitive = graph.LogicalNodes[0].Mesh!.Primitives[0];
        Assert.Equal(new Vector4(0, 1, 2, 3), primitive.GetVertexAccessor("JOINTS_0").AsVector4Array()[0]);
        Assert.Equal(new Vector4(4, 0, 0, 0), primitive.GetVertexAccessor("JOINTS_1").AsVector4Array()[0]);
        Assert.Equal(new Vector4(.125f, .125f, .25f, .25f),
            primitive.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[0]);
        Assert.Equal(new Vector4(.25f, 0, 0, 0), primitive.GetVertexAccessor("WEIGHTS_1").AsVector4Array()[0]);
        var original = source.Meshes[0].Primitives[0];
        Assert.Equal(original.MorphTargets[0].PositionDeltas,
            primitive.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
        var skin = Assert.Single(graph.LogicalSkins);
        Assert.Equal(JointNodeIndices, skin.Joints.Select(node => node.LogicalIndex));
        Assert.Equal(source.Skins[0].InverseBindMatrices, skin.InverseBindMatrices);
        Assert.Same(skin, graph.LogicalNodes[0].Skin);
        var channel = Assert.Single(Assert.Single(graph.LogicalAnimations).Channels);
        Assert.Same(graph.LogicalNodes[0], channel.TargetNode);
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 0).Outcome);
        Assert.Equal(5, original.SkinInfluences!.InfluencesPerVertex);
        Assert.Equal(OriginalIndices, original.Indices);
    }

    /// <summary>
    ///     Translation and rotation animation preserve reflection parity without losing their original target or key
    ///     channels.
    /// </summary>
    [Fact]
    public async Task TranslationAndRotationAnimationRemainLive()
    {
        var clip = new SceneAnimation("move", [], durationSeconds: 1, transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 2, 3, 4]),
            new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0])
        ]);
        var (graph, fidelity) = await Write(Document([Placement(-1)], animations: [clip]));
        Assert.Equal(ReversedIndices, Indices(graph, 0));
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal("move", animation.Name);
        Assert.Equal(2, animation.Channels.Count);
        Assert.All(animation.Channels, channel => Assert.Same(graph.LogicalNodes[0], channel.TargetNode));
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 0).Outcome);
    }

    /// <summary>Strictly negative linear scale remains reflected for the complete segment and can use one exact index variant.</summary>
    [Fact]
    public async Task StableNegativeScaleAnimationConverts()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [-1, 1, 1, -2, 1, 1]);
        var (graph, fidelity) = await Write(Document([Placement(-1)],
            animations: [new SceneAnimation("scale", [], transformTracks: [track])]));
        Assert.Equal(ReversedIndices, Indices(graph, 0));
        Assert.Single(Assert.Single(graph.LogicalAnimations).Channels);
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 0).Outcome);
    }

    /// <summary>
    ///     Unequal cubic intervals retain strictly negative control hulls, matching negative rest scale throughout the
    ///     clip.
    /// </summary>
    [Fact]
    public async Task StableNegativeCubicScaleAnimationConverts()
    {
        float[] times = [0, 2, 5];
        float[] values =
        [
            0, 0, 0, -1, 1, 1, -.75f, 0, 0,
            -.25f, 0, 0, -2, 1, 1, .25f, 0, 0,
            .25f, 0, 0, -.5f, 1, 1, 0, 0, 0
        ];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, times, values,
            SceneInterpolation.CubicSpline);
        var source = Document([Placement(-1)],
            animations: [new SceneAnimation("cubic scale", [], transformTracks: [track], durationSeconds: 5)]);
        var (graph, fidelity) = await Write(source);
        Assert.Equal(ReversedIndices, Indices(graph, 0));
        var sampler = Assert.Single(Assert.Single(graph.LogicalAnimations).Channels).GetScaleSampler();
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        var keys = sampler.GetCubicKeys().ToArray();
        Assert.Equal(times, keys.Select(key => key.Key));
        for (var segment = 0; segment < keys.Length - 1; segment++)
        {
            var start = keys[segment];
            var end = keys[segment + 1];
            var duration = end.Key - start.Key;
            Assert.True(start.Value.Value.X < 0 && end.Value.Value.X < 0);
            Assert.True(start.Value.Value.X + duration * start.Value.TangentOut.X / 3 < 0);
            Assert.True(end.Value.Value.X - duration * end.Value.TangentIn.X / 3 < 0);
            var middle = .5f * (start.Value.Value.X + end.Value.Value.X) +
                         .125f * duration * (start.Value.TangentOut.X - end.Value.TangentIn.X);
            Assert.Equal(segment == 0 ? -1.625f : -1.25f, middle);
        }

        Assert.Equal(-1, source.Nodes[0].LocalTrs!.Value.Scale.X);
        Assert.Equal(values, source.Animations[0].TransformTracks[0].Values);
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 0).Outcome);
    }

    /// <summary>Sign changes, singular keys and cubic interior crossings cannot be certified from rest or endpoint signs.</summary>
    /// <param name="caseIndex">Selects linear crossing, singular endpoint, cubic overshoot or a clip differing from rest.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task UnprovedAnimatedOrientationRetainsExplicitLoss(int caseIndex)
    {
        var cubic = caseIndex == 2;
        float[] values = cubic ? [0, 0, 0, 1, 1, 1, -8, 0, 0, 8, 0, 0, 1, 1, 1, 0, 0, 0]
            : caseIndex == 3 ? [1, 1, 1, 2, 1, 1] : [-1, 1, 1, caseIndex == 1 ? 0 : 1, 1, 1];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], values,
            cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear);
        var (graph, fidelity) = await Write(Document([Placement(cubic ? 1 : -1)],
            animations: [new SceneAnimation("changing", [], transformTracks: [track])]));
        var row = Visibility(fidelity, 0);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("reflected-face-unlowered", row.ReasonCode);
        Assert.Equal(1, row.Bounds!.ObservedError);
        Assert.Single(graph.LogicalAnimations);
    }

    /// <summary>A singular static placement remains an explicit visibility gap even without animation.</summary>
    [Fact]
    public async Task ZeroStaticScaleRemainsExplicit()
    {
        var (_, fidelity) = await Write(Document([Placement(0)]));
        Assert.Equal(ModelFidelityOutcome.Degraded, Visibility(fidelity, 0).Outcome);
        Assert.Equal("reflected-face-unlowered", Visibility(fidelity, 0).ReasonCode);
    }

    /// <summary>
    ///     Lit reflected shading remains separately qualified while positive placements and unlit surfaces avoid that
    ///     loss.
    /// </summary>
    /// <param name="reflected">Whether the final transform changes orientation.</param>
    /// <param name="flat">Whether the viewer derives geometric normals.</param>
    /// <param name="unlit">Whether shading normals affect the material.</param>
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public async Task NormalQualificationMatchesActualAffectedShading(bool reflected, bool flat, bool unlit)
    {
        var (_, fidelity) = await Write(Document([Placement(reflected ? -1 : 1)], flat: flat, unlit: unlit));
        var degraded = fidelity.Rows.Where(row => row.Target == new SceneElementRef(SceneElementKind.Node, 0) &&
                                                  row.FeatureId == "reflectedFaces/primitive/0/normals" &&
                                                  row.Outcome == ModelFidelityOutcome.Degraded).ToArray();
        Assert.Equal(reflected && !unlit ? 1 : 0, degraded.Length);
        Assert.Equal(ModelFidelityOutcome.Converted, Visibility(fidelity, 0).Outcome);
    }

    /// <summary>Cancellation during explicit plan resolution leaves the immutable source and output directory untouched.</summary>
    [Fact]
    public async Task CanceledResolutionDoesNotPublishOrMutateSource()
    {
        var source = Document([Placement(-1)]);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, TestContext.Current.CancellationToken);
        var plan = writer.Plan(source, environment, options, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelGlbWriter.ResolvePlan(plan, environment, cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_directory));
        Assert.Equal(OriginalIndices, source.Meshes[0].Primitives[0].Indices);
    }

    /// <summary>
    ///     Resolves the complete writer plan, publishes it and compares fidelity with the independently requested
    ///     resolution. An animated fixture's saved-pose row, skinned or rigid, is the one row that differs, planned in
    ///     the resolution and measured in the written report.
    /// </summary>
    /// <param name="source">The immutable fixture to publish.</param>
    /// <returns>The decoded GLB and its final source-indexed evidence.</returns>
    private async Task<(ModelRoot Graph, ModelFidelityReport Fidelity)> Write(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var resolved = ModelGlbWriter.ResolvePlan(plan, environment, token);
        var path = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".glb");
        var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        var measured = ModelGlbSavedPoseRows.AssertWrittenMatchesResolved(resolved, result.Fidelity);
        // Rigid clips are sampled as skinned ones are; this pinned the former skin-only selection.
        Assert.Equal(source.Animations.Count != 0, measured is not null);
        return (ModelRoot.Load(path), result.Fidelity);
    }

    /// <summary>Selects visibility by source node and primitive identity, independently of repeated labels.</summary>
    private static ModelFidelityRow Visibility(ModelFidelityReport fidelity, int node)
    {
        return Assert.Single(fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Node, node) &&
                   row.FeatureId == "reflectedFaces/primitive/0/visibility");
    }

    /// <summary>Reads actual stored triangle indices for one original-index output placement.</summary>
    private static int[] Indices(ModelRoot graph, int node)
    {
        return graph.LogicalNodes[node].Mesh!.Primitives[0]
            .GetIndexAccessor().AsIndicesArray().Select(index => checked((int)index)).ToArray();
    }

    /// <summary>Creates duplicate-labeled placements with an independently controlled signed X scale.</summary>
    private static SceneNode Placement(float x)
    {
        return new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(x, 1, 1)),
            meshIndex: 0);
    }

    /// <summary>Constructs a complete triangle fixture with explicit units, basis, reflection policy and optional animation.</summary>
    private static ModelDocument Document(SceneNode[] nodes, int[]? roots = null, bool clockwise = false,
        bool leftHanded = false, bool doubleSided = false, bool flat = false, bool unlit = true,
        SceneReflectedFaceRule rule = SceneReflectedFaceRule.DrawnWinding, SceneAnimation[]? animations = null,
        ScenePrimitive? primitive = null, SceneSkin[]? skins = null)
    {
        return new ModelDocument("fixture", "reflection",
            [new SceneDefinition("scene", roots ?? Enumerable.Range(0, nodes.Length))], nodes,
            [new SceneMesh("shared", [primitive ?? Triangle(flat)])],
            [
                new SceneMaterial("material", Vector4.One, doubleSided: doubleSided, unlit: unlit)
                    { RenderState = clockwise ? new SceneRenderState(frontFace: SceneFaceWinding.Clockwise) : null }
            ],
            animations: animations, skins: skins, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ,
                leftHanded ? SceneHandedness.LeftHanded : SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored))
        {
            ReflectedFaces =
                new SceneReflectedFaces(rule, SceneValueProvenance.Authored, "Literal reflection fixture.")
        };
    }

    /// <summary>Creates one indexed triangle with distinct authored normals or explicitly inferred flat shading.</summary>
    private static ScenePrimitive Triangle(bool flat = false, SceneSkinInfluences? influences = null,
        SceneMorphTarget[]? morphs = null)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitX, Vector4.One, Vector2.UnitY)
            ],
            OriginalIndices, 0, morphTargets: morphs, skinInfluences: influences,
            normalMode: flat ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
    }

    /// <summary>Builds a reflected placement with five nonzero influences, a complete palette and one animated morph.</summary>
    private static ModelDocument Skinned(SceneReflectedFaceRule rule)
    {
        var influences = new SceneSkinInfluences(5, Enumerable.Range(0, 3).SelectMany(_ => InfluenceIndices),
            Enumerable.Range(0, 3).SelectMany(_ => InfluenceWeights));
        var morph = new SceneMorphTarget("pose", [Vector3.UnitZ, Vector3.Zero, Vector3.UnitX]);
        SceneNode[] nodes =
        [
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(-1, 1, 1)), meshIndex: 0,
                skinIndex: 0),
            new("root joint", Matrix4x4.Identity, [2, 3, 4, 5]),
            new("joint", Matrix4x4.Identity), new("joint", Matrix4x4.Identity),
            new("joint", Matrix4x4.Identity), new("joint", Matrix4x4.Identity)
        ];
        return Document(nodes, [0, 1], rule: rule, primitive: Triangle(influences: influences, morphs: [morph]),
            skins: [new SceneSkin("palette", JointNodeIndices, Enumerable.Repeat(Matrix4x4.Identity, 5), 1)],
            animations: [new SceneAnimation("morph", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
    }
}
