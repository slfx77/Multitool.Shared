// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that positive skin lanes repeating one joint, which glTF forbids, are merged into the joint's first positive
///     slot with the merge and its Float32 rounding reported, while signed lanes and the other invalid weights keep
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
    ///     by the unchanged binary64 sum, and reports a Converted merge with zero rounding. Control: the old writer refused
    ///     this vector as duplicate-positive, so the supported assertion fails there.
    /// </summary>
    [Fact]
    public void MeasuredDuplicateResidualMergesExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive(Joints, Weights);

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, token);
        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        Assert.True(plan.IsSupported, plan.Limitation);
        Assert.Equal(plan.Fidelity, result.Fidelity);
        double sum = 0;
        foreach (var weight in Weights) sum += weight;
        var mergedSlot = (double)Weights[2] + Weights[3];
        Assert.Equal(mergedSlot, (float)mergedSlot);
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
        Assert.Equal(ModelFidelityOutcome.Converted, merge.Outcome);
        Assert.Equal("geometry.skin-weights-duplicate-joints-merged", merge.ReasonCode);
        Assert.Equal(0.0, merge.Bounds!.ObservedError);
        Assert.Contains("3 of 3 vertices", merge.Description, StringComparison.Ordinal);
        var normalization = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Approximated, normalization.Outcome);
        Assert.Contains("geometry/skin-weights-duplicate-joints", normalization.Description, StringComparison.Ordinal);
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
    ///     joint, a zero sum, a nonfinite weight and a merged sum that overflows Float32. Classify itself still rejects
    ///     a duplicate, so the hierarchy
    ///     certification and the Granny 2 static lowering, which do not merge, keep refusing it.
    /// </summary>
    /// <param name="caseId">The independent neighboring input.</param>
    [Theory]
    [InlineData("duplicate-and-signed")]
    [InlineData("negative-on-positive-joint")]
    [InlineData("zero-sum")]
    [InlineData("nonfinite")]
    [InlineData("merge-overflow")]
    public void NeighboringInvalidWeightsStillRefuse(string caseId)
    {
        var token = TestContext.Current.CancellationToken;
        var (joints, weights) = caseId switch
        {
            "duplicate-and-signed" => (new[] { 0, 0, 1 }, new[] { .5f, .75f, -.25f }),
            "negative-on-positive-joint" => (new[] { 0, 0, 1 }, new[] { 1.25f, -.25f, 0f }),
            "zero-sum" => (new[] { 0, 0, 1 }, new[] { 0f, 0f, 0f }),
            "nonfinite" => (new[] { 0, 0, 1 }, new[] { .5f, float.NaN, .5f }),
            "merge-overflow" => (new[] { 0, 0, 1 }, new[] { float.MaxValue, float.MaxValue, 0f }),
            _ => throw new ArgumentOutOfRangeException(nameof(caseId))
        };
        var source = Primitive(joints, weights);

        var plan = ModelGltfGeometry.PlanDetailed(source, Target, 1, token);

        Assert.False(plan.IsSupported);
        Assert.Equal("geometry.skin-weights-unsupported", Row(plan.Fidelity, "geometry/skin-weights").ReasonCode);
        Assert.DoesNotContain(plan.Fidelity, row => row.FeatureId == "geometry/skin-weights-duplicate-joints");
        Assert.Throws<InvalidDataException>(() => ModelGltfGeometry.Apply(source, Target, 1, token));
        Assert.False(ModelGltfSignedLanes.TryMergeDuplicateJoints(source.SkinInfluences!, 0, new double[3], out _));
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
        Assert.Equal(new double[] { Weights[0], Weights[1], (double)Weights[2] + Weights[3], 0 }, merged);
        Assert.Equal(0d, rounding);

        var distinct = new SceneSkinInfluences(3, [0, 1, 2], [.5f, .25f, .25f]);
        Assert.False(ModelGltfSignedLanes.TryMergeDuplicateJoints(distinct, 0, new double[3], out _));
        var zeroLane = new SceneSkinInfluences(3, [0, 0, 1], [.5f, 0f, .5f]);
        Assert.True(ModelGltfSignedLanes.Classify(zeroLane, 0, []).Valid);
        Assert.False(ModelGltfSignedLanes.TryMergeDuplicateJoints(zeroLane, 0, new double[3], out _));
        Assert.Throws<ArgumentException>(() =>
            ModelGltfSignedLanes.TryMergeDuplicateJoints(duplicate, 0, new double[3], out _));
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
                if (skin.Weights[offset] != 0) Assert.True(used.Add(skin.JointIndices[offset]));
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
