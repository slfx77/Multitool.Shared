// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that positive skin lanes repeating one joint, which glTF forbids, are merged into the joint's first positive
///     slot with its normalized per-joint Float32 rounding reported, while signed lanes and the other invalid weights keep
///     refusing.
/// </summary>
/// <remarks>
///     The fixture vector is the PS3 nvmantis mesh 2, vertex 7: joints 1, 2, 0, 0 with weights 0.8183594, 0.11035156,
///     0.07147217 and the slot-3 residual 2^-24 on the joint slot 2 already uses. Every one of the 61 such vertices in the
///     three gate-2 PS3 samples merges exactly in Float32.
/// </remarks>
public sealed class ModelGltfDuplicateJointTests
{
    private const float Residual = 5.9604645e-08f;
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);
    private static readonly int[] Joints = [1, 2, 0, 0];
    private static readonly float[] Weights = [0.8183594f, 0.11035156f, 0.07147217f, Residual];

    /// <summary>
    ///     The measured PS3 vector merges its residual into slot 2, writes slot 3 as zero with its joint kept, normalizes
    ///     by the unchanged binary64 sum, and reports the normalized contributions' rounding. The sum before normalization
    ///     is exactly representable, but its normalized Float32 contribution is not, so a zero-error claim is rejected.
    /// </summary>
    [Fact]
    public void MeasuredDuplicateResidualRetainsContributionsAndReportsNormalizedRounding()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(Joints, Weights);

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, token);
        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        Assert.True(plan.IsSupported, plan.Limitation);
        Assert.Equal(plan.Fidelity, result.Fidelity);
        double sum = 0;
        foreach (var weight in Weights)
        {
            sum += weight;
        }

        var mergedSlot = (double)Weights[2] + Weights[3];
        Assert.Equal(mergedSlot, (float)mergedSlot);
        double[] normalized = [Weights[0] / sum, Weights[1] / sum, mergedSlot / sum, 0];
        var maximumRounding = normalized.Max(value => Math.Abs((float)value - value));
        var written = result.Primitive.SkinInfluences!;
        for (var vertex = 0; vertex < 3; vertex++)
        {
            var lanes = written.Weights.Skip(vertex * 4).Take(4).ToArray();
            Assert.Equal((float)(Weights[0] / sum), lanes[0]);
            Assert.Equal((float)(Weights[1] / sum), lanes[1]);
            Assert.Equal((float)(mergedSlot / sum), lanes[2]);
            Assert.Equal(0f, lanes[3]);
        }

        Assert.Equal(source.SkinInfluences!.JointIndices, written.JointIndices);
        Assert.Equal(Weights, source.SkinInfluences.Weights.Take(4));
        var merge = Row(result.Fidelity, "geometry/skin-weights-duplicate-joints");
        Assert.Equal(ModelFidelityOutcome.Approximated, merge.Outcome);
        Assert.Equal("geometry.skin-weights-duplicate-joints-merged", merge.ReasonCode);
        Assert.True(maximumRounding > 0);
        Assert.Equal(maximumRounding, merge.Bounds!.ObservedError);
        Assert.Equal("normalized merged skin weight rounding", merge.Bounds.Domain);
        Assert.Contains("3 of 3 vertices", merge.Description, StringComparison.Ordinal);
        var normalization = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Approximated, normalization.Outcome);
        Assert.Contains("geometry/skin-weights-duplicate-joints", normalization.Description, StringComparison.Ordinal);
        AssertGltfJointUniqueness(written);
    }

    /// <summary>
    ///     Finite source lanes may sum beyond Float32 before normalization. The actual serialized weights retain each
    ///     joint's normalized contribution: one for a single joint, or rounded two-thirds and one-third for two joints.
    ///     The report measures that written rounding without requiring the unwritten merged sum to fit Float32.
    /// </summary>
    /// <param name="distinctContribution">Whether a second joint also receives one maximum finite source weight.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FiniteMergedOverflowNormalizesAndSerializesWithFiniteEvidence(bool distinctContribution)
    {
        var token = TestContext.Current.CancellationToken;
        float[] original = [float.MaxValue, float.MaxValue, distinctContribution ? float.MaxValue : 0];
        var source = Primitive([0, 0, 1], original);
        var expectedFirst = distinctContribution ? 2d / 3 : 1d;
        var expectedSecond = distinctContribution ? 1d / 3 : 0d;
        var expectedWeights = new Vector4((float)expectedFirst, 0, (float)expectedSecond, 0);
        var expectedError = Math.Max(Math.Abs(expectedWeights.X - expectedFirst),
            Math.Abs(expectedWeights.Z - expectedSecond));

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, token);
        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        Assert.True(plan.IsSupported, plan.Limitation);
        Assert.Equal(plan.Fidelity, result.Fidelity);
        var written = result.Primitive.SkinInfluences!;
        Assert.Equal(source.SkinInfluences!.JointIndices, written.JointIndices);
        Assert.Equal(Enumerable.Range(0, 3).SelectMany(_ => original), source.SkinInfluences.Weights);
        var merge = Row(result.Fidelity, "geometry/skin-weights-duplicate-joints");
        Assert.Equal(distinctContribution ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
            merge.Outcome);
        Assert.Equal(expectedError, merge.Bounds!.ObservedError);
        Assert.Equal("normalized merged skin weight rounding", merge.Bounds.Domain);
        Assert.True(merge.Bounds.IsWithinLimit);
        var normalization = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Degraded, normalization.Outcome);
        Assert.Equal(original.Sum(weight => (double)weight) - 1, normalization.Bounds!.ObservedError);
        Assert.All(result.Fidelity.Where(row => row.Bounds?.ObservedError is not null),
            row => Assert.True(double.IsFinite(row.Bounds!.ObservedError!.Value)));

        var output = RoundTrip(result.Primitive);
        Assert.Equal(3, output.GetVertexAccessor("WEIGHTS_0").Count);
        Assert.All(output.GetVertexAccessor("WEIGHTS_0").AsVector4Array(),
            weights => Assert.Equal(expectedWeights, weights));
        Assert.All(output.GetVertexAccessor("JOINTS_0").AsVector4Array(),
            joints => Assert.Equal(new Vector4(0, 0, 1, 0), joints));
        AssertGltfJointUniqueness(written);
    }

    /// <summary>
    ///     A merged sum Float32 cannot represent is rounded to nearest, reported as Approximated with the measured
    ///     rounding, and left unnormalized when the vertex already sums to one. Control: a writer claiming an exact merge
    ///     here fails, because 0.5 + 2^-25 lies halfway between two Float32 values.
    /// </summary>
    [Fact]
    public void UnrepresentableMergeIsApproximatedWithItsRounding()
    {
        var token = TestContext.Current.CancellationToken;
        var half = 0.5f - MathF.ScaleB(1, -25);
        var residual = MathF.ScaleB(1, -24);
        var source = Primitive([0, 0, 1], [half, residual, half]);

        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        var lanes = result.Primitive.SkinInfluences!.Weights.Take(3).ToArray();
        Assert.Equal(0.5f, lanes[0]);
        Assert.Equal(0f, lanes[1]);
        Assert.Equal(half, lanes[2]);
        var merge = Row(result.Fidelity, "geometry/skin-weights-duplicate-joints");
        Assert.Equal(ModelFidelityOutcome.Approximated, merge.Outcome);
        Assert.Equal(Math.ScaleB(1, -25), merge.Bounds!.ObservedError);
        Assert.True(merge.Bounds.IsWithinLimit);
        var normalization = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Exact, normalization.Outcome);
        Assert.Equal("geometry.skin-weights-preserved", normalization.ReasonCode);
    }

    /// <summary>
    ///     Neighboring invalid weights keep refusing: a duplicate beside a signed lane, a negative weight on a positive
    ///     joint, a zero sum, a nonfinite weight and a positive merged contribution that underflows after normalization.
    ///     Classify itself still rejects
    ///     a duplicate, so the hierarchy
    ///     certification and the Granny 2 static lowering, which do not merge, keep refusing it.
    /// </summary>
    /// <param name="caseId">The independent neighboring input.</param>
    [Theory]
    [InlineData("duplicate-and-signed")]
    [InlineData("negative-on-positive-joint")]
    [InlineData("zero-sum")]
    [InlineData("nonfinite")]
    [InlineData("normalized-underflow")]
    public void NeighboringInvalidWeightsStillRefuse(string caseId)
    {
        var token = TestContext.Current.CancellationToken;
        var (joints, weights) = caseId switch
        {
            "duplicate-and-signed" => (new[] { 0, 0, 1 }, new[] { .5f, .75f, -.25f }),
            "negative-on-positive-joint" => (new[] { 0, 0, 1 }, new[] { 1.25f, -.25f, 0f }),
            "zero-sum" => (new[] { 0, 0, 1 }, new[] { 0f, 0f, 0f }),
            "nonfinite" => (new[] { 0, 0, 1 }, new[] { .5f, float.NaN, .5f }),
            "normalized-underflow" => (new[] { 0, 0, 1 }, new[] { float.Epsilon, float.Epsilon, float.MaxValue }),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
        var source = Primitive(joints, weights);

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, token);

        Assert.False(plan.IsSupported);
        Assert.Equal("geometry.skin-weights-unsupported", Row(plan.Fidelity, "geometry/skin-weights").ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "geometry/skin-weights-duplicate-joints");
        Assert.Throws<InvalidDataException>(() => ModelGltfGeometry.Apply(source, Target, 1, token));
        var canMerge = ModelGltfSignedLanes.TryMergeDuplicateJoints(source.SkinInfluences!, 0, new double[3],
            out var rounding);
        if (caseId == "normalized-underflow")
        {
            Assert.True(canMerge);
            Assert.Equal(2d * float.Epsilon / float.MaxValue, rounding);
        }
        else
        {
            Assert.False(canMerge);
        }
    }

    /// <summary>
    ///     The merge helper itself: Classify keeps reporting the duplicate as invalid, a vertex without duplicates is not a
    ///     merge, a zero-weight lane on the same joint is not a duplicate, and the merged buffer holds the joint's binary64
    ///     sum in its first positive slot.
    /// </summary>
    [Fact]
    public void MergeHelperOnlyAcceptsPositiveDuplicates()
    {
        var duplicate = new SceneSkinInfluences(4, Joints, Weights);
        var merged = new double[4];

        Assert.False(ModelGltfSignedLanes.Classify(duplicate, 0, []).Valid);
        Assert.True(ModelGltfSignedLanes.TryMergeDuplicateJoints(duplicate, 0, merged, out var rounding));
        Assert.Equal(new[] { Weights[0], Weights[1], (double)Weights[2] + Weights[3], 0 }, merged);
        var sum = Weights.Sum(weight => (double)weight);
        double[] normalized = [Weights[0] / sum, Weights[1] / sum, ((double)Weights[2] + Weights[3]) / sum, 0];
        Assert.Equal(normalized.Max(value => Math.Abs((float)value - value)), rounding);

        var distinct = new SceneSkinInfluences(3, [0, 1, 2], [.5f, .25f, .25f]);
        Assert.False(ModelGltfSignedLanes.TryMergeDuplicateJoints(distinct, 0, new double[3], out _));
        var zeroLane = new SceneSkinInfluences(3, [0, 0, 1], [.5f, 0f, .5f]);
        Assert.True(ModelGltfSignedLanes.Classify(zeroLane, 0, []).Valid);
        Assert.False(ModelGltfSignedLanes.TryMergeDuplicateJoints(zeroLane, 0, new double[3], out _));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfSignedLanes.TryMergeDuplicateJoints(duplicate, 0, new double[3], out _));
    }

    /// <summary>Serializes and reloads a lowered triangle with an explicit two-joint palette and inverse bind matrices.</summary>
    /// <param name="primitive">The normalized output primitive whose original influence slots must survive serialization.</param>
    /// <returns>The GLB primitive decoded by SharpGLTF validation, including its actual joint and weight accessors.</returns>
    private static MeshPrimitive RoundTrip(ScenePrimitive primitive)
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "normalized duplicate weights",
            [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("first joint", Matrix4x4.Identity, [1]),
                new SceneNode("second joint", Matrix4x4.Identity),
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])],
            skins: [new SceneSkin("skin", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity], 0)]);
        var graph = SceneGltfBuilder.BuildForModelWriter(document, GltfExportIntent.Interchange, token);
        var decoded = ModelRoot.ParseGLB(GltfExporter.Encode(graph, token));
        return Assert.Single(Assert.Single(decoded.LogicalMeshes).Primitives);
    }

    /// <summary>Checks the glTF rule that one joint holds at most one nonzero weight per vertex.</summary>
    /// <param name="skin">The written influences.</param>
    private static void AssertGltfJointUniqueness(SceneSkinInfluences skin)
    {
        var stride = skin.InfluencesPerVertex;
        for (var vertex = 0; vertex < skin.Weights.Count / stride; vertex++)
        {
            var used = new HashSet<int>();
            for (var slot = 0; slot < stride; slot++)
            {
                var offset = vertex * stride + slot;
                if (skin.Weights[offset] != 0)
                {
                    Assert.True(used.Add(skin.JointIndices[offset]));
                }
            }
        }
    }

    /// <summary>Creates a skinned triangle whose three vertices share one influence vector.</summary>
    /// <param name="joints">One vertex's joint lanes.</param>
    /// <param name="weights">One vertex's weight lanes.</param>
    /// <returns>A source primitive with unit normals and no other conversion.</returns>
    private static ScenePrimitive Primitive(int[] joints, float[] weights)
    {
        var skin = new SceneSkinInfluences(joints.Length, Enumerable.Range(0, 3).SelectMany(_ => joints),
            Enumerable.Range(0, 3).SelectMany(_ => weights));
        return new ScenePrimitive("skinned",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], skinInfluences: skin);
    }

    /// <summary>Selects one primitive feature row, failing on omission or duplication.</summary>
    /// <param name="rows">The planned or applied rows.</param>
    /// <param name="feature">The exact feature identifier.</param>
    /// <returns>The unique row.</returns>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.Target == Target && row.FeatureId == feature);
    }
}
