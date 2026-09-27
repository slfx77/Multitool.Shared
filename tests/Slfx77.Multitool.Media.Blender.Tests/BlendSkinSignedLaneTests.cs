// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Admits a signed engine lane only where the source lanes, signed lane included, sum to one within the
/// unchanged Float32 tolerance, lowers it explicitly in the package (the lane written as zero, the positive lanes rescaled)
/// and reports the measured skinned displacement; welded copies whose lanes differ only by one engine residual (at most
/// 3 x 2^-13) moved between two joints take the first copy's lanes, measured the same way. Without a clip the bound is
/// the moved weight, because the rest pose alone measures nothing.</summary>
/// <remarks>The rig (see <see cref="Rig"/>) has a closed-form answer: vertex 0 sits at the origin on three static joints
/// and joint z, which travels to (lever, 0, 0) at t = 2 s; with the X360 nv_ncr_flag's vertex 44 halves on the static
/// joints and the engine lane r = -3 * 2^-13 on z, the source position at t = 2 is (r lever, 0, 0) and the lowered lanes
/// leave the vertex at the origin, so the reported displacement is exactly |r| lever meters (one meter per unit).</remarks>
public sealed class BlendSkinSignedLaneTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;

    /// <summary>A signed engine lane is admitted (no clip dropped), written as zero with the three positive lanes divided
    /// by their binary64 sum, and its row carries the analytic displacement. Control: 100 units away the same lanes measure
    /// exactly 100 times farther and the row is Degraded above the half-millimeter bound, so the bound tracks the geometry.</summary>
    /// <param name="lever">Joint z's travel in units (meters here).</param>
    /// <param name="within">Whether |r| lever is inside the writer's 0.5 mm position bound.</param>
    [Theory]
    [InlineData(1f, true)]
    [InlineData(100f, false)]
    public async Task SignedEngineLaneIsLoweredInThePackageAndItsDisplacementMeasured(float lever, bool within)
    {
        var source = Rig(lever, [0, 1, 2, 3], [W0, W1, W2, Residual]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            BlendReasonCodes.WeightsSignedEngineLane);
        Assert.Equal("m", row.Bounds!.Unit);
        Assert.Equal(BlendFidelityBounds.PositionMaximumMeters, row.Bounds.MaximumError);
        Assert.Equal(-(double)Residual * lever, row.Bounds.ObservedError);
        Assert.Contains("1 of 3 vertices", row.Description, StringComparison.Ordinal);

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var weights = package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights"));
        var joints = package.Ints(BlendTestPackage.Stream(0, 0, "skin.joints"));
        var positive = (double)W0 + W1 + W2;
        Assert.Equal([(float)(W0 / positive), (float)(W1 / positive), (float)(W2 / positive), 0f], weights.Take(4));
        Assert.Equal([0, 1, 2, 3], joints.Take(4));
        Assert.All(weights, static weight => Assert.True(weight >= 0));
        Assert.True(Math.Abs(weights.Take(4).Sum(static weight => (double)weight) - 1) <= 3 * Math.Pow(2, -17));
        Assert.Equal(Residual, source.Meshes[0].Primitives[0].SkinInfluences!.Weights[3]);
        // The weight-sum row reads the written lanes, which sum to one within Float32 rounding (2^-25 per lane).
        var sum = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/weightSum");
        Assert.True(sum.Bounds!.ObservedError <= 3 * Math.Pow(2, -25));
    }

    /// <summary>Control: the stored-lane reading (slot 3 read as 0, the lanes summing to 1.0003662109375) keeps the existing
    /// refusal: the clip is dropped with the unchanged text, no lane is lowered and the stored weights are written as they
    /// are. The tolerance does not widen for it.</summary>
    [Fact]
    public async Task StoredLanesStillRefuse()
    {
        var source = Rig(1, [0, 1, 2, 0], [W0, W1, W2, 0]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(0)), static row => row.FeatureId == "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.Contains(BlendSkinLaneLowering.SumRefusal, clip.Description, StringComparison.Ordinal);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/laneLowering"));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal([W0, W1, W2, 0f], package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")).Take(4));
    }

    /// <summary>The signed-sum guard: a signed lane whose vertex's lanes do not sum to one within the tolerance (half the
    /// engine residual here, so the signed sum misses one by 1.83e-4) is refused with the sum text, not renormalized; a
    /// negative lane on a joint that also carries a positive lane keeps the clamping refusal.</summary>
    /// <param name="sharedJoint">Places the negative lane on joint 0, which also carries W0.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignedLanesOutsideTheEngineFormStillRefuse(bool sharedJoint)
    {
        var source = sharedJoint
            ? Rig(1, [0, 1, 2, 0], [W0, W1, W2, Residual])
            : Rig(1, [0, 1, 2, 3], [W0, W1, W2, Residual / 2]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(0)), static row => row.FeatureId == "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.Contains(sharedJoint ? BlendSkinLaneLowering.LaneRefusal : BlendSkinLaneLowering.SumRefusal, clip.Description,
            StringComparison.Ordinal);
    }

    /// <summary>The separate positive-residual vector (the flag's vertex 35 halves, r = +2^-12 on a joint the vertex does not
    /// otherwise use): four nonnegative lanes summing to exactly one, written unchanged with no lowering row.</summary>
    [Fact]
    public async Task PositiveEngineLaneIsExact()
    {
        float[] lanes = [0.57568359375f, 0.268310546875f, 0.15576171875f, 0.000244140625f];
        Assert.Equal(1.0, (double)lanes[0] + lanes[1] + lanes[2] + lanes[3]);
        var source = Rig(1, [0, 1, 2, 3], lanes);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/laneLowering"));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/weightSum"),
            ModelFidelityOutcome.Exact);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(lanes, package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")).Take(4));
    }

    /// <summary>A seam: vertex 3 is a second copy of vertex 0's point, with the same three weights on the same joints and
    /// the fourth weight t on joint y instead of joint z. Up to 3 x 2^-13, the largest engine residual measured on a seam
    /// (inclusive), the copy takes the first copy's lanes (Blender welds them into one vertex) and the row reports its
    /// displacement, t lever sqrt(2) at t = 2 s, where z and y have moved apart along X and Y: 2^-12 (nv_ncr_flag's
    /// vertex 35 vector) is inside the half-millimeter bound and 3 x 2^-13 just above it, so that row is Degraded, still
    /// written. Controls: a transfer 2^-16 above the threshold, and one of 0.01, keep the welding refusal, so the
    /// threshold is pinned between 3 x 2^-13 and 3 x 2^-13 + 2^-16 (the old one-eight-bit-step threshold, 1/255, would
    /// weld the first control).</summary>
    /// <param name="transfer">The fourth weight t, which the copy places on joint y instead of z.</param>
    /// <param name="welded">Whether t is within the weld threshold.</param>
    [Theory]
    [InlineData(0.000244140625, true)]
    [InlineData(0.0003662109375, true)]
    [InlineData(0.0003814697265625, false)]
    [InlineData(0.01, false)]
    public async Task WeldedCopiesTakeTheFirstCopysLanes(double transfer, bool welded)
    {
        Assert.Equal(3 * Math.Pow(2, -13), BlendSkinLaneLowering.MaximumWeldTransfer);
        var t = (float)transfer;
        float[] lanes = transfer == 0.000244140625
            ? [0.57568359375f, 0.268310546875f, 0.15576171875f, t]
            : [0.5f, (float)(0.5 - transfer), 0, t];
        // Each copy is admitted on its own (its lanes sum to one within the unchanged tolerance), so a refusal below is
        // the welding rule's, not the sum rule's.
        Assert.True(Math.Abs((double)lanes[0] + lanes[1] + lanes[2] + lanes[3] - 1) <= Math.Pow(2, -24));
        var source = Rig(1, [0, 1, 2, 3], lanes, seamJoint: 4);
        using var tree = new BlendTestTree();
        if (!welded)
        {
            Assert.True(transfer > BlendSkinLaneLowering.MaximumWeldTransfer);
            Assert.True(transfer < BlendFidelityBounds.WeightMaximum || transfer == 0.01);
            var error = await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, source));
            Assert.Contains("must agree on ordered skin influences", error.Message, StringComparison.Ordinal);
            return;
        }
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        var displacement = Math.Sqrt(2 * transfer * transfer);
        BlendFidelityRows.Expect(row, displacement <= BlendFidelityBounds.PositionMaximumMeters
            ? ModelFidelityOutcome.Approximated
            : ModelFidelityOutcome.Degraded, BlendReasonCodes.WeightsWeldedLaneChoice);
        Assert.Equal(displacement, row.Bounds!.ObservedError);
        Assert.Contains("1 welded copies", row.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var joints = package.Ints(BlendTestPackage.Stream(0, 0, "skin.joints"));
        var weights = package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights"));
        Assert.Equal(joints.Take(4), joints.Skip(12).Take(4));
        Assert.Equal(weights.Take(4), weights.Skip(12).Take(4));
        Assert.Equal(4, source.Meshes[0].Primitives[0].SkinInfluences!.JointIndices[15]);
    }

    /// <summary>Without a clip the lowering still applies at the emission site (the package carries no negative weight for
    /// the importer to clamp), but the rest pose, the only pose measured, bounds nothing: there r (p_z - p) is zero by
    /// construction whatever r is (0 m here, the bind being the rest pose), and the armature can be posed in Blender. So
    /// the row's bound is the skin weight moved between joints against the writer's weight bound of 1/255: the engine
    /// residual 3 x 2^-13 is Approximated, while an authored signed lane of -0.1 whose lanes still sum to one within the
    /// unchanged tolerance (0.6, 0.5, -0.1) is Degraded, not Approximated at 0 m as a rest-pose bound would state it.</summary>
    /// <param name="authored">Uses the authored -0.1 lane instead of the engine residual.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaticDocumentsAreBoundByTheMovedWeight(bool authored)
    {
        float[] weights = authored ? [0.6f, 0.5f, 0, -0.1f] : [W0, W1, W2, Residual];
        var source = Rig(1, [0, 1, 2, 3], weights, animated: false);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, authored ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            BlendReasonCodes.WeightsSignedEngineLane);
        Assert.Equal("skin weight moved between joints", row.Bounds!.Domain);
        Assert.Equal("1", row.Bounds.Unit);
        Assert.Equal(BlendFidelityBounds.WeightMaximum, row.Bounds.MaximumError);
        // The moved weight is the dropped weight |r| (its joint gains exactly |r|), up to the rescale's rounding: 5.6e-17
        // above it for the engine residual, 2.2e-8 for the authored lane (its source sum is 1 + 2.2e-8).
        var dropped = -(double)weights[3];
        Assert.InRange(row.Bounds.ObservedError!.Value, dropped, dropped + 1e-7);
        Assert.Contains("No clip is written", row.Description, StringComparison.Ordinal);
        Assert.Contains("the displacement is 0 m, within the writer's position bound", row.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.All(package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")), static weight => Assert.True(weight >= 0));
    }

    /// <summary>Builds the rig: joints a, b, c static at the origin, z translating to (lever, 0, 0) and y to (0, lever, 0)
    /// over [0, 2] s, identity inverse binds; a triangle whose vertex 0 carries the given lanes and whose other vertices
    /// are rigid on a, plus (with a seam joint) a fourth vertex copying vertex 0's point with the fourth lane's joint
    /// replaced.</summary>
    /// <param name="lever">The travel of z and y.</param>
    /// <param name="joints">Vertex 0's four joints (0..4 = a, b, c, z, y).</param>
    /// <param name="weights">Vertex 0's four weights.</param>
    /// <param name="seamJoint">When set, adds vertex 3 on vertex 0's point with its fourth lane on this joint.</param>
    /// <param name="animated">Whether the clip is included.</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Rig(float lever, int[] joints, float[] weights, int? seamJoint = null, bool animated = true)
    {
        var vertices = new List<SceneVertex>
        {
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        };
        var laneJoints = new List<int>(joints) { 0, 0, 0, 0, 0, 0, 0, 0 };
        var laneWeights = new List<float>(weights) { 1, 0, 0, 0, 1, 0, 0, 0 };
        int[] indices = [0, 1, 2];
        ScenePointIndices? points = null;
        if (seamJoint is { } seam)
        {
            vertices.Add(vertices[0]);
            laneJoints.AddRange([joints[0], joints[1], joints[2], seam]);
            laneWeights.AddRange(weights);
            indices = [0, 1, 2, 3, 2, 1];
            points = new ScenePointIndices(3, [0, 1, 2, 0]);
        }
        var primitive = new ScenePrimitive("triangle", vertices, indices,
            skinInfluences: new SceneSkinInfluences(4, laneJoints, laneWeights)) { PointIndices = points };
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes =
        [
            new("root", identity, children: [1, 2, 3, 4, 5, 6]),
            new("a", identity), new("b", identity), new("c", identity), new("z", identity), new("y", identity),
            new("mesh", identity, meshIndex: 0, skinIndex: 0)
        ];
        SceneAnimation[] clips = animated
            ?
            [
                new("move", [], transformTracks:
                [
                    new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0]),
                    new SceneTransformTrack(5, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 0, lever, 0])
                ], durationSeconds: 2)
            ]
            : [];
        var skin = new SceneSkin("skin", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.Identity, 5), skeletonRootNodeIndex: 0);
        return new ModelDocument("fixture", "signed engine lanes", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("mesh", [primitive])], animations: clips, skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }
}
