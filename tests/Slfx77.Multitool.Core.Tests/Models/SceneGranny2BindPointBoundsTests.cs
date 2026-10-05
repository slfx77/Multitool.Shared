// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source-pose-aware position ranges against the original stored palette and native skin sampler.</summary>
public sealed class SceneGranny2BindPointBoundsTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly int[] DuplicateJoints = [1, 0, 1, 0];
    private static readonly int[] ZeroPolicyJoint = [0, 1, 0, 0];
    private static readonly int[] InvalidZeroSlot = [0, 2, 0, 0];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly byte[] RawWeights = [23, 0, 151, 41];
    private static readonly byte[] ZeroWeights = [0, 0, 0, 0];
    private static readonly Vector3 Position = new(1000.25f, -500.5f, 64.125f);
    private static readonly Matrix4x4 First = new(
        1, .25f, -.5f, 0, -.75f, 1.5f, .125f, 0, .5f, -.25f, 2, 0, 7, -3, 5, 1);
    private static readonly Matrix4x4 Last = new(
        1.25f, .5f, -.25f, 0, -.5f, 1.25f, .375f, 0, .25f, -.5f, 1.75f, 0, 7, -3, 5, 1);

    /// <summary>Combining a point with its unchanged inverse bind reduces cancellation width while retaining real source samples.</summary>
    /// <param name="precision">The native frame's retained precision; its palette uses the SSE branch in both cases.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NearBindOriginContractsCompletePositionRanges(SceneGranny2Precision precision)
    {
        var evaluator = CreateEvaluator(precision);
        var pose = Enclose(evaluator, 0, 1);
        var baseline = Original(pose, SameJoint, SingleWeight);
        var result = Refined(pose, SameJoint, SingleWeight);
        for (var axis = 0; axis < 3; axis++)
        {
            var originalWidth = baseline[axis].High - baseline[axis].Low;
            Assert.True(originalWidth > 100);
            Assert.True(result[axis].High - result[axis].Low < originalWidth * .1);
            Assert.InRange(result[axis].Low, baseline[axis].Low, baseline[axis].High);
            Assert.InRange(result[axis].High, baseline[axis].Low, baseline[axis].High);
        }
        AssertSamples(evaluator, pose, SameJoint, SingleWeight, result);
        Assert.Equal(Bound.Exact(94), result[3]);
    }

    /// <summary>Separate duplicate contributions, a zero slot and nonnormalized source bytes retain the native two-pair result.</summary>
    /// <param name="precision">The original frame precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void DuplicateAndZeroSlotsRetainOriginalWeightArithmetic(SceneGranny2Precision precision)
    {
        var evaluator = CreateEvaluator(precision);
        var pose = Enclose(evaluator, .125f, .875f);
        var result = Refined(pose, DuplicateJoints, RawWeights);
        AssertSamples(evaluator, pose, DuplicateJoints, RawWeights, result);
        var baseline = Original(pose, DuplicateJoints, RawWeights);
        for (var axis = 0; axis < 3; axis++)
            Assert.True(result[axis].High - result[axis].Low < (baseline[axis].High - baseline[axis].Low) * .1);
    }

    /// <summary>A singleton continues through the unchanged original graph and preserves both endpoint bits.</summary>
    /// <param name="precision">The native frame precision retained by the original pose.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SingletonRetainsOriginalStoredEndpointBits(SceneGranny2Precision precision)
    {
        var evaluator = CreateEvaluator(precision);
        var pose = Enclose(evaluator, .375f, .375f);
        var original = Original(pose, DuplicateJoints, RawWeights);
        var result = Refined(pose, DuplicateJoints, RawWeights);
        AssertEndpointBits(original, result);
        AssertSamples(evaluator, pose, DuplicateJoints, RawWeights, result);
    }

    /// <summary>Unsupported palette construction keeps the entire existing enclosure without partially refining selected slots.</summary>
    /// <param name="native">Whether the joint retains a typed native frame.</param>
    /// <param name="scaleShear">Whether its current frame selects the distinct x87 palette branch.</param>
    /// <param name="jointLocal">Whether the skin explicitly omits inverse binds.</param>
    /// <param name="mixedNative">Whether just the second joint uses ordinary composition.</param>
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    public void UnsupportedPalettePoliciesRetainOriginalEnclosure(bool native, bool scaleShear, bool jointLocal, bool mixedNative)
    {
        var evaluator = CreateEvaluator(SceneGranny2Precision.Pc53, native, scaleShear, jointLocal, mixedNative);
        var pose = Enclose(evaluator, 0, 1);
        var indices = mixedNative ? ZeroPolicyJoint : DuplicateJoints;
        var weights = mixedNative ? SingleWeight : RawWeights;
        var result = Refined(pose, indices, weights);
        AssertEndpointBits(Original(pose, indices, weights), result);
        AssertSamples(evaluator, pose, indices, weights, result);
    }

    /// <summary>Successful refinement and refused requests never mutate the immutable source pose or partially publish result lanes.</summary>
    [Fact]
    public void ValidationAndCancellationRetainCallerAndSourceState()
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(CreateEvaluator(SceneGranny2Precision.Pc53), 0, 1);
        var sourceBefore = Snapshot(pose);
        Refined(pose, DuplicateJoints, RawWeights);
        var result = Sentinels();
        Assert.Throws<ArgumentNullException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, SameJoint, SingleWeight, null!, 0, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, SameJoint, SingleWeight, pose, -1, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, SameJoint, SingleWeight, pose, 1, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, InvalidZeroSlot, SingleWeight, pose, 0, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, [], SingleWeight, pose, 0, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, SameJoint, [], pose, 0, result, token));
        Assert.Throws<ArgumentException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            Position, SameJoint, SingleWeight, pose, 0, result.AsSpan(0, 2), token));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2SkinBounds.TransformPositionDefined(Position, SameJoint, SingleWeight,
                pose, 0, result, canceled.Token)).CancellationToken);
        AssertEndpointBits(Sentinels(), result);
        AssertEndpointBits(sourceBefore, Snapshot(pose));
    }

    /// <summary>Zero weights cannot excuse a stored-palette intermediate overflow before the optional contraction.</summary>
    [Fact]
    public void OriginalDomainFailurePrecedesPointRefinement()
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(CreateEvaluator(SceneGranny2Precision.Pc53), 0, 1);
        var sourceBefore = Snapshot(pose);
        var position = new Vector3(float.MaxValue, 0, 0);
        var original = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            position, SameJoint, ZeroWeights, pose.SkinMatrices[0], original, token));
        var result = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            position, SameJoint, ZeroWeights, pose, 0, result, token));
        AssertEndpointBits(Sentinels(), original);
        AssertEndpointBits(original, result);
        AssertEndpointBits(sourceBefore, Snapshot(pose));
    }

    /// <summary>Creates a varying ordinary parent and two native joints with authored inverse binds near the test position.</summary>
    /// <param name="precision">The native frame arithmetic policy.</param><param name="native">Retains typed frames when true.</param>
    /// <param name="scaleShear">Selects the x87 inverse-bind branch when true.</param>
    /// <param name="jointLocal">Selects explicitly absent inverse binds when true.</param>
    /// <param name="mixedNative">Leaves the second joint ordinary while retaining the first joint's selected policy.</param>
    /// <returns>The original source-space evaluator, including its unchanged document and animation.</returns>
    private static ScenePoseEvaluator CreateEvaluator(SceneGranny2Precision precision, bool native = true,
        bool scaleShear = false, bool jointLocal = false, bool mixedNative = false)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity,
            scaleShear ? SceneGranny2TransformComponents.ScaleShear : SceneGranny2TransformComponents.None, precision);
        SceneNode[] nodes =
        [
            new("parent", First, [1, 2]),
            native ? new SceneNode("joint one", frame) : new SceneNode("joint one", Matrix4x4.Identity),
            native && !mixedNative ? new SceneNode("joint two", frame) : new SceneNode("joint two", Matrix4x4.Identity)
        ];
        Matrix4x4[] inverse = jointLocal ? [] :
            [Matrix4x4.CreateTranslation(-1000, 500, -64), Matrix4x4.CreateTranslation(-999.75f, 499.5f, -64.5f)];
        var skin = new SceneSkin("original skin", [1, 2], inverse, 0)
        {
            BindMode = jointLocal ? SceneSkinBindMode.JointLocalIdentity : SceneSkinBindMode.InverseBind
        };
        var document = new ModelDocument("fixture", "inverse bind point", [new SceneDefinition("scene", [0])], nodes, [],
            animations: [new SceneAnimation("parent motion", [], matrixTracks:
                [new SceneMatrixTrack(0, [0, 1], [First, Last], SceneMatrixInterpolation.LinearClamped)])], skins: [skin]);
        return ScenePoseEvaluator.CreateSourceSpace(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Uses the public source producer and an explicit ordinary-node envelope for the unchanged parent track.</summary>
    /// <param name="evaluator">The original validated source evaluator.</param>
    /// <param name="first">Inclusive start time.</param><param name="last">Inclusive stop time.</param>
    /// <returns>The immutable original-source pose enclosure.</returns>
    private static SceneSourcePoseEnclosure Enclose(ScenePoseEvaluator evaluator, float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(workspace, 0, first, token);
        var start = workspace.LocalMatrices.Span[0];
        evaluator.EvaluateClip(workspace, 0, last, token);
        var stop = workspace.LocalMatrices.Span[0];
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
            lanes[lane] = Bound.FromBounds(Math.Min(start[lane / 4, lane % 4], stop[lane / 4, lane % 4]),
                Math.Max(start[lane / 4, lane % 4], stop[lane / 4, lane % 4]));
        var ordinary = new SceneAffineMatrixEnvelope(lanes);
        return SceneSourcePoseBounds.Enclose(evaluator, 0, first, last, (node, startTime, stopTime) =>
        {
            Assert.Equal(0, node);
            Assert.Equal(first, startTime);
            Assert.Equal(last, stopTime);
            return ordinary;
        }, cancellationToken: token);
    }

    /// <summary>Runs the existing complete stored-palette entry without supplying source-pose correlation.</summary>
    /// <param name="pose">Original complete pose evidence.</param><param name="indices">Four ordered palette identities.</param>
    /// <param name="weights">Four original bytes.</param><returns>The three result lanes and retained trailing sentinel.</returns>
    private static Bound[] Original(SceneSourcePoseEnclosure pose, int[] indices, byte[] weights)
    {
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(Position, indices, weights, pose.SkinMatrices[0], result,
            TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Runs the pose-aware entry with the same immutable source and original slots.</summary>
    /// <param name="pose">Original complete pose evidence.</param><param name="indices">Four ordered palette identities.</param>
    /// <param name="weights">Four original bytes.</param><returns>The contracted lanes and retained trailing sentinel.</returns>
    private static Bound[] Refined(SceneSourcePoseEnclosure pose, int[] indices, byte[] weights)
    {
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(Position, indices, weights, pose, 0, result,
            TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Samples the actual original hierarchy and skin kernel independently of the range arithmetic.</summary>
    /// <param name="evaluator">Original source evaluator.</param><param name="pose">The admitted source time window.</param>
    /// <param name="indices">Original ordered slots.</param><param name="weights">Original unnormalized byte weights.</param>
    /// <param name="bounds">Published ranges that must enclose every actual sample.</param>
    private static void AssertSamples(ScenePoseEvaluator evaluator, SceneSourcePoseEnclosure pose,
        int[] indices, byte[] weights, Bound[] bounds)
    {
        var token = TestContext.Current.CancellationToken;
        var workspace = evaluator.CreateWorkspace(0, token);
        for (var index = 0; index <= 16; index++)
        {
            var time = pose.StartSeconds + (pose.StopSeconds - pose.StartSeconds) * (index / 16f);
            evaluator.EvaluateClip(workspace, 0, time, token);
            var actual = SceneGranny2SkinMath.TransformPosition(Position, indices, weights, workspace.GetSkinMatrices(0).Span, token);
            for (var axis = 0; axis < 3; axis++) Assert.InRange((double)actual[axis], bounds[axis].Low, bounds[axis].High);
        }
    }

    /// <summary>Copies every published matrix component so successful and failed calls can prove they leave source evidence unchanged.</summary>
    /// <param name="pose">The caller-owned immutable source enclosure.</param><returns>All published matrix lanes in stable order.</returns>
    private static Bound[] Snapshot(SceneSourcePoseEnclosure pose) =>
        pose.LocalMatrices.Concat(pose.WorldMatrices).Concat(pose.SkinMatrices.SelectMany(palette => palette))
            .SelectMany(matrix => matrix.Components).ToArray();

    /// <summary>Allocates distinct result sentinels, including one lane beyond the required three.</summary>
    /// <returns>The unchanged values expected after refusal and for the unused trailing lane.</returns>
    private static Bound[] Sentinels() => [Bound.Exact(91), Bound.Exact(92), Bound.Exact(93), Bound.Exact(94)];

    /// <summary>Checks exact lower and upper endpoint bits without treating signed zero as interchangeable.</summary>
    /// <param name="expected">Retained original endpoint values.</param><param name="actual">The result after the tested operation.</param>
    private static void AssertEndpointBits(Bound[] expected, Bound[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low), BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High), BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }
}
