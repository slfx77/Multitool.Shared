// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks actual GLB front-face conversion independently of vertex channels and reflected coordinate parents.</summary>
public sealed class ModelGlbWindingTests : IDisposable
{
    private static readonly int[] JointIndices = [0, 1, 2, 3, 4];
    private static readonly float[] JointWeights = [.5f, .25f, .125f, .0625f, .0625f];
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-model-glb-winding-").FullName;

    /// <summary>Deletes only this test's uniquely created directory after checking its resolved temporary-root boundary.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-glb-winding-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>
    ///     Mixed source windings produce equivalent fronts while authored channels, source declarations and transform
    ///     hierarchy survive.
    /// </summary>
    /// <param name="flat">Whether normals derive from output faces instead of authored vertex directions.</param>
    /// <param name="reflected">Whether a separate coordinate parent reflects the source's forward axis.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task WriterConvertsOnlyClockwiseIndicesAndPreservesChannels(bool flat, bool reflected)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(flat, reflected);
        var originals = source.Meshes[0].Primitives;
        var originalIndices = originals.Select(primitive => primitive.Indices.ToArray()).ToArray();
        var originalVertices = originals.Select(primitive => primitive.Vertices.ToArray()).ToArray();
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = registry.Plan(source, environment, options, token);
        Assert.True(Assert.IsType<ModelGlbPlan>(plan).IsSupported);
        var output = Path.Combine(_directory, "mixed.glb");

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        var graph = ModelRoot.Load(output);
        var mesh = Assert.Single(graph.LogicalMeshes);
        Assert.Equal(2, mesh.Primitives.Count);
        for (var index = 0; index < mesh.Primitives.Count; index++)
        {
            var restored = mesh.Primitives[index];
            var original = originals[index];
            Assert.Equal(new uint[] { 0, 1, 2 }, restored.GetIndices());
            Assert.Equal(original.Vertices.Select(vertex => vertex.Position),
                restored.GetVertexAccessor("POSITION").AsVector3Array());
            Assert.Equal(original.Vertices.Select(vertex => vertex.TexCoord),
                restored.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
            Assert.Equal(original.MorphTargets[0].PositionDeltas,
                restored.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
            Assert.Equal(new Vector4(.5f, .25f, .125f, .0625f),
                restored.GetVertexAccessor("WEIGHTS_0").AsVector4Array()[0]);
            Assert.Equal(new Vector4(.0625f, 0, 0, 0), restored.GetVertexAccessor("WEIGHTS_1").AsVector4Array()[0]);
            Assert.Equal(new Vector4(0, 1, 2, 3), restored.GetVertexAccessor("JOINTS_0").AsVector4Array()[0]);
            Assert.Equal(new Vector4(4, 0, 0, 0), restored.GetVertexAccessor("JOINTS_1").AsVector4Array()[0]);
            if (flat)
            {
                Assert.DoesNotContain("NORMAL", restored.VertexAccessors.Keys);
                var positions = restored.GetVertexAccessor("POSITION").AsVector3Array();
                var indices = restored.GetIndices().Select(value => checked((int)value)).ToArray();
                var normal = Vector3.Normalize(Vector3.Cross(positions[indices[1]] - positions[indices[0]],
                    positions[indices[2]] - positions[indices[0]]));
                Assert.Equal(Vector3.UnitZ, normal);
            }
            else
            {
                Assert.Equal(original.Vertices.Select(vertex => vertex.Normal),
                    restored.GetVertexAccessor("NORMAL").AsVector3Array());
                Assert.Equal(original.Tangents!.Values, restored.GetVertexAccessor("TANGENT").AsVector4Array());
                Assert.Equal(original.MorphTargets[0].NormalDeltas,
                    restored.GetMorphTargetAccessors(0)["NORMAL"].AsVector3Array());
                Assert.Equal(original.MorphTargets[0].TangentDeltas,
                    restored.GetMorphTargetAccessors(0)["TANGENT"].AsVector3Array());
            }

            Assert.Equal(originalIndices[index], original.Indices);
            Assert.Equal(originalVertices[index], original.Vertices);
            Assert.Equal(index == 0 ? SceneFaceWinding.Clockwise : SceneFaceWinding.CounterClockwise,
                source.Materials[index].RenderState!.FrontFace);
            Assert.Equal(JointIndices, original.SkinInfluences!.JointIndices.Take(5));
            var expected = index == 0 ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact;
            var target = new SceneElementRef(SceneElementKind.Primitive, 0, index);
            Assert.Equal(expected, Assert.Single(plan.Fidelity.Rows,
                row => row.Target == target && row.FeatureId == "geometry/triangles").Outcome);
            Assert.Equal(expected, Assert.Single(result.Fidelity.Rows,
                row => row.Target == target && row.FeatureId == "geometry/triangles").Outcome);
        }

        // An identity conversion leaves the identity skinned mesh root direct. Every other root keeps its coordinate
        // parent, and a reflecting conversion gives one to both roots.
        var coordinateParents = source.Scenes[0].RootNodeIndices.Count - (reflected ? 0 : 1);
        Assert.Equal(source.Nodes.Count + coordinateParents, graph.LogicalNodes.Count);
        Assert.Equal(Matrix4x4.Identity, graph.LogicalNodes[0].LocalMatrix);
        var meshParent = graph.LogicalNodes[0].VisualParent;
        if (reflected)
        {
            Assert.NotNull(meshParent);
            Assert.Equal(-1f, meshParent.LocalMatrix.GetDeterminant());
        }
        else
        {
            Assert.Null(meshParent);
        }

        var skeletonParent = graph.LogicalNodes[6].VisualParent;
        Assert.NotNull(skeletonParent);
        Assert.Equal(reflected ? -1f : 1f, skeletonParent.LocalMatrix.GetDeterminant());
        Assert.Equal(new Vector3(0, 0, reflected ? -2 : 2),
            Vector3.Transform(new Vector3(0, 0, 2), skeletonParent.LocalMatrix));

        Assert.Equal(reflected ? SceneHandedness.LeftHanded : SceneHandedness.RightHanded,
            source.SourceBasis!.Handedness);
        var retained = graph.Extras["multitoolRenderState"]!.AsArray();
        Assert.Equal("Clockwise", retained[0]!["state"]!["frontFace"]!.GetValue<string>());
        Assert.Equal("CounterClockwise", retained[1]!["state"]!["frontFace"]!.GetValue<string>());
    }

    /// <summary>
    ///     Standalone material application cannot silently remove a front-face requirement without its geometry
    ///     coordinator.
    /// </summary>
    [Fact]
    public void IsolatedMaterialLoweringStillRejectsClockwise()
    {
        var token = TestContext.Current.CancellationToken;
        var plan = ModelGltfMaterials.Plan(Document(false, false), 0, token);
        Assert.False(plan.IsSupported);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfMaterials.Apply(plan, binding => binding, cancellationToken: token));
    }

    /// <summary>
    ///     Independent stencil orientation remains blocking where the writer cannot preserve its projected-face
    ///     restriction.
    /// </summary>
    /// <param name="drawMode">The declared projected winding restriction.</param>
    [Theory]
    [InlineData(SceneStencilDrawMode.Clockwise)]
    [InlineData(SceneStencilDrawMode.CounterClockwise)]
    public async Task ClockwiseStencilRestrictionsRemainUnsupported(SceneStencilDrawMode drawMode)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(false, false, drawMode);
        var writer = new ModelGlbWriter();
        var options = new ModelConvertOptions();
        var environment = await writer.PreflightAsync(options.WriterOptions, token);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, options, token));
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "render-state/stencil-orientation" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(_directory, "blocked.glb")), token));
        Assert.Empty(Directory.GetFiles(_directory));
    }

    /// <summary>Cancellation between triangle triples prevents a partly reversed index sequence from completing.</summary>
    [Fact]
    public void WindingIterationObservesCancellationBetweenTriangles()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var enumerator = ModelGltfWinding.Indices([0, 1, 2, 3, 4, 5], true, cancellation.Token).GetEnumerator();
        Assert.True(enumerator.MoveNext());
        Assert.Equal(0, enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Equal(2, enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Equal(1, enumerator.Current);
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => enumerator.MoveNext());
    }

    /// <summary>
    ///     Creates two equivalent front faces with different winding declarations, five influence slots and a shared
    ///     morph domain.
    /// </summary>
    /// <param name="flat">Whether to omit authored normal/tangent channels from the output fixture.</param>
    /// <param name="reflected">Whether to request a reflected source coordinate parent.</param>
    /// <param name="stencil">Optional independent projected winding on the clockwise material.</param>
    /// <returns>A complete source graph with no external images or fixtures.</returns>
    private static ModelDocument Document(bool flat, bool reflected, SceneStencilDrawMode? stencil = null)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(0, 0, 2), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 0, 2), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(new Vector3(0, 1, 2), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        Vector3[] deltas = [new(0, 0, .125f), new(0, 0, .25f), new(0, 0, .5f)];
        var morph = new SceneMorphTarget("posed", deltas, flat ? null : deltas, flat ? null : deltas);
        var influences = new SceneSkinInfluences(5, Enumerable.Range(0, 3).SelectMany(_ => JointIndices),
            Enumerable.Range(0, 3).SelectMany(_ => JointWeights));
        var tangents = flat ? null : new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3));
        var normalMode = flat ? SceneNormalMode.Flat : SceneNormalMode.Vertex;
        var primitives = new ScenePrimitive[]
        {
            new("cw", vertices, [0, 2, 1], 0, morphTargets: [morph], skinInfluences: influences, tangents: tangents,
                normalMode: normalMode),
            new("ccw", vertices, [0, 1, 2], 1, morphTargets: [morph], skinInfluences: influences, tangents: tangents,
                normalMode: normalMode)
        };
        SceneMaterial[] materials =
        [
            Material("cw", SceneFaceWinding.Clockwise, stencil),
            Material("ccw", SceneFaceWinding.CounterClockwise, null)
        ];
        var nodes = new List<SceneNode> { new("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0) };
        nodes.AddRange(Enumerable.Range(0, 5).Select(index => new SceneNode("joint" + index, Matrix4x4.Identity)
            { Role = SceneNodeRole.Joint }));
        nodes.Add(new SceneNode("skeleton", Matrix4x4.Identity, [1, 2, 3, 4, 5]));
        return new ModelDocument("fixture", "mixed winding", [new SceneDefinition("scene", [0, 6])], nodes,
            [new SceneMesh("mesh", primitives, morphWeights: [.25f])], materials,
            skins: [new SceneSkin("five influences", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.Identity, 5))],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ,
                reflected ? SceneHandedness.LeftHanded : SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>
    ///     Declares the source front face and an explicit depth state to exercise the unchanged source-render-state
    ///     carrier.
    /// </summary>
    private static SceneMaterial Material(string name, SceneFaceWinding frontFace, SceneStencilDrawMode? stencil)
    {
        return new SceneMaterial(name, Vector4.One)
        {
            RenderState = new SceneRenderState(depth: new SceneDepthState(true, true, SceneCompareFunction.LessEqual),
                stencil: stencil is { } mode ? new SceneStencilState(mode) : null,
                cull: SceneCullMode.Back, frontFace: frontFace)
        };
    }
}
