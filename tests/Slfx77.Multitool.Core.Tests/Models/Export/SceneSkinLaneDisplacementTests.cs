// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the skinned displacement a writer's replacement lanes cause against analytic values on a rig whose
/// answer is known in closed form, with controls that fail when the measurement ignores the lever, the pose, the division
/// or the proxy.</summary>
/// <remarks>The rig: joints a, b, c at the origin, joint z translated along +X from 0 to <c>lever</c> over [0, 2] s, joint y
/// along +Y the same way, identity inverse binds. Vertex 0 sits at the origin with the three stored binary16 weights of
/// the X360 nv_ncr_flag's vertex 44 on a, b, c and the engine's derived lane r = 1 - ((w0 + w1) + w2) = -3 * 2^-13 on z,
/// so the source position is r (lever t / 2, 0, 0) and dropping r (rescaling the static lanes) leaves the origin: the
/// distance is exactly |r| lever at t = 2, an exact binary64 product.</remarks>
public sealed class SceneSkinLaneDisplacementTests
{
    private const float W0 = 0.55859375f;
    private const float W1 = 0.31884765625f;
    private const float W2 = 0.1229248046875f;
    private const float Residual = -0.0003662109375f;

    /// <summary>The vector's own arithmetic: the Float32 sum of the three halves exceeds one by exactly 3 * 2^-13, so the
    /// engine lane is negative; the stored reading (slot 3 = 0) sums to 1.0003662109375 (the control the reader test
    /// also uses), and the signed lanes sum to exactly one.</summary>
    [Fact]
    public void TheVectorIsTheFlagsVertex44()
    {
        var sum = W0 + W1 + W2;
        Assert.Equal(1.0003662109375f, sum);
        Assert.Equal(Residual, 1f - (W0 + W1 + W2));
        Assert.Equal(1.0003662109375, (double)W0 + W1 + W2);
        Assert.Equal(1.0, (double)W0 + W1 + W2 + Residual);
    }

    /// <summary>The distance is the dropped weight times the lever, and scales with the lever: 100 units away the same
    /// lanes measure exactly 100 times farther (a bound that tracked a constant, not the geometry, would fail).</summary>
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
        Assert.Equal(Poses().Count, evidence.PoseCount);
    }

    /// <summary>Control: the legacy evaluator refuses the document outright (a negative weight), so the measurement is
    /// possible only through the pose proxy; and at the rest pose alone (the bind pose here) the distance is zero, so the
    /// nonzero result above comes from the sampled clip poses.</summary>
    [Fact]
    public void TheEvaluatorRefusesSignedLanesAndTheRestPoseMeasuresZero()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Rig(1);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));
        var rest = Assert.Single(SceneSkinLaneDisplacement.Measure(document,
            [new SceneSkinLaneReplacement(0, 0, Lowered(document), [0], true)], [new SceneSkinPoseSample(null, 0)], long.MaxValue, token));
        Assert.Equal(0.0, rest.MaximumDistance);
    }

    /// <summary>A destination that divides by the stored sum and one that does not measure differently when the stored lanes
    /// do not sum to one: doubled lanes divided by their sum land where the single lanes do; applied as stored they land
    /// twice as far from the origin once joint z has moved.</summary>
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
        Assert.Equal(0.0, SceneSkinLaneDisplacement.Measure(document, [new SceneSkinLaneReplacement(0, 0, doubled, [1], true)],
            Poses(), long.MaxValue, token)[0].MaximumDistance);
    }

    /// <summary>Nothing is measured, and the reason is stated, for a document the pose proxy cannot take (absolute morph
    /// positions) and for work above the caller's budget; a replacement that names a vertex outside the primitive is the
    /// caller's error and throws.</summary>
    [Fact]
    public void UnmeasurableDocumentsAndBudgetsAreStatedAndBadInputThrows()
    {
        var token = TestContext.Current.CancellationToken;
        var absolute = Rig(1, absoluteMorph: true);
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
    private static IReadOnlyList<SceneSkinPoseSample> Poses() =>
        [new(null, 0), new(0, 0), new(0, .5f), new(0, 1), new(0, 2)];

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
    private static ModelDocument Rig(float lever, bool absoluteMorph = false)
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
                ? new[] { new SceneMorphTarget("absolute", [], absolutePositions: vertices.Select(static v => v.Position)) }
                : null);
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes =
        [
            new("root", identity, children: [1, 2, 3, 4, 5, 6]),
            new("a", identity), new("b", identity), new("c", identity), new("z", identity), new("y", identity),
            new("mesh", identity, meshIndex: 0, skinIndex: 0)
        ];
        var clip = new SceneAnimation("move", [], transformTracks:
        [
            new SceneTransformTrack(4, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, lever, 0, 0]),
            new SceneTransformTrack(5, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 0, lever, 0])
        ], durationSeconds: 2);
        var skin = new SceneSkin("skin", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.Identity, 5), skeletonRootNodeIndex: 0);
        return new ModelDocument("fixture", "signed lanes", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("mesh", [primitive])], animations: [clip], skins: [skin], units: new SceneUnits(1, SceneValueProvenance.Authored));
    }
}
