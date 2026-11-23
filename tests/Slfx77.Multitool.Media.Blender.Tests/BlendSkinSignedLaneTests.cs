// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Admits a signed engine lane only where the source lanes, signed lane included, sum to one within the
///     unchanged Float32 tolerance, lowers it explicitly in the package (the lane written as zero, the positive lanes
///     rescaled)
///     and reports the measured skinned displacement against a scale-relative allowance of 2^-11 of the model's rest
///     extent;
///     welded copies whose lanes differ only by one engine residual (at most 3 x 2^-13) moved between two joints take the
///     first copy's lanes, measured the same way. Without a clip the bound is the moved weight, because the rest pose
///     alone
///     measures nothing.
/// </summary>
/// <remarks>
///     The rig (see <see cref="Rig" />) has a closed-form answer: vertex 0 sits at the origin on three static joints
///     and joint z, which travels to (lever, 0, 0) at t = 2 s; with the X360 nv_ncr_flag's vertex 44 halves on the static
///     joints and the engine lane r = -3 * 2^-13 on z, the source position at t = 2 is (r lever, 0, 0) and the lowered
///     lanes
///     leave the vertex at the origin, so the reported displacement is exactly |r| lever meters (one meter per unit).
/// </remarks>
public sealed class BlendSkinSignedLaneTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;
    private static readonly int[] RigChildren = [1, 2, 3, 4, 5, 6];
    private static readonly int[] RigChildrenWithFrame = [1, 2, 3, 4, 5, 6, 7];

    /// <summary>
    ///     A signed engine lane is admitted (no clip dropped), written as zero with the three positive lanes divided
    ///     by their binary64 sum, and its row carries the analytic displacement against 2^-11 of the model's rest extent (the
    ///     triangle's diagonal sqrt(2) m, so 6.9e-4 m). Control: 100 units away the same lanes measure exactly 100 times
    ///     farther and the row is Degraded above the allowance, so the bound tracks the geometry.
    /// </summary>
    /// <param name="lever">Joint z's travel in units (meters here).</param>
    /// <param name="within">Whether |r| lever is inside 2^-11 sqrt(2) m.</param>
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
        Assert.Equal(Math.Sqrt(2) / 2048, row.Bounds.MaximumError);
        Assert.Equal(-(double)Residual * lever, row.Bounds.ObservedError);
        Assert.Contains("1 of 3 vertices", row.Description, StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"of the model's rest extent of {Math.Sqrt(2):R} m"),
            row.Description,
            StringComparison.Ordinal);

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

    /// <summary>
    ///     The owner's scale-relative allowance (2026-09-27): the displacement row is Approximated within 2^-11 of the
    ///     model's rest extent and Degraded above it, instead of within an absolute half millimeter. The triangle is scaled by
    ///     <paramref name="size" />, and with <paramref name="frame" /> a rigid triangle of that size is placed beside it, so
    ///     the
    ///     model's extent is sqrt(2) times the larger of the two. At lever 2 the displacement is |r| 2 = 7.32e-4 m, above
    ///     0.5 mm: on a model of extent 4 sqrt(2) (allowance 2.76e-3 m) it is Approximated. Controls: the same displacement on
    ///     a model of extent sqrt(2) / 4 (allowance 1.73e-4 m) is Degraded; at lever 1 the displacement, 3.66e-4 m, is under
    ///     0.5 mm yet Degraded on that small model, so the rule is relative, not the looser of the two; and the small skinned
    ///     triangle beside the large rigid one is Approximated, because the allowance follows the model's extent, not the
    ///     primitive's own (sqrt(2) / 4, which the text also states).
    /// </summary>
    /// <param name="size">The skinned triangle's leg length in meters.</param>
    /// <param name="lever">Joint z's travel in meters.</param>
    /// <param name="frame">The rigid triangle's leg length, or 0 for none.</param>
    /// <param name="within">Whether |r| lever is within 2^-11 of the model's rest extent.</param>
    [Theory]
    [InlineData(4f, 2f, 0f, true)]
    [InlineData(0.25f, 2f, 0f, false)]
    [InlineData(0.25f, 1f, 0f, false)]
    [InlineData(0.25f, 2f, 4f, true)]
    public async Task TheAllowanceIsRelativeToTheModelsRestExtent(float size, float lever, float frame, bool within)
    {
        var source = Rig(lever, [0, 1, 2, 3], [W0, W1, W2, Residual], size: size, frame: frame);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            BlendReasonCodes.WeightsSignedEngineLane);
        var leg = (double)Math.Max(size, frame);
        var model = Math.Sqrt(2 * leg * leg);
        var displacement = -(double)Residual * lever;
        Assert.Equal("skinned vertex displacement", row.Bounds!.Domain);
        Assert.Equal(model / 2048, row.Bounds.MaximumError);
        Assert.Equal(displacement, row.Bounds.ObservedError);
        Assert.Equal(within, displacement <= model / 2048);
        // The absolute half millimeter would decide every row but the second the other way.
        Assert.Equal(lever == 2, displacement > BlendFidelityBounds.PositionMaximumMeters);
        Assert.Contains(FormattableString.Invariant($"of the model's rest extent of {model:R} m"), row.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            FormattableString.Invariant(
                $"the primitive's own skinned rest extent is {Math.Sqrt(2.0 * size * size):R} m"),
            row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The allowance and the displacement are both in output meters, so the root scale (source meters per unit
    ///     times the output scale) multiplies both and never changes the outcome: the lever-1 displacement stays Approximated
    ///     and the lever-100 one Degraded, as at a root scale of 1. The allowance is 2^-11 of sqrt(2) times the root scale.
    ///     Controls: an allowance taken from the extent in source units would Degrade the first case at output scale 2
    ///     (7.32e-4 m against 6.91e-4) and Approximate the third at the X360 conversion's 0.0142875 m per unit (5.23e-4 m
    ///     against 6.91e-4, where the true allowance is 9.87e-6 m).
    /// </summary>
    /// <param name="lever">Joint z's travel in units.</param>
    /// <param name="metersPerUnit">The document's meters per unit.</param>
    /// <param name="scale">The conversion's output scale.</param>
    /// <param name="within">Whether the row is Approximated, at this root scale and at a root scale of 1.</param>
    [Theory]
    [InlineData(1f, 1.0, 2.0, true)]
    [InlineData(1f, 0.5, 1.0, true)]
    [InlineData(100f, 0.0142875, 1.0, false)]
    public async Task TheAllowanceScalesWithTheRootScale(float lever, double metersPerUnit, double scale, bool within)
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree,
            Rig(lever, [0, 1, 2, 3], [W0, W1, W2, Residual], metersPerUnit: metersPerUnit),
            BlendTestWriter.Options(scale));
        var unit = await BlendTestWriter.PlanAsync(tree, Rig(lever, [0, 1, 2, 3], [W0, W1, W2, Residual]));
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        var expected = within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded;
        BlendFidelityRows.Expect(row, expected, BlendReasonCodes.WeightsSignedEngineLane);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(unit, BlendFidelityRows.Primitive(), "skin/laneLowering"),
            expected,
            BlendReasonCodes.WeightsSignedEngineLane);
        var rootScale = metersPerUnit * scale;
        Assert.NotEqual(1.0, rootScale);
        Assert.Equal(Math.Sqrt(2) * rootScale / 2048, row.Bounds!.MaximumError);
        Assert.Equal(-(double)Residual * lever * rootScale, row.Bounds.ObservedError);
        Assert.Contains(FormattableString.Invariant($"of the model's rest extent of {Math.Sqrt(2) * rootScale:R} m"),
            row.Description,
            StringComparison.Ordinal);
        Assert.Contains(
            FormattableString.Invariant($"the primitive's own skinned rest extent is {Math.Sqrt(2) * rootScale:R} m"),
            row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The model's rest extent covers only what the package shows: the importer creates every node, whatever
    ///     scene lists it, and hides the layer collections the selection does not show. A 1 m skinned triangle beside a 4 m
    ///     rigid one displaced by |r| 2 = 7.32e-4 m is Approximated when the rigid triangle is shown (allowance
    ///     sqrt(32) / 2048 = 2.76e-3 m) and Degraded when it is not (allowance sqrt(2) / 2048 = 6.91e-4 m, the displacement
    ///     0.994 px of a 1,920 px frame). Hidden: the rigid triangle in a default-off layer, and on a NoDraw node (which the
    ///     importer hides whenever node visibility is animated, so it is left out on the conservative side). Shown: in a
    ///     default-on layer; in a default-off layer that an Explicit selection names; and as the root of a second scene, which
    ///     the importer still creates.
    /// </summary>
    /// <param name="role">The rigid triangle's node role.</param>
    /// <param name="layerOn">The default choice of the layer set holding the rigid triangle's node, or null for none.</param>
    /// <param name="ownScene">Whether the rigid triangle's node is the root of a second scene.</param>
    /// <param name="explicitSelection">Whether the conversion explicitly selects the rigid triangle's layer.</param>
    /// <param name="shown">Whether the package shows the rigid triangle, and so the row is Approximated.</param>
    [Theory]
    [InlineData(SceneNodeRole.Transform, false, false, false, false)]
    [InlineData(SceneNodeRole.NoDraw, null, false, false, false)]
    [InlineData(SceneNodeRole.Transform, true, false, false, true)]
    [InlineData(SceneNodeRole.Transform, false, false, true, true)]
    [InlineData(SceneNodeRole.Transform, null, true, false, true)]
    public async Task TheModelExtentCoversWhatThePackageShows(SceneNodeRole role, bool? layerOn, bool ownScene,
        bool explicitSelection, bool shown)
    {
        var source = Rig(2, [0, 1, 2, 3], [W0, W1, W2, Residual], frame: 4, frameRole: role, frameLayerOn: layerOn,
            frameOwnScene: ownScene);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source, explicitSelection
            ? BlendTestWriter.Options(layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["frame"]))
            : null);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, shown ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            BlendReasonCodes.WeightsSignedEngineLane);
        var model = shown ? Math.Sqrt(32) : Math.Sqrt(2);
        Assert.Equal(model / 2048, row.Bounds!.MaximumError);
        Assert.Equal(-(double)Residual * 2, row.Bounds.ObservedError);
        Assert.Contains(FormattableString.Invariant($"of the model's rest extent of {model:R} m"), row.Description,
            StringComparison.Ordinal);
        Assert.Contains("every render primitive the package shows in its one Blender scene under the layer selection",
            row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Only corners the importer renders frame the allowance. An unused distant position has no effect, but an
    ///     authored polygon that uses it does, independently of the rendering triangulation.
    /// </summary>
    /// <param name="sourceFaceUsesOutlier">Null uses triangles; otherwise an authored face includes or excludes the outlier.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyRenderedCornersCanEnlargeTheAllowance(bool? sourceFaceUsesOutlier)
    {
        var source = Rig(2, [0, 1, 2, 3], [W0, W1, W2, Residual], distantVertex: true,
            sourceFaceUsesOutlier: sourceFaceUsesOutlier);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        var shown = sourceFaceUsesOutlier == true;
        BlendFidelityRows.Expect(row, shown ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            BlendReasonCodes.WeightsSignedEngineLane);
        var extent = shown ? Math.Sqrt(1_000_000d * 1_000_000 + 1) : Math.Sqrt(2);
        Assert.Equal(extent / 2048, row.Bounds!.MaximumError);
        Assert.Equal(-(double)Residual * 2, row.Bounds.ObservedError);
        Assert.Equal(4, source.Meshes[0].Primitives[0].Vertices.Count);
    }

    /// <summary>
    ///     Control: the stored-lane reading (slot 3 read as 0, the lanes summing to 1.0003662109375) keeps the existing
    ///     refusal: the clip is dropped with the unchanged text, no lane is lowered and the stored weights are written as they
    ///     are. The tolerance does not widen for it.
    /// </summary>
    [Fact]
    public async Task StoredLanesStillRefuse()
    {
        var source = Rig(1, [0, 1, 2, 0], [W0, W1, W2, 0]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            static row => row.FeatureId == "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.Contains(BlendSkinLaneLowering.SumRefusal, clip.Description, StringComparison.Ordinal);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Primitive(), "skin/laneLowering"));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal([W0, W1, W2, 0f], package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")).Take(4));
    }

    /// <summary>
    ///     The signed-sum guard: a signed lane whose vertex's lanes do not sum to one within the tolerance (half the
    ///     engine residual here, so the signed sum misses one by 1.83e-4) is refused with the sum text, not renormalized; a
    ///     negative lane on a joint that also carries a positive lane keeps the clamping refusal.
    /// </summary>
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
        var clip = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            static row => row.FeatureId == "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.Contains(sharedJoint ? BlendSkinLaneLowering.LaneRefusal : BlendSkinLaneLowering.SumRefusal,
            clip.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     The separate positive-residual vector (the flag's vertex 35 halves, r = +2^-12 on a joint the vertex does not
    ///     otherwise use): four nonnegative lanes summing to exactly one, written unchanged with no lowering row.
    /// </summary>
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

    /// <summary>
    ///     A seam: vertex 3 is a second copy of vertex 0's point, with the same three weights on the same joints and
    ///     the fourth weight t on joint y instead of joint z. Up to 3 x 2^-13, the largest engine residual measured on a seam
    ///     (inclusive), the copy takes the first copy's lanes (Blender welds them into one vertex) and the row reports its
    ///     displacement, t lever sqrt(2) at t = 2 s, where z and y have moved apart along X and Y: 2^-12 (nv_ncr_flag's
    ///     vertex 35 vector, 3.45e-4 m) and 3 x 2^-13 (5.18e-4 m, above the old absolute half millimeter) are both within
    ///     2^-11 of the model's rest extent sqrt(2) m (6.9e-4 m). Controls: a transfer 2^-16 above the threshold, and one of
    ///     0.01, keep the welding refusal, so the threshold is pinned between 3 x 2^-13 and 3 x 2^-13 + 2^-16 (the old
    ///     one-eight-bit-step threshold, 1/255, would weld the first control).
    /// </summary>
    /// <param name="transfer">The fourth weight t, which the copy places on joint y instead of z.</param>
    /// <param name="welded">Whether t is within the weld threshold.</param>
    [Theory]
    [InlineData(0.000244140625, true)]
    [InlineData(0.0003662109375, true)]
    [InlineData(0.0003814697265625, false)]
    [InlineData(0.01, false)]
    public async Task WeldedCopiesTakeTheFirstCopysLanes(double transfer, bool welded)
    {
        Assert.Equal(3d / 8192, BlendSkinLaneLowering.MaximumWeldTransfer);
        var t = (float)transfer;
        float[] lanes = transfer == 0.000244140625
            ? [0.57568359375f, 0.268310546875f, 0.15576171875f, t]
            : [0.5f, (float)(0.5 - transfer), 0, t];
        // Each copy is admitted on its own (its lanes sum to one within the unchanged tolerance), so a refusal below is
        // the welding rule's, not the sum rule's.
        Assert.True(Math.Abs((double)lanes[0] + lanes[1] + lanes[2] + lanes[3] - 1) <= Math.Pow(2, -24));
        var source = Rig(1, [0, 1, 2, 3], lanes, 4);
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
        var allowance = Math.Sqrt(2) / 2048;
        Assert.True(displacement <= allowance);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Approximated, BlendReasonCodes.WeightsWeldedLaneChoice);
        Assert.Equal(displacement, row.Bounds!.ObservedError);
        Assert.Equal(allowance, row.Bounds.MaximumError);
        Assert.Contains("1 welded copies", row.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var joints = package.Ints(BlendTestPackage.Stream(0, 0, "skin.joints"));
        var weights = package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights"));
        Assert.Equal(joints.Take(4), joints.Skip(12).Take(4));
        Assert.Equal(weights.Take(4), weights.Skip(12).Take(4));
        Assert.Equal(4, source.Meshes[0].Primitives[0].SkinInfluences!.JointIndices[15]);
    }

    /// <summary>
    ///     Without a clip the lowering still applies at the emission site (the package carries no negative weight for
    ///     the importer to clamp), but the rest pose, the only pose measured, bounds nothing: there r (p_z - p) is zero by
    ///     construction whatever r is (0 m here, the bind being the rest pose), and the armature can be posed in Blender. So
    ///     the row's bound is the skin weight moved between joints against the writer's weight bound of 1/255: the engine
    ///     residual 3 x 2^-13 is Approximated, while an authored signed lane of -0.1 whose lanes still sum to one within the
    ///     unchanged tolerance (0.6, 0.5, -0.1) is Degraded, not Approximated at 0 m as a rest-pose bound would state it.
    /// </summary>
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
        Assert.Contains("the displacement is 0 m, within the writer's position bound", row.Description,
            StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.All(package.Floats(BlendTestPackage.Stream(0, 0, "skin.weights")),
            static weight => Assert.True(weight >= 0));
    }

    /// <summary>
    ///     The static rule keeps its absolute rest-pose check; the owner's scale-relative allowance covers posed rows
    ///     only. Joint z rests 1.638 m along +X from its bind, so at the rest pose the dropped engine lane moves vertex 0 by
    ///     |r| 1.638 = 6.0e-4 m: above the absolute half millimeter, so the row is Degraded although the moved weight is
    ///     within
    ///     its bound, and below 2^-11 of the 4 m triangle's rest extent (at least sqrt(32) / 2048 = 2.76e-3 m), which a
    ///     relative
    ///     rest check would admit.
    /// </summary>
    [Fact]
    public async Task TheStaticRestPoseCheckStaysAbsolute()
    {
        var source = Rig(1, [0, 1, 2, 3], [W0, W1, W2, Residual], animated: false, size: 4, zRest: 1.638f);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.WeightsSignedEngineLane);
        Assert.Equal("skin weight moved between joints", row.Bounds!.Domain);
        Assert.True(row.Bounds.ObservedError <= 1.0 / 255);
        var rest = -(double)Residual * 1.638f;
        Assert.True(rest > 0.0005);
        Assert.True(rest < Math.Sqrt(32) / 2048);
        Assert.Contains(
            FormattableString.Invariant(
                $"the displacement is {rest:R} m, above the writer's position bound of 0.0005 m"),
            row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("moved weight exceeds", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A displacement that could not be measured has no model extent to scale, so the row is Degraded with an
    ///     allowance stated as 0 m and no observed value, and says why: here the skinned triangle carries an absolute morph
    ///     target, which Core's pose proxy refuses. Control: the row claims neither the old half-millimeter allowance nor any
    ///     other.
    /// </summary>
    [Fact]
    public async Task AnUnmeasuredDisplacementStatesAZeroAllowance()
    {
        var source = Rig(1, [0, 1, 2, 3], [W0, W1, W2, Residual], animated: false, absoluteMorph: true);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var row = BlendFidelityRows.Single(plan, BlendFidelityRows.Primitive(), "skin/laneLowering");
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.WeightsSignedEngineLane);
        Assert.Equal("skinned vertex displacement", row.Bounds!.Domain);
        Assert.Equal(0.0, row.Bounds.MaximumError);
        Assert.Null(row.Bounds.ObservedError);
        Assert.Contains("could not be measured", row.Description, StringComparison.Ordinal);
        Assert.Contains("absolute", row.Description, StringComparison.Ordinal);
        Assert.Contains("is stated as 0 m", row.Description, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds the rig: joints a, b, c static at the origin, z translating to (lever, 0, 0) and y to (0, lever, 0)
    ///     over [0, 2] s, identity inverse binds; a triangle whose vertex 0 carries the given lanes and whose other vertices
    ///     are rigid on a, plus (with a seam joint) a fourth vertex copying vertex 0's point with the fourth lane's joint
    ///     replaced.
    /// </summary>
    /// <param name="lever">The travel of z and y.</param>
    /// <param name="joints">Vertex 0's four joints (0..4 = a, b, c, z, y).</param>
    /// <param name="weights">Vertex 0's four weights.</param>
    /// <param name="seamJoint">When set, adds vertex 3 on vertex 0's point with its fourth lane on this joint.</param>
    /// <param name="animated">Whether the clip is included.</param>
    /// <param name="size">The triangle's leg length: its other vertices sit at (size, 0, 0) and (0, size, 0).</param>
    /// <param name="frame">
    ///     When positive, adds an unskinned node (7) placing a rigid render triangle of this leg length at
    ///     the origin, which enlarges the model's rest extent wherever the package shows it.
    /// </param>
    /// <param name="frameRole">The rigid triangle's node role, or null for none.</param>
    /// <param name="frameLayerOn">
    ///     When set, puts the rigid triangle's node alone in a layer set ("frame", source kind
    ///     bmt.nif.hidden) with this default choice.
    /// </param>
    /// <param name="frameOwnScene">
    ///     Makes the rigid triangle's node the root of a second scene instead of a child of the
    ///     first scene's root.
    /// </param>
    /// <param name="zRest">Joint z's rest translation along +X; nonzero makes the rest pose differ from the bind.</param>
    /// <param name="absoluteMorph">Adds an absolute morph target to the skinned triangle, which the pose proxy refuses.</param>
    /// <param name="metersPerUnit">The document's meters per unit.</param>
    /// <param name="distantVertex">Adds an unused position far from the drawn triangle, rigid on joint a.</param>
    /// <param name="sourceFaceUsesOutlier">
    ///     Null retains triangles; otherwise adds a polygon using or excluding the distant
    ///     position.
    /// </param>
    /// <returns>The source document.</returns>
    private static ModelDocument Rig(float lever, int[] joints, float[] weights, int? seamJoint = null,
        bool animated = true,
        float size = 1, float frame = 0, SceneNodeRole? frameRole = null, bool? frameLayerOn = null,
        bool frameOwnScene = false,
        float zRest = 0, bool absoluteMorph = false, double metersPerUnit = 1, bool distantVertex = false,
        bool? sourceFaceUsesOutlier = null)
    {
        var vertices = new List<SceneVertex>
        {
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(size, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(0, size, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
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

        if (distantVertex)
        {
            vertices.Add(new SceneVertex(new Vector3(1_000_000, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero));
            laneJoints.AddRange([0, 0, 0, 0]);
            laneWeights.AddRange([1, 0, 0, 0]);
        }

        var primitive = new ScenePrimitive("triangle", vertices, indices,
            skinInfluences: new SceneSkinInfluences(4, laneJoints, laneWeights),
            morphTargets: absoluteMorph
                ? new[]
                {
                    new SceneMorphTarget("absolute", [],
                        absolutePositions: vertices.Select(static vertex => vertex.Position))
                }
                : null)
        {
            PointIndices = points,
            Faces = sourceFaceUsesOutlier is { } useOutlier ? new SceneFaceList([3], [0, useOutlier ? 3 : 1, 2]) : null
        };
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var nodes = new List<SceneNode>
        {
            new("root", identity, frame > 0 && !frameOwnScene ? RigChildrenWithFrame : RigChildren),
            new("a", identity), new("b", identity), new("c", identity),
            new("z", new SceneTrs(new Vector3(zRest, 0, 0), Quaternion.Identity, Vector3.One)), new("y", identity),
            new("mesh", identity, meshIndex: 0, skinIndex: 0)
        };
        var meshes = new List<SceneMesh> { new("mesh", [primitive]) };
        var scenes = new List<SceneDefinition> { new("scene", [0]) };
        SceneLayerSet[] layers = [];
        if (frame > 0)
        {
            if (frameOwnScene)
            {
                scenes.Add(new SceneDefinition("frame scene", [7]));
            }

            if (frameLayerOn is { } on)
            {
                layers = [new SceneLayerSet("frame", "frame", [7], on, "bmt.nif.hidden")];
            }

            nodes.Add(new SceneNode("frame", identity, meshIndex: 1) { Role = frameRole });
            meshes.Add(new SceneMesh("frame", [
                new ScenePrimitive("rigid",
                [
                    new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(new Vector3(frame, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
                    new SceneVertex(new Vector3(0, frame, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
                ], [0, 1, 2])
            ]));
        }

        SceneAnimation[] clips = animated
            ?
            [
                new SceneAnimation("move", [], transformTracks:
                [
                    new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0]),
                    new SceneTransformTrack(5, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 0, lever, 0])
                ], durationSeconds: 2)
            ]
            : [];
        var skin = new SceneSkin("skin", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.Identity, 5), 0);
        return new ModelDocument("fixture", "signed engine lanes", scenes, nodes,
            meshes, animations: clips, skins: [skin],
            units: new SceneUnits(metersPerUnit, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp,
            layerSets: layers);
    }
}
