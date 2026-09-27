// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>The GLB writer's own lowering of a signed skin lane (a negative weight on a joint none of the vertex's positive
/// lanes uses): the slot and joint are kept with weight 0, the positive lanes are divided by their sum, and a separate row
/// bounds the skinned displacement measured over the document's poses, with the scale and the lever as controls.</summary>
/// <remarks>The vector is the X360 nv_ncr_flag's vertex 44: halves 0.55859375, 0.31884765625 and 0.1229248046875 whose
/// Float32 sum is 1.0003662109375, and the engine's derived lane r = -3 * 2^-13 on a fourth joint.</remarks>
public sealed class ModelGltfSignedLaneTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);

    /// <summary>Without a measurement the lanes are still lowered (weight 0 in the signed slot, the positive lanes divided by
    /// their binary64 sum), the original-sum row measures the signed sum (exactly one here), and the displacement row is
    /// Degraded with no bound claimed. Control: the source lanes are unchanged.</summary>
    [Fact]
    public void SignedLaneIsLoweredAndUnmeasuredDisplacementIsDegraded()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        var positive = (double)W0 + W1 + W2;
        var lowered = result.Primitive.SkinInfluences!;
        Assert.Equal([(float)(W0 / positive), (float)(W1 / positive), (float)(W2 / positive), 0f], lowered.Weights.Take(4));
        Assert.Equal(source.SkinInfluences!.JointIndices, lowered.JointIndices);
        Assert.Equal(Residual, source.SkinInfluences.Weights[3]);
        var sum = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Approximated, sum.Outcome);
        Assert.Equal(0.0, sum.Bounds!.ObservedError);
        var signed = Row(result.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(ModelFidelityOutcome.Degraded, signed.Outcome);
        Assert.Equal("geometry.skin-weights-signed-lane", signed.ReasonCode);
        Assert.Null(signed.Bounds!.ObservedError);
        Assert.Contains("no measurement was supplied", signed.Description, StringComparison.Ordinal);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, token), result.Fidelity);
    }

    /// <summary>A supplied measurement becomes the row's bound in output meters: inside the half-millimeter bound it is
    /// Approximated, above it Degraded; the output scale multiplies it (control: the same distance at scale 2 crosses the
    /// bound).</summary>
    /// <param name="distance">The measured distance in source units.</param>
    /// <param name="scale">The output meters per unit.</param>
    /// <param name="within">Whether distance times scale is within 0.0005 m.</param>
    [Theory]
    [InlineData(0.0004, 1.0, true)]
    [InlineData(0.0006, 1.0, false)]
    [InlineData(0.0003, 2.0, false)]
    public void TheMeasuredDisplacementIsTheBound(double distance, double scale, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        var evidence = new SceneSkinLaneEvidence(distance, 1, 5, null);
        var plan = ModelGltfGeometry.PlanDetailed(Primitive(), Target, scale, null, false, evidence, token);
        var row = Row(plan.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(distance * scale, row.Bounds!.ObservedError);
        Assert.Equal(0.0005, row.Bounds.MaximumError);
        Assert.Null(plan.Limitation);
    }

    /// <summary>A static document measures only the rest pose, where r (p_z - p) is zero by construction whatever r is, so
    /// the row's bound is the skin weight moved between joints against the GLB's weight bound of 1/255, never a rest-pose
    /// distance: the engine residual 3 x 2^-13 is Approximated, an authored signed lane of -0.1 whose lanes still sum to
    /// one (0.6, 0.5, -0.1) is Degraded, not Approximated at 0 m, and a rest-pose distance above the half-millimeter bound
    /// (a bind that is not the rest pose) is Degraded whatever the weight.</summary>
    /// <param name="authored">Uses the authored -0.1 lane instead of the engine residual.</param>
    /// <param name="restDistance">The rest-pose distance the (rest-only) measurement reports, in meters.</param>
    /// <param name="within">Whether the row is Approximated.</param>
    [Theory]
    [InlineData(false, 0.0, true)]
    [InlineData(true, 0.0, false)]
    [InlineData(false, 0.0006, false)]
    public void StaticDocumentsAreBoundByTheMovedWeight(bool authored, double restDistance, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        var evidence = new SceneSkinLaneEvidence(restDistance, 1, 1, null);
        var plan = ModelGltfGeometry.PlanDetailed(authored ? Authored() : Primitive(), Target, 1.0, null, false, evidence, token);
        var row = Row(plan.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("weight", row.Bounds!.Unit);
        Assert.Equal(1.0 / 255, row.Bounds.MaximumError);
        // The moved weight is the dropped weight |r| (its slot gains exactly |r|) plus the rescale's Float32 rounding: 3.0e-8
        // for the engine residual, 2.2e-8 for the authored lane.
        var dropped = authored ? (double)0.1f : -(double)Residual;
        Assert.InRange(row.Bounds.ObservedError!.Value, dropped, dropped + 1e-7);
        Assert.Contains("no clip", row.Description, StringComparison.Ordinal);
        Assert.Null(plan.Limitation);
    }

    /// <summary>Through admission, a document without a clip is measured at the rest pose only (one pose) and its row takes
    /// the moved-weight bound: the engine residual is Approximated at 3 x 2^-13 (plus rounding), the authored -0.1 lane
    /// Degraded, although both measure 0 m at the rest pose.</summary>
    /// <param name="authored">Uses the authored -0.1 lane instead of the engine residual.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmissionBoundsAStaticDocumentByTheMovedWeight(bool authored)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(1, authored ? Authored() : Primitive(), animated: false);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var evidence = plan.SignedLanes[(0, 0)];
        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(1, evidence.PoseCount);
        Assert.Equal(0.0, evidence.MaximumDistance);
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(authored ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("weight", row.Bounds!.Unit);
        Assert.True(row.Bounds.ObservedError > 0);
    }

    /// <summary>Through GLB admission the measurement is made over the document's poses: the rig's joint z travels to
    /// (lever, 0, 0) at t = 2 s, so the reported displacement is exactly |r| lever, and 100 times the lever reports 100 times
    /// the distance (control: a bound that did not follow the geometry would not scale). The plan stays supported and keeps
    /// the evidence for application.</summary>
    /// <param name="lever">Joint z's travel.</param>
    /// <param name="within">Whether |r| lever is inside the bound.</param>
    [Theory]
    [InlineData(1f, true)]
    [InlineData(100f, false)]
    public void AdmissionMeasuresTheSignedLaneOverTheClip(float lever, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(lever, Primitive(), animated: true);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(-(double)Residual * lever, row.Bounds!.ObservedError);
        var evidence = plan.SignedLanes[(0, 0)];
        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(1 + 2 * ModelGltfSignedLanes.SamplesPerSecond + 1, evidence.PoseCount);
    }

    /// <summary>The primitive: vertex 0 carries the signed engine lanes, vertices 1 and 2 are rigid on joint 0.</summary>
    private static ScenePrimitive Primitive() =>
        new("signed", Vertices(), [0, 1, 2], skinInfluences: new SceneSkinInfluences(4, [0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0],
            [W0, W1, W2, Residual, 1, 0, 0, 0, 1, 0, 0, 0]));

    /// <summary>The same triangle with an authored signed lane: 0.6 and 0.5 on joints 0 and 1 and -0.1 on joint 3, summing
    /// to one within 2.3e-8.</summary>
    private static ScenePrimitive Authored() =>
        new("authored", Vertices(), [0, 1, 2], skinInfluences: new SceneSkinInfluences(4, [0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0],
            [0.6f, 0.5f, 0, -0.1f, 1, 0, 0, 0, 1, 0, 0, 0]));

    /// <summary>A triangle at the origin, +X and +Y.</summary>
    private static SceneVertex[] Vertices() =>
    [
        new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
    ];

    /// <summary>Joints a, b, c static and z translating to (lever, 0, 0) over [0, 2] s, identity inverse binds, one meter per unit.</summary>
    /// <param name="lever">Joint z's travel.</param>
    /// <param name="primitive">The skinned primitive.</param>
    /// <param name="animated">Whether the clip is included (without it the document is static).</param>
    /// <returns>The source document.</returns>
    private static ModelDocument Rig(float lever, ScenePrimitive primitive, bool animated)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes =
        [
            new("root", identity, children: [1, 2, 3, 4, 5]),
            new("a", identity), new("b", identity), new("c", identity), new("z", identity),
            new("mesh", identity, meshIndex: 0, skinIndex: 0)
        ];
        var clip = new SceneAnimation("move", [], transformTracks:
            [new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0])], durationSeconds: 2);
        var skin = new SceneSkin("skin", [1, 2, 3, 4], Enumerable.Repeat(Matrix4x4.Identity, 4), skeletonRootNodeIndex: 0);
        SceneAnimation[] clips = animated ? [clip] : [];
        return new ModelDocument("fixture", "signed lane", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("mesh", [primitive])], animations: clips, skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded, provenance: SceneValueProvenance.Authored));
    }

    /// <summary>The unique row with the feature id.</summary>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature) =>
        Assert.Single(rows, row => row.FeatureId == feature);
}
