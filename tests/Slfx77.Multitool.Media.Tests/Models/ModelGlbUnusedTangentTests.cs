// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks disclosed tangent placeholders in unused vertex slots through actual GLB serialization.</summary>
public sealed class ModelGlbUnusedTangentTests : IDisposable
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-model-glb-unused-tangent-").FullName;

    /// <summary>Removes only this test's unique output directory after validating its absolute temporary-root boundary.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-glb-unused-tangent-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Unused zero directions retain vertex identity and authored handedness without inventing a fidelity bound.</summary>
    /// <param name="handedness">The first placeholder's exact authored orientation sign.</param>
    /// <param name="normalizeReferenced">Whether a referenced tangent also needs measured normalization.</param>
    [Theory]
    [InlineData(1f, false)]
    [InlineData(-1f, false)]
    [InlineData(1f, true)]
    [InlineData(-1f, true)]
    public async Task UnusedSlotsPreserveVertexDomainAndHandedness(float handedness, bool normalizeReferenced)
    {
        var tangents = Tangents(handedness, normalizeReferenced);
        var source = Primitive(tangents);
        var originalVertices = source.Vertices.ToArray();
        var originalBits = TangentBits(source.Tangents!.Values);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        var applied = ModelGltfPrimitives.Apply(source, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(source);

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        AssertPlaceholderEvidence(planned.Fidelity, plan, result, graph);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var exported = output.GetVertexAccessor("TANGENT").AsVector4Array();
        Assert.Equal(applied.Primitive.Tangents!.Values, exported);
        Assert.Equal(5, exported.Count);
        Assert.Equal(new Vector4(1, 0, 0, handedness), exported[3]);
        Assert.Equal(new Vector4(1, 0, 0, -handedness), exported[4]);
        Assert.Equal(tangents[1], exported[1]);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(exported[1].X));
        Assert.Equal(tangents[2], exported[2]);
        if (normalizeReferenced)
        {
            Assert.NotEqual(tangents[0], exported[0]);
            Assert.InRange(new Vector3(exported[0].X, exported[0].Y, exported[0].Z).LengthSquared(), .999999f,
                1.000001f);
            Assert.Equal(handedness, exported[0].W);
            var normalization = Row(planned.Fidelity, "geometry/tangent-normalization");
            Assert.Equal(ModelFidelityOutcome.Approximated, normalization.Outcome);
            Assert.Equal("geometry.tangents-normalized", normalization.ReasonCode);
            Assert.NotNull(normalization.Bounds);
            Assert.Equal("degrees", normalization.Bounds.Unit);
            Assert.True(normalization.Bounds.IsWithinLimit);
            Assert.InRange(normalization.Bounds.ObservedError!.Value, 2.7349e-7, 2.7352e-7);
            Assert.Equal(normalization, Row(plan.Fidelity.Rows, normalization.FeatureId));
            Assert.Equal(normalization, Row(result.Fidelity.Rows, normalization.FeatureId));
        }
        else
        {
            Assert.Equal(tangents[0], exported[0]);
            Assert.DoesNotContain(planned.Fidelity, row => row.FeatureId == "geometry/tangent-normalization");
        }

        // Two coincident positions still occupy separate original slots, with different UVs.
        Assert.Equal(source.Vertices.Select(vertex => vertex.Position),
            output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(source.Vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        Vector3[] expectedNormals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitY];
        Assert.Equal(expectedNormals, output.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal(5, output.GetVertexAccessor("POSITION").Count);
        uint[] expectedIndices = [0, 1, 2];
        Assert.Equal(expectedIndices, output.GetIndices());
        Assert.Equal(originalVertices, source.Vertices);
        Assert.Equal(originalBits, TangentBits(source.Tangents.Values));
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(source.Vertices[4].Normal.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(source.Vertices[4].Normal.Z));
        var normals = Row(result.Fidelity.Rows, "geometry/unreferenced-normal-slots");
        Assert.Equal("geometry.unreferenced-normal-placeholders", normals.ReasonCode);
        Assert.Contains("Exactly 1 zero-normal", normals.Description, StringComparison.Ordinal);
    }

    /// <summary>Replacing only unused base tangents retains every authored morph delta and reports unbounded deformation.</summary>
    [Fact]
    public async Task PlaceholderBaseRetainsMorphDeltasAndPublishesDeformationEvidence()
    {
        Vector3[] positions = [Vector3.Zero, Vector3.Zero, Vector3.Zero, new(3, 4, 5), new(-1, 2, 0)];
        Vector3[] deltas = [new(.125f, -.25f, 0), Vector3.Zero, new(-.125f, .25f, 0), Vector3.UnitZ, -Vector3.UnitX];
        var morph = new SceneMorphTarget("unused tangent deformation", positions, tangentDeltas: deltas);
        var source = Primitive(Tangents(-1, false), morph);
        var originalBits = TangentBits(source.Tangents!.Values);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        var applied = ModelGltfPrimitives.Apply(source, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(source);

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        AssertPlaceholderEvidence(planned.Fidelity, plan, result, graph);
        var deformation = Assert.Single(planned.Fidelity, row => row.FeatureId == "geometry/morph-tangent-deformation");
        Assert.Equal(new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0), deformation.Target);
        Assert.Equal(ModelFidelityOutcome.Degraded, deformation.Outcome);
        Assert.Null(deformation.Bounds);
        Assert.Equal(deformation, Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == deformation.FeatureId));
        Assert.Equal(deformation, Assert.Single(result.Fidelity.Rows, row => row.FeatureId == deformation.FeatureId));
        Assert.Same(morph, applied.Primitive.MorphTargets[0]);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(5, output.GetVertexAccessor("POSITION").Count);
        Assert.Equal(positions, output.GetMorphTargetAccessors(0)["POSITION"].AsVector3Array());
        Assert.Equal(deltas, output.GetMorphTargetAccessors(0)["TANGENT"].AsVector3Array());
        Assert.Equal(positions, source.MorphTargets[0].PositionDeltas);
        Assert.Equal(deltas, source.MorphTargets[0].TangentDeltas);
        Assert.Equal(originalBits, TangentBits(source.Tangents.Values));
        var retained = Assert.Single(graph.Extras["multitoolFidelity"]!["rows"]!.AsArray(),
            row => row!["featureId"]!.GetValue<string>() == deformation.FeatureId)!;
        Assert.Equal("Degraded", retained["outcome"]!.GetValue<string>());
        Assert.Null(retained["bounds"]);
    }

    /// <summary>A referenced zero basis stays unsupported even when an unused vertex has the exact same position.</summary>
    [Fact]
    public void ReferencedZeroTangentCannotBorrowTheUnusedCoincidentSlotPolicy()
    {
        var tangents = Tangents(1, false);
        tangents[0] = new Vector4(-0f, 0, -0f, 1);
        var source = Primitive(tangents);
        Assert.Equal(source.Vertices[0].Position, source.Vertices[3].Position);
        Assert.Contains(0, source.Indices);
        Assert.DoesNotContain(3, source.Indices);

        AssertUnsupported(source);
    }

    /// <summary>Unused slots do not relax finite-direction or exact handedness requirements.</summary>
    /// <param name="x">The unused source tangent's first coordinate.</param>
    /// <param name="y">The unused source tangent's second coordinate.</param>
    /// <param name="z">The unused source tangent's third coordinate.</param>
    /// <param name="w">The unused source tangent's handedness value.</param>
    [Theory]
    [InlineData(0f, 0f, 0f, 0f)]
    [InlineData(0f, 0f, 0f, .999f)]
    [InlineData(0f, 0f, 0f, -.999f)]
    [InlineData(0f, 0f, 0f, float.NaN)]
    [InlineData(0f, 0f, 0f, float.PositiveInfinity)]
    [InlineData(float.NaN, 0f, 0f, 1f)]
    [InlineData(0f, float.PositiveInfinity, 0f, -1f)]
    [InlineData(0f, 0f, float.NegativeInfinity, 1f)]
    public void InvalidUnusedTangentRemainsUnsupported(float x, float y, float z, float w)
    {
        var tangents = Tangents(1, false);
        tangents[3] = new Vector4(x, y, z, w);
        var source = Primitive(tangents);
        Assert.DoesNotContain(3, source.Indices);

        AssertUnsupported(source);
    }

    /// <summary>Checks unsupported admission without permitting failed lowering to mutate any original tangent bits.</summary>
    /// <param name="source">A primitive containing an intentionally invalid tangent basis.</param>
    private static void AssertUnsupported(ScenePrimitive source)
    {
        var originalBits = TangentBits(source.Tangents!.Values);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        Assert.False(planned.IsSupported);
        var row = Row(planned.Fidelity, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("geometry.tangent-basis-unsupported", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Throws<InvalidDataException>(() => ModelGltfPrimitives.Apply(source, Target, 1, token));
        Assert.Equal(originalBits, TangentBits(source.Tangents.Values));
    }

    /// <summary>Compares primitive, writer, completed and serialized evidence for the exact unused-slot count.</summary>
    /// <param name="primitiveRows">Evidence computed without serializing the primitive.</param>
    /// <param name="plan">The writer's admitted source plan.</param>
    /// <param name="result">Evidence returned after the output was written.</param>
    /// <param name="graph">The GLB graph independently parsed from the output file.</param>
    private static void AssertPlaceholderEvidence(IReadOnlyList<ModelFidelityRow> primitiveRows,
        ModelGlbPlan plan, ModelWriteResult result, ModelRoot graph)
    {
        var overall = Row(primitiveRows, "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Degraded, overall.Outcome);
        Assert.Equal("geometry.unreferenced-tangents-filled", overall.ReasonCode);
        Assert.Null(overall.Bounds);
        var placeholders = Row(primitiveRows, "geometry/unreferenced-tangent-slots");
        Assert.Equal(ModelFidelityOutcome.Degraded, placeholders.Outcome);
        Assert.Equal("geometry.unreferenced-tangent-placeholders", placeholders.ReasonCode);
        Assert.Contains("Exactly 2 zero-tangent", placeholders.Description, StringComparison.Ordinal);
        Assert.Null(placeholders.Bounds);
        foreach (var row in new[] { overall, placeholders })
        {
            Assert.Equal(row, Row(plan.Fidelity.Rows, row.FeatureId));
            Assert.Equal(row, Row(result.Fidelity.Rows, row.FeatureId));
            var retained = Assert.Single(graph.Extras["multitoolFidelity"]!["rows"]!.AsArray(),
                item => item!["featureId"]!.GetValue<string>() == row.FeatureId)!;
            Assert.Equal("Degraded", retained["outcome"]!.GetValue<string>());
            Assert.Equal(row.ReasonCode, retained["reasonCode"]!.GetValue<string>());
            Assert.Equal(row.Description, retained["description"]!.GetValue<string>());
            Assert.Null(retained["bounds"]);
        }
    }

    /// <summary>Writes a real GLB using the registered writer and reloads it with normal SharpGLTF validation.</summary>
    /// <param name="primitive">The exact source primitive including all unused and morph slots.</param>
    /// <returns>The admitted plan, completed evidence and reloaded binary output.</returns>
    private async Task<(ModelGlbPlan Plan, ModelWriteResult Result, ModelRoot Graph)> WriteAsync(
        ScenePrimitive primitive)
    {
        var source = new ModelDocument("fixture", "unused tangents", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [new SceneMaterial("surface", Vector4.One)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
        var token = TestContext.Current.CancellationToken;
        var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
        var options = new ModelConvertOptions();
        var environment = await registry.PreflightAsync(options, token);
        var plan = Assert.IsType<ModelGlbPlan>(registry.Plan(source, environment, options, token));
        Assert.True(plan.IsSupported);
        var output = Path.Combine(_directory, "unused-tangents.glb");
        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        Assert.Equal([output], Directory.GetFiles(_directory));
        return (plan, result, ModelRoot.Load(output));
    }

    /// <summary>Builds accepted and unused tangent lanes with both handedness signs and preserved negative zero.</summary>
    /// <param name="handedness">The first authored orientation sign.</param>
    /// <param name="normalizeReferenced">Whether the first direction uses nonunit half-precision coordinates.</param>
    /// <returns>Five original tangent values in the fixture's exact vertex order.</returns>
    private static Vector4[] Tangents(float handedness, bool normalizeReferenced)
    {
        return
        [
            normalizeReferenced
                ? new Vector4((float)(Half).6f, (float)(Half).8f, 0, handedness)
                : new Vector4(1, 0, 0, handedness),
            new Vector4(-0f, 1, 0, -handedness), new Vector4(1, 0, 0, handedness),
            new Vector4(-0f, 0, -0f, handedness), new Vector4(0, -0f, 0, -handedness)
        ];
    }

    /// <summary>Retains unused coincident vertices, distinct UVs and an unused zero normal beside the tangent data.</summary>
    /// <param name="tangents">The five source tangent values.</param>
    /// <param name="morph">Optional authored deformation over the complete source vertex domain.</param>
    /// <returns>A single drawn triangle with two unused vertices that must not be pruned or welded.</returns>
    private static ScenePrimitive Primitive(Vector4[] tangents, SceneMorphTarget? morph = null)
    {
        return new ScenePrimitive("unused tangent slots", [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY),
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(4, 7)),
                new SceneVertex(Vector3.UnitX, new Vector3(-0f, 0, -0f), Vector4.One, new Vector2(8, 9))
            ],
            [0, 1, 2], 0, morphTargets: morph is null ? null : [morph],
            tangents: new SceneTangents(tangents));
    }

    /// <summary>Selects evidence for the original primitive rather than a similarly named row on another source element.</summary>
    /// <param name="rows">The planned or completed evidence.</param>
    /// <param name="feature">The stable feature identifier being checked.</param>
    /// <returns>The unique evidence row for the fixture primitive and requested feature.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.Target == Target && row.FeatureId == feature);
    }

    /// <summary>Captures exact floating-point storage so equality cannot hide changed negative zero or NaN payloads.</summary>
    /// <param name="values">The complete tangent stream in vertex order.</param>
    /// <returns>Four integer bit patterns per source tangent.</returns>
    private static int[] TangentBits(IReadOnlyList<Vector4> values)
    {
        return values.SelectMany(value => new[]
        {
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z), BitConverter.SingleToInt32Bits(value.W)
        }).ToArray();
    }
}
