// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the skinned displacement a writer's replacement lanes cause against analytic values on a rig whose
///     answer is known in closed form, with controls that fail when the measurement ignores the lever, the pose, the
///     division
///     or the proxy.
/// </summary>
/// <remarks>
///     The rig: joints a, b, c at the origin, joint z translated along +X from 0 to <c>lever</c> over [0, 2] s, joint y
///     along +Y the same way, identity inverse binds. Vertex 0 sits at the origin with the three stored binary16 weights
///     of
///     the X360 nv_ncr_flag's vertex 44 on a, b, c and the engine's derived lane r = 1 - ((w0 + w1) + w2) = -3 * 2^-13 on
///     z,
///     so the source position is r (lever t / 2, 0, 0) and dropping r (rescaling the static lanes) leaves the origin: the
///     distance is exactly |r| lever at t = 2, an exact binary64 product.
/// </remarks>
public sealed class SceneSkinLaneDisplacementTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;
    private static readonly int[] RigChildren = [1, 2, 3, 4, 5, 6];
    private static readonly int[] RigChildrenWithFrame = [1, 2, 3, 4, 5, 6, 7];

    /// <summary>
    ///     The vector's own arithmetic: the Float32 sum of the three halves exceeds one by exactly 3 * 2^-13, so the
    ///     engine lane is negative; the stored reading (slot 3 = 0) sums to 1.0003662109375 (the control the reader test
    ///     also uses), and the signed lanes sum to exactly one.
    /// </summary>
    [Fact]
    public void TheVectorIsTheFlagsVertex44()
    {
        var sum = W0 + W1 + W2;
        Assert.Equal(1.0003662109375f, sum);
        Assert.Equal(Residual, 1f - (W0 + W1 + W2));
        Assert.Equal(1.0003662109375, (double)W0 + W1 + W2);
        Assert.Equal(1.0, (double)W0 + W1 + W2 + Residual);
    }

    /// <summary>
    ///     The distance is the dropped weight times the lever, and scales with the lever: 100 units away the same
    ///     lanes measure exactly 100 times farther (a bound that tracked a constant, not the geometry, would fail). The rest
    ///     extents do not move with the lever: the triangle's diagonal sqrt(2), for the primitive and for the model it alone
    ///     makes up.
    /// </summary>
    /// <param name="lever">Joint z's travel.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(100f)]
    public void SignedLaneDisplacementIsTheDroppedWeightTimesTheLever(float lever)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(lever);
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true)], Poses(), long.MaxValue, token));

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(-(double)Residual * lever, evidence.MaximumDistance);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.ModelRestExtent);
        Assert.Equal(Poses().Count, evidence.PoseCount);
    }

    /// <summary>
    ///     Without a framing predicate, the model's rest extent covers every render primitive any node places, a
    ///     rigid one through its node's world matrix, in one box with the skinned triangle: a rigid copy of the triangle on a
    ///     node translated to (2, 0, 2) spans x 0..3, y 0..1 and z 0..2 with it, so the model extent is exactly sqrt(14),
    ///     while the measured primitive's own extent stays sqrt(2). Controls: the same copy declared as collision geometry
    ///     leaves the model extent at sqrt(2) (only displayed geometry frames the model), and a measurement that ignored the
    ///     rigid node's translation, or rigid placements altogether, would also report sqrt(2) for the render copy.
    /// </summary>
    /// <param name="purpose">The rigid copy's declared purpose.</param>
    /// <param name="expectedSquared">The square of the expected model extent.</param>
    [Theory]
    [InlineData(ScenePrimitivePurpose.Render, 14.0)]
    [InlineData(ScenePrimitivePurpose.Collision, 2.0)]
    public void TheModelExtentCoversEveryPlacedRenderPrimitive(ScenePrimitivePurpose purpose, double expectedSquared)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1, frame: purpose);
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true)], Poses(), long.MaxValue, token));

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(expectedSquared), evidence.ModelRestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(-(double)Residual, evidence.MaximumDistance);
    }

    /// <summary>
    ///     A writer's framing narrows the model's rest extent to the placements it shows, and the work counts only
    ///     those. Framing every placement keeps the rigid render copy's sqrt(14); leaving out the copy's node (7) leaves the
    ///     skinned triangle's sqrt(2) and three rigid vertices fewer, each counted once with one lane and no morph target (two
    ///     lane evaluations each, six in all). The predicate is asked once per render placement, before any pose. Controls:
    ///     the
    ///     collision copy never frames the model, even when the predicate admits everything, and it is never asked about; the
    ///     measured distance and the primitive's own extent do not depend on the framing.
    /// </summary>
    /// <param name="purpose">The rigid copy's declared purpose.</param>
    /// <param name="copyShown">Whether the predicate admits the rigid copy's node.</param>
    /// <param name="expectedSquared">The square of the expected model extent.</param>
    /// <param name="workSaved">How many fewer lane evaluations the framed measurement needs than the default one.</param>
    [Theory]
    [InlineData(ScenePrimitivePurpose.Render, true, 14.0, 0L)]
    [InlineData(ScenePrimitivePurpose.Render, false, 2.0, 6L)]
    [InlineData(ScenePrimitivePurpose.Collision, true, 2.0, 0L)]
    public void TheWritersFramingNarrowsTheModelExtent(ScenePrimitivePurpose purpose, bool copyShown,
        double expectedSquared,
        long workSaved)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1, frame: purpose);
        var replacement = new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true);
        var asked = new List<(int Node, int Primitive)>();
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(document, [replacement], Poses(), long.MaxValue,
            (node, primitive) =>
            {
                asked.Add((node, primitive));
                return copyShown || node != 7;
            }, token));

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(expectedSquared), evidence.ModelRestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(-(double)Residual, evidence.MaximumDistance);
        var expectedAsked = purpose == ScenePrimitivePurpose.Render ? new[] { (6, 0), (7, 0) } : new[] { (6, 0) };
        Assert.Equal(expectedAsked, asked.ToArray());
        Assert.Equal(SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count) - workSaved,
            SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count,
                (node, _) => copyShown || node != 7));
    }

    /// <summary>
    ///     An unused vertex a million units away is retained as source data but cannot enlarge the triangle
    ///     renderer's model frame or its work estimate. The rigid triangle still spans the same box with the skinned one.
    /// </summary>
    [Fact]
    public void UnusedVerticesDoNotEnlargeTheModelsFrame()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1, frame: ScenePrimitivePurpose.Render, frameFarVertex: true);
        var replacement = new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true);
        var evidence =
            Assert.Single(SceneSkinLaneDisplacement.Measure(document, [replacement], Poses(), long.MaxValue, token));
        var ordinary = Rig(1, frame: ScenePrimitivePurpose.Render);

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(14), evidence.ModelRestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(-(double)Residual, evidence.MaximumDistance);
        Assert.Equal(SceneSkinLaneDisplacement.Work(ordinary, [replacement], Poses().Count),
            SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count));
    }

    /// <summary>
    ///     A writer rendering authored faces can select their corners instead of triangles. The far vertex then
    ///     legitimately frames the model, and three extra rigid corners cost six evaluations. Selection is evaluated once
    ///     per admitted placement and reused for both the exact budget boundary and measurement.
    /// </summary>
    [Fact]
    public void WriterCornerSelectionControlsTheExtentAndBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1, frame: ScenePrimitivePurpose.Render, frameFarVertex: true);
        var replacement = new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true);
        var work = SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count, null,
            static primitive => primitive.Faces?.CornerIndices ?? primitive.Indices);
        Assert.Equal(SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count) + 6, work);
        var calls = 0;
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(document, [replacement], Poses(), work, null,
            primitive =>
            {
                calls++;
                return primitive.Faces?.CornerIndices ?? primitive.Indices;
            }, token));

        Assert.Equal(2, calls);
        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(1000002.0 * 1000002.0 + 5), evidence.ModelRestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(-(double)Residual, evidence.MaximumDistance);
        var refused = Assert.Single(SceneSkinLaneDisplacement.Measure(document, [replacement], Poses(), work - 1, null,
            static primitive => primitive.Faces?.CornerIndices ?? primitive.Indices, token));
        Assert.False(refused.IsMeasured);
        Assert.Contains("budget", refused.Failure, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The original default-token call and three-argument work method group remain usable, and legacy evidence
    ///     retains named construction and four-value deconstruction without claiming an unmeasured model extent.
    /// </summary>
    [Fact]
    public void LegacyCallsAndEvidenceRemainCompatible()
    {
        var document = Rig(1);
        IReadOnlyList<SceneSkinLaneReplacement> replacements = [new(0, 0, Lowered(document), [0], true)];
#pragma warning disable xUnit1051 // Verifies that the original default-token call remains unambiguous.
        var measured = Assert.Single(SceneSkinLaneDisplacement.Measure(document, replacements, Poses(), long.MaxValue));
#pragma warning restore xUnit1051
        Func<ModelDocument, IReadOnlyList<SceneSkinLaneReplacement>, int, long> estimate =
            SceneSkinLaneDisplacement.Work;
        Assert.True(measured.IsMeasured, measured.Failure);
        Assert.Equal(SceneSkinLaneDisplacement.Work(document, replacements, Poses().Count),
            estimate(document, replacements, Poses().Count));

        var legacy = new SceneSkinLaneEvidence(.125, 2, 3, null);
        var (distance, extent, count, failure) = legacy;
        Assert.Equal(.125, distance);
        Assert.Equal(2.0, extent);
        Assert.Equal(3, count);
        Assert.Null(failure);
        Assert.Null(legacy.ModelRestExtent);
        Assert.True(legacy.IsMeasured);
        Assert.False(new SceneSkinLaneEvidence(null, null, 0, "unmeasured").IsMeasured);
    }

    /// <summary>
    ///     A custom topology cannot read outside its primitive, and cancellation requested by its selector is
    ///     observed before any selected corner is read or any pose is evaluated.
    /// </summary>
    [Fact]
    public void FramingCornersAreValidatedAndCancelable()
    {
        var document = Rig(1);
        IReadOnlyList<SceneSkinLaneReplacement> replacements = [new(0, 0, Lowered(document), [0], true)];
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSkinLaneDisplacement.Measure(document, replacements,
            Poses(), long.MaxValue, null, static primitive => new[] { primitive.Vertices.Count },
            TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => SceneSkinLaneDisplacement.Measure(document, replacements,
            Poses(), long.MaxValue, null, primitive =>
            {
                cancellation.Cancel();
                return primitive.Indices;
            }, cancellation.Token));
    }

    /// <summary>
    ///     Each placement reaches the model's box through its own transform. A skinned node is placed by its palette
    ///     alone, so a scale of 3 on the skinned mesh's node leaves the model at the triangle's sqrt(2), where a reading
    ///     through the node's world matrix gives 3 sqrt(2). A rigid node is placed by its world matrix in row-vector order:
    ///     the
    ///     rigid copy turned a quarter turn about +Y at (2, 0, 2) sends its +X leg along -Z, so with the skinned triangle it
    ///     spans x 0..2, y 0..1 and z 0..2, extent exactly 3; a transposed rotation sends that leg along +Z (box 2 x 1 x 3)
    ///     and a
    ///     reading that ignored the rotation leaves it along +X (box 3 x 1 x 2), both sqrt(14). The rigs of the other tests
    ///     use
    ///     identity palettes and a translated rigid node only, so neither mistake shows there.
    /// </summary>
    /// <param name="meshScale">The skinned mesh node's uniform scale.</param>
    /// <param name="rotatedCopy">Adds the rigid render copy on the rotated node.</param>
    /// <param name="expectedSquared">The square of the expected model extent.</param>
    [Theory]
    [InlineData(3f, false, 2.0)]
    [InlineData(1f, true, 9.0)]
    public void TheModelExtentFollowsEachPlacementsTransform(float meshScale, bool rotatedCopy, double expectedSquared)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1, frame: rotatedCopy ? ScenePrimitivePurpose.Render : null,
            meshScale: meshScale, rotatedFrame: rotatedCopy);
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true)], Poses(), long.MaxValue, token));

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(expectedSquared), evidence.ModelRestExtent);
        Assert.Equal(Math.Sqrt(2), evidence.RestExtent);
        Assert.Equal(-(double)Residual, evidence.MaximumDistance);
    }

    /// <summary>
    ///     Control: the legacy evaluator refuses the document outright (a negative weight), so the measurement is
    ///     possible only through the pose proxy; and at the rest pose alone (the bind pose here) the distance is zero, so the
    ///     nonzero result above comes from the sampled clip poses.
    /// </summary>
    [Fact]
    public void TheEvaluatorRefusesSignedLanesAndTheRestPoseMeasuresZero()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));
        var rest = Assert.Single(SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true)], [new SceneSkinPoseSample(null, 0)],
            long.MaxValue, token));
        Assert.Equal(0.0, rest.MaximumDistance);
    }

    /// <summary>
    ///     A destination that divides by the stored sum and one that does not measure differently when the stored lanes
    ///     do not sum to one: doubled lanes divided by their sum land where the single lanes do; applied as stored they land
    ///     twice as far from the origin once joint z has moved.
    /// </summary>
    [Fact]
    public void TheDivisionIsTheDestinationsOwn()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1);
        var lowered = Lowered(document);
        var doubled = new SceneSkinInfluences(4, lowered.JointIndices,
            lowered.Weights.Select(static (weight, index) => index < 4 ? weight : 2 * weight));
        // Vertex 1 (lanes (a, 1)) is moved to joint z twice over: stored (z, 2), divided or not.
        var toZ = new SceneSkinInfluences(4, [0, 1, 2, 3, 3, 0, 0, 0, 0, 0, 0, 0],
            [W0, W1, W2, Residual, 2, 0, 0, 0, 1, 0, 0, 0]);
        var divided = SceneSkinLaneDisplacement.Measure(document, [new SceneSkinLaneReplacement(0, 0, toZ, [1], true)],
            Poses(), long.MaxValue, token)[0];
        var stored = SceneSkinLaneDisplacement.Measure(document, [new SceneSkinLaneReplacement(0, 0, toZ, [1], false)],
            Poses(), long.MaxValue, token)[0];
        // Divided: (1, 0, 0) + (1, 0, 0) at t = 2 against the source (1, 0, 0): distance 1. Stored: 2 (2, 0, 0) - (1, 0, 0) = 3.
        Assert.Equal(1.0, divided.MaximumDistance);
        Assert.Equal(3.0, stored.MaximumDistance);
        Assert.Equal(0.0, SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, doubled, [1], true)],
            Poses(), long.MaxValue, token)[0].MaximumDistance);
    }

    /// <summary>
    ///     Nothing is measured, and the reason is stated, for a document the pose proxy cannot take (absolute morph
    ///     positions) and for work above the caller's budget; a replacement that names a vertex outside the primitive is the
    ///     caller's error and throws.
    /// </summary>
    [Fact]
    public void UnmeasurableDocumentsAndBudgetsAreStatedAndBadInputThrows()
    {
        var token = TestContext.Current.CancellationToken;
        var absolute = Rig(1, true);
        var failed = Assert.Single(SceneSkinLaneDisplacement.Measure(absolute,
            [new SceneSkinLaneReplacement(0, 0, Lowered(absolute), [0], true)], Poses(), long.MaxValue, token));
        Assert.False(failed.IsMeasured);
        Assert.Null(failed.MaximumDistance);
        Assert.Contains("absolute", failed.Failure, StringComparison.Ordinal);

        var document = Rig(1);
        var replacement = new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true);
        Assert.True(SceneSkinLaneDisplacement.Work(document, [replacement], Poses().Count) > 0);
        var budget = Assert.Single(SceneSkinLaneDisplacement.Measure(document, [replacement], Poses(), 0, token));
        Assert.False(budget.IsMeasured);
        Assert.Contains("budget", budget.Failure, StringComparison.Ordinal);

        Assert.Throws<ArgumentException>(() => SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [3], true)], Poses(), long.MaxValue, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSkinLaneDisplacement.Measure(document,
            [replacement], [new SceneSkinPoseSample(1, 0)], long.MaxValue, token));
    }

    /// <summary>The rest pose and the clip at 0, 0.5, 1 and 2 s.</summary>
    private static IReadOnlyList<SceneSkinPoseSample> Poses()
    {
        return
        [
            new SceneSkinPoseSample(null, 0), new SceneSkinPoseSample(0, 0), new SceneSkinPoseSample(0, .5f),
            new SceneSkinPoseSample(0, 1), new SceneSkinPoseSample(0, 2)
        ];
    }

    /// <summary>The rig's lanes with vertex 0's signed lane written as zero and its static lanes rescaled to sum to one.</summary>
    private static SceneSkinInfluences Lowered(ModelDocument document)
    {
        var source = document.Meshes[0].Primitives[0].SkinInfluences!;
        var weights = source.Weights.ToArray();
        var positive = (double)W0 + W1 + W2;
        weights[0] = (float)(W0 / positive);
        weights[1] = (float)(W1 / positive);
        weights[2] = (float)(W2 / positive);
        weights[3] = 0;
        return new SceneSkinInfluences(4, source.JointIndices, weights);
    }

    /// <summary>Builds the rig (see the type remarks).</summary>
    /// <param name="lever">Joint z's and joint y's travel.</param>
    /// <param name="absoluteMorph">Adds an absolute morph target, which the legacy evaluator does not take.</param>
    /// <param name="frame">
    ///     When set, adds a rigid copy of the triangle with this purpose, placed by an unskinned node
    ///     translated to (2, 0, 2).
    /// </param>
    /// <param name="meshScale">The uniform scale of the skinned mesh's own node, which skinning ignores.</param>
    /// <param name="rotatedFrame">
    ///     Also turns the rigid copy's node a quarter turn about +Y (its +X axis onto -Z), as an
    ///     exact matrix.
    /// </param>
    /// <param name="frameFarVertex">
    ///     Adds a far vertex to the rigid mesh, unused by its triangles but used by its
    ///     separately authored second face.
    /// </param>
    private static ModelDocument Rig(float lever, bool absoluteMorph = false, ScenePrimitivePurpose? frame = null,
        float meshScale = 1, bool rotatedFrame = false, bool frameFarVertex = false)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var influences = new SceneSkinInfluences(4, [0, 1, 2, 3, 0, 0, 0, 0, 0, 0, 0, 0],
            [W0, W1, W2, Residual, 1, 0, 0, 0, 1, 0, 0, 0]);
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2], skinInfluences: influences,
            morphTargets: absoluteMorph
                ? new[]
                {
                    new SceneMorphTarget("absolute", [], absolutePositions: vertices.Select(static v => v.Position))
                }
                : null);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var nodes = new List<SceneNode>
        {
            new("root", identity, frame is null ? RigChildren : RigChildrenWithFrame),
            new("a", identity), new("b", identity), new("c", identity), new("z", identity), new("y", identity),
            new("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(meshScale)), meshIndex: 0,
                skinIndex: 0)
        };
        var meshes = new List<SceneMesh> { new("mesh", [primitive]) };
        if (frame is { } purpose)
        {
            // Row vectors: +X maps to row 1 (0, 0, -1), +Y to row 2, +Z to row 3 (1, 0, 0), then the translation row.
            nodes.Add(rotatedFrame
                ? new SceneNode("frame", new Matrix4x4(0, 0, -1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 2, 0, 2, 1), meshIndex: 1)
                : new SceneNode("frame", new SceneTrs(new Vector3(2, 0, 2), Quaternion.Identity, Vector3.One),
                    meshIndex: 1));
            var frameVertices = frameFarVertex
                ? [.. vertices, new SceneVertex(new Vector3(1000000, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)]
                : vertices;
            meshes.Add(new SceneMesh("frame", [
                new ScenePrimitive("rigid", frameVertices, [0, 1, 2])
                {
                    Purpose = purpose,
                    Faces = frameFarVertex ? new SceneFaceList([3, 3], [0, 1, 2, 0, 2, 3]) : null
                }
            ]));
        }

        var clip = new SceneAnimation("move", [], transformTracks:
        [
            new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0]),
            new SceneTransformTrack(5, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 0, lever, 0])
        ], durationSeconds: 2);
        var skin = new SceneSkin("skin", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.Identity, 5), 0);
        return new ModelDocument("fixture", "signed lanes", [new SceneDefinition("scene", [0])], nodes,
            meshes, animations: [clip], skins: [skin], units: new SceneUnits(1, SceneValueProvenance.Authored));
    }
}
