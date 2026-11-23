// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks tangent normalization against the actual GLB bytes, original source and published fidelity.</summary>
public sealed class ModelGlbTangentTests : IDisposable
{
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private readonly string _directory = Directory.CreateTempSubdirectory("mt-model-glb-tangent-").FullName;

    /// <summary>Removes only this test's unique directory after validating its temporary-root boundary.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var root = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-model-glb-tangent-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to remove a directory outside this test's ownership.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Half-precision directions export with a measured angular bound and unchanged handedness and vertex identity.</summary>
    /// <param name="handedness">Either exact authored orientation sign.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public async Task HalfPrecisionDirectionsNormalizeWithoutChangingOtherChannels(float handedness)
    {
        var halfDirection = new Vector4((float)(Half).6f, (float)(Half).8f, 0, handedness);
        Assert.True(MathF.Abs(new Vector3(halfDirection.X, halfDirection.Y, halfDirection.Z).LengthSquared() - 1) >
                    .0001f);
        Vector4[] tangents = [halfDirection, new(-0f, 1, 0, -handedness), new(1, 0, 0, handedness)];
        var source = Primitive(tangents);
        var token = TestContext.Current.CancellationToken;
        var planned = ModelGltfPrimitives.PlanDetailed(source, Target, 1, token);
        var applied = ModelGltfPrimitives.Apply(source, Target, 1, token);

        var (plan, result, graph) = await WriteAsync(source);

        Assert.True(planned.IsSupported);
        Assert.Equal(planned.Fidelity, applied.Fidelity);
        var row = TangentRow(result.Fidelity.Rows);
        Assert.Equal(TangentRow(planned.Fidelity), row);
        Assert.Equal(TangentRow(plan.Fidelity.Rows), row);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("geometry.tangents-normalized", row.ReasonCode);
        Assert.NotNull(row.Bounds);
        Assert.Equal("degrees", row.Bounds.Unit);
        Assert.True(row.Bounds.IsWithinLimit);
        // Exact binary16 inputs and rounded float32 output give 2.735010795e-7 degrees;
        // normalized-dot acos incorrectly rounds this nonzero direction change to zero.
        Assert.InRange(row.Bounds.ObservedError!.Value, 2.7349e-7, 2.7352e-7);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var exported = output.GetVertexAccessor("TANGENT").AsVector4Array();
        Assert.Equal(applied.Primitive.Tangents!.Values, exported);
        for (var index = 0; index < exported.Count; index++)
        {
            var value = exported[index];
            Assert.InRange(new Vector3(value.X, value.Y, value.Z).LengthSquared(), .999999f, 1.000001f);
            Assert.Equal(tangents[index].W, value.W);
        }

        Assert.True(exported[0].X > 0 && exported[0].Y > 0);
        Assert.Equal(0f, exported[0].Z);
        Assert.Equal(tangents[1], exported[1]);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(exported[1].X));
        Assert.Equal(tangents[2], exported[2]);
        Assert.Equal(source.Vertices.Select(vertex => vertex.Position),
            output.GetVertexAccessor("POSITION").AsVector3Array());
        Assert.Equal(source.Vertices.Select(vertex => vertex.Normal),
            output.GetVertexAccessor("NORMAL").AsVector3Array());
        Assert.Equal(source.Vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        uint[] indices = [0, 1, 2];
        Assert.Equal(indices, output.GetIndices());
        Assert.Equal(tangents, source.Tangents!.Values);
        var retained = Assert.Single(graph.Extras["multitoolFidelity"]!["rows"]!.AsArray(),
            item => item!["featureId"]!.GetValue<string>() == "geometry/tangents")!;
        Assert.Equal("Approximated", retained["outcome"]!.GetValue<string>());
        Assert.Equal(row.ReasonCode, retained["reasonCode"]!.GetValue<string>());
        Assert.NotNull(retained["bounds"]);
    }

    /// <summary>Changing the base retains authored morph deltas while making their unbounded weighted deformation explicit.</summary>
    [Fact]
    public async Task NormalizedBaseRetainsMorphDeltasWithSeparateDeformationEvidence()
    {
        var tangent = new Vector4((float)(Half).6f, (float)(Half).8f, 0, -1);
        Vector3[] deltas = [new(.125f, -.25f, 0), Vector3.Zero, new(-.125f, .25f, 0)];
        var morph = new SceneMorphTarget("tangent motion", [Vector3.Zero, Vector3.Zero, Vector3.Zero],
            tangentDeltas: deltas);
        var source = Primitive([tangent, tangent, tangent], morph);
        var applied = ModelGltfPrimitives.Apply(source, Target, 1, TestContext.Current.CancellationToken);

        var (plan, result, graph) = await WriteAsync(source);

        Assert.Same(morph, applied.Primitive.MorphTargets[0]);
        var row = Assert.Single(result.Fidelity.Rows, item => item.FeatureId == "geometry/morph-tangent-deformation");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Null(row.Bounds);
        Assert.Equal(Assert.Single(plan.Fidelity.Rows, item => item.FeatureId == row.FeatureId), row);
        Assert.Equal(new SceneElementRef(SceneElementKind.MorphTarget, 0, 0, 0), row.Target);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(deltas, output.GetMorphTargetAccessors(0)["TANGENT"].AsVector3Array());
        Assert.Equal(deltas, source.MorphTargets[0].TangentDeltas);
        Assert.All(source.Tangents!.Values, value => Assert.Equal(tangent, value));
    }

    /// <summary>
    ///     The existing strict tolerance remains byte-preserving instead of introducing changes to previously admitted
    ///     tangents.
    /// </summary>
    [Fact]
    public async Task PreviouslyAcceptedDirectionsRemainExact()
    {
        Vector4[] tangents = [new(1.00001f, 0, 0, 1), new(-0f, 1, 0, -1), new(1, 0, 0, 1)];
        var source = Primitive(tangents);

        var (plan, result, graph) = await WriteAsync(source);

        var row = TangentRow(result.Fidelity.Rows);
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
        Assert.Equal("geometry.tangents-preserved", row.ReasonCode);
        Assert.Null(row.Bounds);
        Assert.Equal(TangentRow(plan.Fidelity.Rows), row);
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        Assert.Equal(tangents, output.GetVertexAccessor("TANGENT").AsVector4Array());
        Assert.Equal(tangents, source.Tangents!.Values);
    }

    /// <summary>Writes through the real registry and reparses the resulting strict GLB with SharpGLTF validation enabled.</summary>
    /// <param name="primitive">The complete source primitive with parallel tangent and optional morph streams.</param>
    /// <returns>The planned and completed fidelity plus the actual encoded output graph.</returns>
    private async Task<(ModelGlbPlan Plan, ModelWriteResult Result, ModelRoot Graph)> WriteAsync(
        ScenePrimitive primitive)
    {
        var source = new ModelDocument("fixture", "tangents", [new SceneDefinition("scene", [0])],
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
        var output = Path.Combine(_directory, "tangents.glb");
        var result = await registry.WriteAsync(new ModelWriteRequest(plan, output), token);
        Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
        Assert.Equal(0, result.Fidelity.PendingCount);
        Assert.Equal(plan.Fidelity.Rows.Count, result.Fidelity.Rows.Count);
        Assert.Equal([output], Directory.GetFiles(_directory));
        return (plan, result, ModelRoot.Load(output));
    }

    /// <summary>Retains one triangle's exact vertex order, UVs and normals independently of the authored tangent stream.</summary>
    /// <param name="tangents">Three original tangent values, copied by the owning tangent contract.</param>
    /// <param name="morph">An optional original tangent morph, retained without modification.</param>
    /// <returns>A primitive requiring no image or material preparation.</returns>
    private static ScenePrimitive Primitive(Vector4[] tangents, SceneMorphTarget? morph = null)
    {
        return new ScenePrimitive("triangle", [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            morphTargets: morph is null ? null : [morph], tangents: new SceneTangents(tangents));
    }

    /// <summary>Selects the one source-indexed tangent row independently of any other geometry evidence.</summary>
    private static ModelFidelityRow TangentRow(IReadOnlyList<ModelFidelityRow> rows)
    {
        return Assert.Single(rows, row => row.Target == Target && row.FeatureId == "geometry/tangents");
    }
}
