// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks repaired zero normals through actual primitive lowering, writer planning and serialized GLB readback.</summary>
public sealed class ModelGlbZeroNormalTests : IDisposable
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-model-glb-zero-normal-").FullName;

    /// <summary>Deletes only this test's uniquely created directory after checking its resolved temporary-root boundary.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-glb-zero-normal-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>
    ///     Unused zero-normal slots stay in the vertex domain with disclosed format-only values, without borrowing
    ///     coincident normals.
    /// </summary>
    /// <param name="reconstructReferenced">Whether a drawn corner also needs genuine incident-area reconstruction.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnusedZeroNormalsPreserveEveryVertexSlotAndPublishExplicitPlaceholders(bool reconstructReferenced)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, reconstructReferenced ? Vector3.Zero : Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY),
            new(Vector3.Zero, new Vector3(-0f, 0, -0f), Vector4.One, new Vector2(4, 7))
        ];
        Vector3[] deltas = [Vector3.Zero, Vector3.UnitX, Vector3.Zero, Vector3.UnitZ];
        var morph = new SceneMorphTarget("normal offsets", Enumerable.Repeat(Vector3.Zero, 4), deltas);
        var source = new ScenePrimitive("unused duplicate", vertices, [0, 1, 2], 0, morphTargets: [morph]);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        var applied = ModelGltfPrimitives.Apply(source, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(Document(source));

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        var row = NormalRow(result.Fidelity.Rows);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(
            reconstructReferenced ? "geometry.zero-normals-reconstructed" : "geometry.unreferenced-normals-filled",
            row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Equal(NormalRow(plan.Fidelity.Rows), row);
        var placeholder = Assert.Single(result.Fidelity.Rows,
            item => item.FeatureId == "geometry/unreferenced-normal-slots");
        Assert.Equal(ModelFidelityOutcome.Degraded, placeholder.Outcome);
        Assert.Equal("geometry.unreferenced-normal-placeholders", placeholder.ReasonCode);
        Assert.Contains("Exactly 1 zero-normal", placeholder.Description, StringComparison.Ordinal);
        Assert.Null(placeholder.Bounds);
        Assert.Equal(Assert.Single(plan.Fidelity.Rows, item => item.FeatureId == placeholder.FeatureId), placeholder);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(4, output.GetVertexAccessor("POSITION").Count);
        Assert.Equal(vertices.Select(vertex => vertex.Position), output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        Vector3[] normals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitY];
        Assert.Equal(normals, output.GetVertexAccessor("NORMAL").AsVector3Array());
        uint[] indices = [0, 1, 2];
        Assert.Equal(indices, output.GetIndices());
        Assert.Equal(deltas, output.GetMorphTargetAccessors(0)["NORMAL"].AsVector3Array());
        Assert.Same(morph, applied.Primitive.MorphTargets[0]);
        Assert.Equal(vertices, source.Vertices);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(source.Vertices[3].Normal.X));
        // The native policy still refuses this same input rather than inheriting the interchange exception.
        var nativeVertices = vertices.ToArray();
        Assert.Throws<InvalidDataException>(() =>
            SceneVertexNormals.NormalizeAndRepair(nativeVertices, [0, 1, 2], token));
        Assert.Equal(vertices, nativeVertices);
    }

    /// <summary>
    ///     Missing directions are reconstructed while authored unit normals, source bits and normal morph deltas remain
    ///     intact.
    /// </summary>
    [Fact]
    public async Task MixedZeroAndUnitNormalsPublishDegradedEvidenceWithoutAnInventedDirectionBound()
    {
        var primitive = MixedPrimitive(withMorph: true);
        var originalVertices = primitive.Vertices.ToArray();
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(primitive, Target, 1, token);
        var applied = ModelGltfPrimitives.Apply(primitive, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(Document(primitive));

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        var normals = NormalRow(planned.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Degraded, normals.Outcome);
        Assert.Equal("geometry.zero-normals-reconstructed", normals.ReasonCode);
        Assert.Null(normals.Bounds);
        Assert.Equal(normals, NormalRow(plan.Fidelity.Rows));
        Assert.Equal(normals, NormalRow(result.Fidelity.Rows));
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Vector3[] expectedNormals = [Vector3.UnitZ, Vector3.UnitY, Vector3.UnitZ];
        Assert.Equal(expectedNormals, applied.Primitive.Vertices.Select(vertex => vertex.Normal));
        Assert.Equal(expectedNormals, output.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal(primitive.Vertices.Select(vertex => vertex.Position),
            output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(primitive.Vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        uint[] expectedIndices = [0, 1, 2];
        Assert.Equal(expectedIndices, output.GetIndices());
        Assert.Equal(primitive.MorphTargets[0].NormalDeltas,
            output.GetMorphTargetAccessors(0)["NORMAL"].AsVector3Array());
        var morph = Assert.Single(result.Fidelity.Rows, row => row.FeatureId == "geometry/morph-normal-deformation");
        Assert.Equal(ModelFidelityOutcome.Degraded, morph.Outcome);
        Assert.Null(morph.Bounds);
        Assert.Equal(Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == morph.FeatureId), morph);
        Assert.Same(primitive.MorphTargets[0], applied.Primitive.MorphTargets[0]);
        var retained = Assert.Single(graph.Extras["multitoolFidelity"]!["rows"]!.AsArray(),
            row => row!["featureId"]!.GetValue<string>() == "geometry/normals")!;
        Assert.Equal("Degraded", retained["outcome"]!.GetValue<string>());
        Assert.Equal("geometry.zero-normals-reconstructed", retained["reasonCode"]!.GetValue<string>());
        Assert.Null(retained["bounds"]);
        Assert.Equal(originalVertices, primitive.Vertices);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f),
            BitConverter.SingleToInt32Bits(primitive.Vertices[0].Normal.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f),
            BitConverter.SingleToInt32Bits(primitive.Vertices[0].Normal.Z));
    }

    /// <summary>
    ///     Reconstructed directions follow the material's final counterclockwise faces while authored directions stay
    ///     exact.
    /// </summary>
    [Fact]
    public async Task ClockwiseMaterialReversalAlsoReversesOnlyTheReconstructedNormalDirections()
    {
        var primitive = MixedPrimitive(true);
        var originalVertices = primitive.Vertices.ToArray();
        var originalIndices = primitive.Indices.ToArray();
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(primitive, Target, 1, true, token);
        var applied = ModelGltfPrimitives.Apply(primitive, Target, 1, true, token);
        var unreversed = ModelGltfPrimitives.Apply(primitive, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(Document(primitive, true));

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        Assert.Equal(-Vector3.UnitZ, unreversed.Primitive.Vertices[0].Normal);
        Assert.Equal(Vector3.UnitY, unreversed.Primitive.Vertices[1].Normal);
        Vector3[] expectedNormals = [Vector3.UnitZ, Vector3.UnitY, Vector3.UnitZ];
        Assert.Equal(expectedNormals, applied.Primitive.Vertices.Select(vertex => vertex.Normal));
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        uint[] expectedIndices = [0, 1, 2];
        Assert.Equal(expectedIndices, output.GetIndices());
        Assert.Equal(expectedNormals, output.GetVertexAccessor("NORMAL").AsVector3Array());
        var positions = output.GetVertexAccessor("POSITION").AsVector3Array();
        Assert.Equal(Vector3.UnitZ,
            Vector3.Normalize(Vector3.Cross(positions[1] - positions[0], positions[2] - positions[0])));
        Assert.Equal(NormalRow(planned.Fidelity), NormalRow(plan.Fidelity.Rows));
        Assert.Equal(NormalRow(planned.Fidelity), NormalRow(result.Fidelity.Rows));
        var triangles = Assert.Single(result.Fidelity.Rows,
            row => row.Target == Target && row.FeatureId == "geometry/triangles");
        Assert.Equal(ModelFidelityOutcome.Converted, triangles.Outcome);
        Assert.Equal("geometry.clockwise-front-reversed", triangles.ReasonCode);
        Assert.Equal(Assert.Single(plan.Fidelity.Rows,
            row => row.Target == Target && row.FeatureId == "geometry/triangles"), triangles);
        Assert.Equal(originalVertices, primitive.Vertices);
        Assert.Equal(originalIndices, primitive.Indices);
    }

    /// <summary>
    ///     Coincident split vertices use their own indexed incident faces instead of being welded into a common smooth
    ///     direction.
    /// </summary>
    [Fact]
    public async Task CoincidentSplitVerticesRetainSeparateNormalsAndExactVertexOrder()
    {
        Vector3[] positions =
        [
            Vector3.Zero, Vector3.UnitX, Vector3.UnitY,
            Vector3.Zero, Vector3.UnitY, Vector3.UnitZ
        ];
        var vertices = positions.Select((point, index) =>
            new SceneVertex(point, Vector3.Zero, Vector4.One, new Vector2(index, -index))).ToArray();
        var primitive = new ScenePrimitive("split faces", vertices, [0, 1, 2, 3, 4, 5], 0);

        var (plan, result, graph) = await WriteAsync(Document(primitive));

        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Vector3[] expectedNormals =
        [
            Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ,
            Vector3.UnitX, Vector3.UnitX, Vector3.UnitX
        ];
        Assert.Equal(positions, output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(expectedNormals, output.GetVertexAccessor("NORMAL").AsVector3Array());
        uint[] expectedIndices = [0, 1, 2, 3, 4, 5];
        Assert.Equal(expectedIndices, output.GetIndices());
        Assert.Equal(vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        Assert.Equal(NormalRow(plan.Fidelity.Rows), NormalRow(result.Fidelity.Rows));
        Assert.Equal(ModelFidelityOutcome.Degraded, NormalRow(result.Fidelity.Rows).Outcome);
        Assert.Null(NormalRow(result.Fidelity.Rows).Bounds);
        Assert.Equal(vertices, primitive.Vertices);
        Assert.All(primitive.Vertices, vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
    }

    /// <summary>Plans and publishes one real GLB through the registered writer, then parses its actual encoded output.</summary>
    /// <param name="source">A complete immutable scene containing exactly one test primitive.</param>
    /// <returns>The admitted plan, completed evidence and independently reloaded GLB graph.</returns>
    private async Task<(ModelGlbPlan Plan, ModelWriteResult Result, ModelRoot Graph)> WriteAsync(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported);
        var output = Path.Combine(_directory, "reconstructed.glb");

        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);

        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        Assert.Equal([output], Directory.GetFiles(_directory));
        return (plan, result, ModelRoot.Load(output));
    }

    /// <summary>
    ///     Builds zero, authored unit and zero normal slots over one exact triangle without changing any other vertex
    ///     channels.
    /// </summary>
    /// <param name="clockwise">Whether the source triangle uses clockwise index order.</param>
    /// <param name="withMorph">Whether to retain authored normal deltas over the changed base domain.</param>
    /// <returns>A primitive whose reconstructed front points along positive Z after optional winding conversion.</returns>
    private static ScenePrimitive MixedPrimitive(bool clockwise = false, bool withMorph = false)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, new Vector3(-0f, 0, -0f), Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.Zero, Vector4.One, Vector2.UnitY)
        ];
        var morph = new SceneMorphTarget("normal deformation", [Vector3.Zero, Vector3.Zero, Vector3.Zero],
            [Vector3.UnitX, Vector3.Zero, -Vector3.UnitX]);
        return new ScenePrimitive("mixed normals", vertices, clockwise ? [0, 2, 1] : [0, 1, 2], 0,
            morphTargets: withMorph ? [morph] : null);
    }

    /// <summary>Places the exact primitive under authored units and basis with the explicitly requested material front face.</summary>
    /// <param name="primitive">The original source primitive, retained without normal or index changes.</param>
    /// <param name="clockwise">Whether the material explicitly declares clockwise source fronts.</param>
    /// <returns>A fully indexed source scene requiring no external data or image decoding.</returns>
    private static ModelDocument Document(ScenePrimitive primitive, bool clockwise = false)
    {
        return new ModelDocument("fixture", "zero normals", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [
                new SceneMaterial("surface", Vector4.One)
                {
                    RenderState = new SceneRenderState(cull: SceneCullMode.Back,
                        frontFace: clockwise ? SceneFaceWinding.Clockwise : SceneFaceWinding.CounterClockwise)
                }
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Selects the unique source-indexed normal evidence for the fixture's one primitive.</summary>
    /// <param name="rows">The planned or completed fidelity rows.</param>
    /// <returns>The primitive's normal reconstruction or preservation evidence.</returns>
    private static ModelFidelityRow NormalRow(IReadOnlyList<ModelFidelityRow> rows)
    {
        return Assert.Single(rows, row => row.Target == Target && row.FeatureId == "geometry/normals");
    }
}
