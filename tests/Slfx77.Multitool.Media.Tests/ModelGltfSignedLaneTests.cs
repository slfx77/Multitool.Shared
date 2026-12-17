// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     The GLB writer's own lowering of a signed skin lane (a negative weight on a joint none of the vertex's positive
///     lanes uses): the slot and joint are kept with weight 0, the positive lanes are divided by their sum, and a separate
///     row
///     bounds the skinned displacement measured over the document's poses against 2^-11 of the model's rest extent, with
///     the
///     model's size, the scale and the lever as controls.
/// </summary>
/// <remarks>
///     The vector is the X360 nv_ncr_flag's vertex 44: halves 0.55859375, 0.31884765625 and 0.1229248046875 whose
///     Float32 sum is 1.0003662109375, and the engine's derived lane r = -3 * 2^-13 on a fourth joint.
/// </remarks>
public sealed class ModelGltfSignedLaneTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;
    private static readonly SceneElementRef Target = new(SceneElementKind.Primitive, 0, 0);

    /// <summary>
    ///     Without a measurement the lanes are still lowered (weight 0 in the signed slot, the positive lanes divided by
    ///     their binary64 sum), the original-sum row measures the signed sum (exactly one here), and the displacement row is
    ///     Degraded with no bound claimed. Control: the source lanes are unchanged.
    /// </summary>
    [Fact]
    public void SignedLaneIsLoweredAndUnmeasuredDisplacementIsDegraded()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var result = ModelGltfGeometry.Apply(source, Target, 1, token);

        var positive = (double)W0 + W1 + W2;
        var lowered = result.Primitive.SkinInfluences!;
        Assert.Equal([(float)(W0 / positive), (float)(W1 / positive), (float)(W2 / positive), 0f],
            lowered.Weights.Take(4));
        Assert.Equal(source.SkinInfluences!.JointIndices, lowered.JointIndices);
        Assert.Equal(Residual, source.SkinInfluences.Weights[3]);
        var sum = Row(result.Fidelity, "geometry/skin-weights");
        Assert.Equal(ModelFidelityOutcome.Approximated, sum.Outcome);
        Assert.Equal(0.0, sum.Bounds!.ObservedError);
        var signed = Row(result.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(ModelFidelityOutcome.Degraded, signed.Outcome);
        Assert.Equal("geometry.skin-weights-signed-lane", signed.ReasonCode);
        Assert.Null(signed.Bounds!.ObservedError);
        // Without a measurement there is no model extent, so the allowance (2^-11 of it) is stated as 0 m, not as the old
        // absolute half millimeter.
        Assert.Equal(0.0, signed.Bounds.MaximumError);
        Assert.Contains("no measurement was supplied", signed.Description, StringComparison.Ordinal);
        Assert.Contains("is stated as 0 m", signed.Description, StringComparison.Ordinal);
        Assert.Equal(ModelGltfGeometry.Plan(source, Target, 1, token), result.Fidelity);
    }

    /// <summary>
    ///     A supplied measurement becomes the row's bound in output meters against 2^-11 of the model's rest extent
    ///     (owner ruling 2026-09-27, replacing the absolute half millimeter): on a model of extent 1 m, 0.0004 m is
    ///     Approximated and 0.0006 m Degraded; the same 0.0006 m on a model of extent 2 m is Approximated; 0.0003 m, under
    ///     half a millimeter, is Degraded on a model of extent 0.5 m (the rule is relative, not the looser of the two). The
    ///     output scale multiplies the distance and the extent alike, so it never changes the outcome (control: 0.0003 at
    ///     scale 2 is 0.0006 m, which the old absolute bound would have Degraded, and it stays Approximated).
    /// </summary>
    /// <param name="distance">The measured distance in source units.</param>
    /// <param name="modelExtent">The model's rest extent in source units.</param>
    /// <param name="scale">The output meters per unit.</param>
    /// <param name="within">Whether distance is within 2^-11 of the model extent.</param>
    [Theory]
    [InlineData(0.0004, 1.0, 1.0, true)]
    [InlineData(0.0006, 1.0, 1.0, false)]
    [InlineData(0.0006, 2.0, 1.0, true)]
    [InlineData(0.0003, 0.5, 1.0, false)]
    [InlineData(0.0003, 1.0, 2.0, true)]
    public void TheMeasuredDisplacementIsTheBound(double distance, double modelExtent, double scale, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        var evidence = new SceneSkinLaneEvidence(distance, 0.25, modelExtent, 5, null);
        var plan = ModelGltfGeometry.PlanDetailed(Primitive(), Target, scale, null, false, evidence, token);
        var row = Row(plan.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(distance * scale, row.Bounds!.ObservedError);
        Assert.Equal(modelExtent * scale / 2048, row.Bounds.MaximumError);
        Assert.Equal(within, distance <= modelExtent / 2048);
        Assert.Contains(FormattableString.Invariant($"of the model's rest extent of {modelExtent * scale:R} m"),
            row.Description,
            StringComparison.Ordinal);
        Assert.Contains(FormattableString.Invariant($"the primitive's own skinned rest extent is {0.25 * scale:R} m"),
            row.Description, StringComparison.Ordinal);
        Assert.Null(plan.Limitation);
    }

    /// <summary>
    ///     A static document measures only the rest pose, where r (p_z - p) is zero by construction whatever r is, so
    ///     the row's bound is the skin weight moved between joints against the GLB's weight bound of 1/255, never a rest-pose
    ///     distance: the engine residual 3 x 2^-13 is Approximated, an authored signed lane of -0.1 whose lanes still sum to
    ///     one (0.6, 0.5, -0.1) is Degraded, not Approximated at 0 m, and a rest-pose distance above the half-millimeter bound
    ///     (a bind that is not the rest pose) is Degraded whatever the weight. The static rule is unchanged by the owner's
    ///     scale-relative allowance: 0.0006 m stays Degraded on a model of extent 4 m, where 2^-11 of the extent (0.00195 m)
    ///     would admit it.
    /// </summary>
    /// <param name="authored">Uses the authored -0.1 lane instead of the engine residual.</param>
    /// <param name="restDistance">The rest-pose distance the (rest-only) measurement reports, in meters.</param>
    /// <param name="modelExtent">The model's rest extent the measurement reports, in meters.</param>
    /// <param name="within">Whether the row is Approximated.</param>
    [Theory]
    [InlineData(false, 0.0, 1.0, true)]
    [InlineData(true, 0.0, 1.0, false)]
    [InlineData(false, 0.0006, 1.0, false)]
    [InlineData(false, 0.0006, 4.0, false)]
    public void StaticDocumentsAreBoundByTheMovedWeight(bool authored, double restDistance, double modelExtent,
        bool within)
    {
        var token = TestContext.Current.CancellationToken;
        var evidence = new SceneSkinLaneEvidence(restDistance, 1, modelExtent, 1, null);
        var plan = ModelGltfGeometry.PlanDetailed(authored ? Authored() : Primitive(), Target, 1.0, null, false,
            evidence, token);
        var row = Row(plan.Fidelity, "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("weight", row.Bounds!.Unit);
        Assert.Equal(1.0 / 255, row.Bounds.MaximumError);
        // The moved weight is the dropped weight |r| (its slot gains exactly |r|) plus the rescale's Float32 rounding: 3.0e-8
        // for the engine residual, 2.2e-8 for the authored lane.
        var dropped = authored ? 0.1f : -(double)Residual;
        Assert.InRange(row.Bounds.ObservedError!.Value, dropped, dropped + 1e-7);
        Assert.Contains("no clip", row.Description, StringComparison.Ordinal);
        Assert.Null(plan.Limitation);
    }

    /// <summary>
    ///     Through admission, a document without a clip is measured at the rest pose only (one pose) and its row takes
    ///     the moved-weight bound: the engine residual is Approximated at 3 x 2^-13 (plus rounding), the authored -0.1 lane
    ///     Degraded, although both measure 0 m at the rest pose.
    /// </summary>
    /// <param name="authored">Uses the authored -0.1 lane instead of the engine residual.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdmissionBoundsAStaticDocumentByTheMovedWeight(bool authored)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(1, authored ? Authored() : Primitive(), false);
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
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

    /// <summary>
    ///     Through GLB admission the measurement is made over the document's poses: the rig's joint z travels to
    ///     (lever, 0, 0) at t = 2 s, so the reported displacement is exactly |r| lever, and 100 times the lever reports 100
    ///     times
    ///     the distance (control: a bound that did not follow the geometry would not scale). The allowance is 2^-11 of the
    ///     model's rest extent, the triangle's diagonal sqrt(2) m. The plan stays supported and keeps the evidence for
    ///     application.
    /// </summary>
    /// <param name="lever">Joint z's travel.</param>
    /// <param name="within">Whether |r| lever is inside the bound.</param>
    [Theory]
    [InlineData(1f, true)]
    [InlineData(100f, false)]
    public void AdmissionMeasuresTheSignedLaneOverTheClip(float lever, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(lever, Primitive(), true);
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(-(double)Residual * lever, row.Bounds!.ObservedError);
        Assert.Equal(Math.Sqrt(2) / 2048, row.Bounds.MaximumError);
        var evidence = plan.SignedLanes[(0, 0)];
        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(2), evidence.ModelRestExtent);
        Assert.Equal(1 + 2 * ModelGltfSignedLanes.SamplesPerSecond + 1, evidence.PoseCount);
    }

    /// <summary>
    ///     The owner's scale-relative allowance through GLB admission (2026-09-27): the triangle is scaled by
    ///     <paramref name="size" />, and with <paramref name="frame" /> a rigid render triangle of that size is placed beside
    ///     it,
    ///     so the model's rest extent Core measures is sqrt(2) times the larger of the two. At lever 2 the displacement is
    ///     |r| 2 = 7.32e-4 m, above half a millimeter, and it is Approximated on a model of extent 4 sqrt(2) (allowance
    ///     2.76e-3 m). Controls: the same displacement on a model of extent sqrt(2) / 4 (allowance 1.73e-4 m) is Degraded;
    ///     at lever 1 (3.66e-4 m, under half a millimeter) that small model is still Degraded; and the small skinned triangle
    ///     beside the large rigid one is Approximated, because the allowance follows the model's extent, not the primitive's
    ///     own.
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
    public void AdmissionAllowanceIsRelativeToTheModelsRestExtent(float size, float lever, float frame, bool within)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(lever, Primitive(size), true, frame);
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        var leg = (double)Math.Max(size, frame);
        var model = Math.Sqrt(2 * leg * leg);
        var displacement = -(double)Residual * lever;
        Assert.Equal(model, plan.SignedLanes[(0, 0)].ModelRestExtent);
        Assert.Equal(Math.Sqrt(2.0 * size * size), plan.SignedLanes[(0, 0)].RestExtent);
        Assert.Equal(displacement, row.Bounds!.ObservedError);
        Assert.Equal(model / 2048, row.Bounds.MaximumError);
        Assert.Equal(within, displacement <= model / 2048);
        // The absolute half millimeter would decide every row but the second the other way.
        Assert.Equal(lever == 2, displacement > 0.0005);
    }

    /// <summary>
    ///     The model's rest extent covers only what the GLB draws in its default scene. A 1 m skinned triangle beside
    ///     a 4 m rigid one, displaced by |r| 2 = 7.32e-4 m, is Approximated when the GLB draws the rigid triangle in the
    ///     default
    ///     scene (allowance sqrt(32) / 2048 = 2.76e-3 m) and Degraded otherwise (allowance sqrt(2) / 2048 = 6.91e-4 m, the
    ///     displacement 0.994 px of a 1,920 px frame, above the 0.9375 px the allowance stands for). Not drawn: the rigid
    ///     triangle on a NoDraw or a Marker node (the draw selection drops the mesh of a node of either role), in a
    ///     default-off
    ///     layer set (source kind bmt.nif.hidden, the NIF hidden flag), and as the root of a second scene (a separate glTF
    ///     scene
    ///     a viewer does not open with the default one). Control: the same node with the Transform role in a default-on layer
    ///     set is drawn.
    /// </summary>
    /// <param name="role">The rigid triangle's node role.</param>
    /// <param name="layerOn">The default choice of the layer set holding the rigid triangle's node, or null for none.</param>
    /// <param name="ownScene">Whether the rigid triangle's node is the root of a second scene.</param>
    /// <param name="drawn">Whether the GLB's default scene draws the rigid triangle, and so the row is Approximated.</param>
    [Theory]
    [InlineData(SceneNodeRole.NoDraw, null, false, false)]
    [InlineData(SceneNodeRole.Marker, null, false, false)]
    [InlineData(SceneNodeRole.Transform, false, false, false)]
    [InlineData(SceneNodeRole.Transform, null, true, false)]
    [InlineData(SceneNodeRole.Transform, true, false, true)]
    public void AdmissionFramesOnlyWhatTheDefaultSceneDraws(SceneNodeRole role, bool? layerOn, bool ownScene,
        bool drawn)
    {
        var token = TestContext.Current.CancellationToken;
        const long imageBudget = 1024 * 1024;
        var source = Rig(2, Primitive(), true, 4, role, layerOn,
            ownScene);
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(drawn ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded, row.Outcome);
        var model = drawn ? Math.Sqrt(32) : Math.Sqrt(2);
        Assert.Equal(model, plan.SignedLanes[(0, 0)].ModelRestExtent);
        Assert.Equal(model / 2048, row.Bounds!.MaximumError);
        Assert.Equal(-(double)Residual * 2, row.Bounds.ObservedError);
        Assert.Contains("every render primitive the GLB draws in its default scene", row.Description,
            StringComparison.Ordinal);
        // The rigid triangle is in the file exactly when the draw selection binds its node a mesh: a second scene still
        // draws it, just not in the default scene.
        Assert.Equal(drawn || ownScene, plan.Draw.NodeMeshIndices[6] is not null);
    }

    /// <summary>
    ///     Unused positions cannot enlarge the displacement allowance, even when authored polygons reference them:
    ///     glTF draws the rendering triangles independently of those source polygons.
    /// </summary>
    /// <param name="sourceFaceUsesOutlier">Whether a retained source polygon references the unused position.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnusedPositionsCannotInflateTheAllowance(bool sourceFaceUsesOutlier)
    {
        var token = TestContext.Current.CancellationToken;
        var triangle = Primitive();
        var primitive = new ScenePrimitive("signed with unused position",
            [
                .. triangle.Vertices,
                new SceneVertex(new Vector3(1_000_000, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ],
            triangle.Indices, skinInfluences: new SceneSkinInfluences(4,
                [.. triangle.SkinInfluences!.JointIndices, 0, 0, 0, 0],
                [.. triangle.SkinInfluences.Weights, 1, 0, 0, 0]))
        {
            Faces = sourceFaceUsesOutlier ? new SceneFaceList([3], [0, 3, 2]) : null
        };
        const long imageBudget = 1024 * 1024;
        var source = Rig(2, primitive, true);
        var plan = ModelGltfAdmission.Plan(source,
            new ModelGlbEnvironment(new ModelGlbWriter(imageBudget), imageBudget),
            new ModelConvertOptions(), token);

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, static row => row.FeatureId == "geometry/skin-weights-signed-lane");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(Math.Sqrt(2), plan.SignedLanes[(0, 0)].ModelRestExtent);
        Assert.Equal(Math.Sqrt(2) / 2048, row.Bounds!.MaximumError);
        Assert.Equal(-(double)Residual * 2, row.Bounds.ObservedError);
        Assert.Equal(4, primitive.Vertices.Count);
    }

    /// <summary>The primitive: vertex 0 carries the signed engine lanes, vertices 1 and 2 are rigid on joint 0.</summary>
    /// <param name="size">The triangle's leg length.</param>
    private static ScenePrimitive Primitive(float size = 1)
    {
        return new ScenePrimitive("signed", Vertices(size), [0, 1, 2], skinInfluences: new SceneSkinInfluences(4,
            [0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0],
            [W0, W1, W2, Residual, 1, 0, 0, 0, 1, 0, 0, 0]));
    }

    /// <summary>
    ///     The same triangle with an authored signed lane: 0.6 and 0.5 on joints 0 and 1 and -0.1 on joint 3, summing
    ///     to one within 2.3e-8.
    /// </summary>
    private static ScenePrimitive Authored()
    {
        return new ScenePrimitive("authored", Vertices(), [0, 1, 2], skinInfluences: new SceneSkinInfluences(4,
            [0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0],
            [0.6f, 0.5f, 0, -0.1f, 1, 0, 0, 0, 1, 0, 0, 0]));
    }

    /// <summary>A triangle at the origin, +X and +Y.</summary>
    /// <param name="size">The leg length.</param>
    private static SceneVertex[] Vertices(float size = 1)
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(size, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(0, size, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
    }

    /// <summary>
    ///     Joints a, b, c static and z translating to (lever, 0, 0) over [0, 2] s, identity inverse binds, one meter per
    ///     unit.
    /// </summary>
    /// <param name="lever">Joint z's travel.</param>
    /// <param name="primitive">The skinned primitive.</param>
    /// <param name="animated">Whether the clip is included (without it the document is static).</param>
    /// <param name="frame">
    ///     When positive, adds an unskinned node (6) placing a rigid render triangle of this leg length at
    ///     the origin, which enlarges the model's rest extent wherever the GLB draws it.
    /// </param>
    /// <param name="frameRole">The rigid triangle's node role, or null for none.</param>
    /// <param name="frameLayerOn">
    ///     When set, puts the rigid triangle's node alone in a layer set ("frame", source kind
    ///     bmt.nif.hidden) with this default choice.
    /// </param>
    /// <param name="frameOwnScene">
    ///     Makes the rigid triangle's node the root of a second scene instead of a child of the
    ///     default scene's root.
    /// </param>
    /// <returns>The source document.</returns>
    private static ModelDocument Rig(float lever, ScenePrimitive primitive, bool animated, float frame = 0,
        SceneNodeRole? frameRole = null, bool? frameLayerOn = null, bool frameOwnScene = false)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var nodes = new List<SceneNode>
        {
            new("root", identity, frame > 0 && !frameOwnScene ? new[] { 1, 2, 3, 4, 5, 6 } : new[] { 1, 2, 3, 4, 5 }),
            new("a", identity), new("b", identity), new("c", identity), new("z", identity),
            new("mesh", identity, meshIndex: 0, skinIndex: 0)
        };
        var meshes = new List<SceneMesh> { new("mesh", [primitive]) };
        var scenes = new List<SceneDefinition> { new("scene", [0]) };
        SceneLayerSet[] layers = [];
        if (frame > 0)
        {
            if (frameOwnScene)
            {
                scenes.Add(new SceneDefinition("frame scene", [6]));
            }

            if (frameLayerOn is { } on)
            {
                layers = [new SceneLayerSet("frame", "frame", [6], on, "bmt.nif.hidden")];
            }

            nodes.Add(new SceneNode("frame", identity, meshIndex: 1) { Role = frameRole });
            meshes.Add(new SceneMesh("frame", [new ScenePrimitive("rigid", Vertices(frame), [0, 1, 2])]));
        }

        var clip = new SceneAnimation("move", [], transformTracks:
            [new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0])],
            durationSeconds: 2);
        var skin = new SceneSkin("skin", [1, 2, 3, 4], Enumerable.Repeat(Matrix4x4.Identity, 4), 0);
        SceneAnimation[] clips = animated ? [clip] : [];
        return new ModelDocument("fixture", "signed lane", scenes, nodes,
            meshes, animations: clips, skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored),
            layerSets: layers);
    }

    /// <summary>The unique row with the feature id.</summary>
    private static ModelFidelityRow Row(IReadOnlyList<ModelFidelityRow> rows, string feature)
    {
        return Assert.Single(rows, row => row.FeatureId == feature);
    }
}
