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

    /// <summary>
    ///     Combining a point with its unchanged inverse bind reduces cancellation width while retaining real source
    ///     samples.
    /// </summary>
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

    /// <summary>A sole stored unit contribution keeps only the native palette and point losses, in every original slot.</summary>
    /// <param name="activeSlot">The unchanged slot carrying the one full source byte.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SoleUnitSlotRetainsOnlyPaletteAndPointAllowance(int activeSlot)
    {
        var pose = TranslationPose(1.25f, 1.5f);
        var weights = new byte[4];
        weights[activeSlot] = 255;
        var errors = AdmittedReferenceErrors(pose, Vector3.Zero, weights);
        // In this binade a Float32 half-ULP is 2^-24. The native palette translation has two
        // rounded additions and the point has three. Binary64/outward slack is far below .1
        // half-ULP. Charging the weight and two zero reductions would require eight, not five.
        const double halfUlp = 1d / 16777216;
        foreach (var error in errors)
        {
            Assert.InRange(error, 4.9 * halfUlp, 5.1 * halfUlp);
        }

        AssertTranslationSamples(pose, Vector3.Zero, weights, 1.25f, 1.5f);
    }

    /// <summary>The identity proof retains gradual underflow and numerical zero without rewriting stored input signs.</summary>
    /// <param name="activeSlot">The original full-weight slot, including both sides of each reduction pair.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SoleUnitSlotEnclosesSubnormalAndSignedZeroInputs(int activeSlot)
    {
        var token = TestContext.Current.CancellationToken;
        var pose = TranslationPose(0, 0);
        var sourceBefore = Snapshot(pose);
        var weights = new byte[4];
        weights[activeSlot] = 255;
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        var position = new Vector3(float.Epsilon, negativeZero, -float.Epsilon);
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(position, SameJoint, weights, pose, 0, result, token);
        var actual = SceneGranny2SkinMath.TransformPosition(position, SameJoint, weights, [Matrix4x4.Identity], token);
        int[] expectedBits = [1, 0, int.MinValue + 1];
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(expectedBits[axis], BitConverter.SingleToInt32Bits(actual[axis]));
            Assert.Equal(actual[axis], result[axis].Low);
            Assert.Equal(actual[axis], result[axis].High);
        }

        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(position.Y));
        Assert.Equal(Bound.Exact(94), result[3]);
        AssertEndpointBits(sourceBefore, Snapshot(pose));
    }

    /// <summary>Nonunit, multiple-unit and all-zero inputs retain their own native weight and pair-reduction obligations.</summary>
    /// <param name="firstWeight">The original byte in the first reduction pair.</param>
    /// <param name="thirdWeight">The original byte in the second reduction pair.</param>
    /// <param name="minimumError">An independent lower threshold separating the retained operation budget.</param>
    /// <param name="maximumError">A conservative upper threshold including binary64/outward slack.</param>
    [Theory]
    [InlineData(128, 0, 7.5 / 33554432, 8.5 / 33554432)]
    [InlineData(255, 255, 13.5 / 16777216, 14.5 / 16777216)]
    [InlineData(0, 0, 0, 1e-40)]
    public void OtherWeightsRetainNativeReductionAllowance(byte firstWeight, byte thirdWeight,
        double minimumError, double maximumError)
    {
        var pose = TranslationPose(1.25f, 1.5f);
        byte[] weights = [firstWeight, 0, thirdWeight, 0];
        var errors = AdmittedReferenceErrors(pose, Vector3.Zero, weights);
        // Byte 128 scales the five incoming half-ULPs by its stored weight, then still
        // needs the weight store and both reductions: about 8.02 output half-ULPs.
        // Two unit contributions retain five each, one store per pair, and a final store
        // in the next binade: fourteen input half-ULPs. Zero weights remain numerical zero.
        foreach (var error in errors)
        {
            Assert.InRange(error, minimumError, maximumError);
        }

        AssertTranslationSamples(pose, Vector3.Zero, weights, 1.25f, 1.5f);
    }

    /// <summary>
    ///     Separate duplicate contributions, a zero slot and nonnormalized source bytes retain the native two-pair
    ///     result.
    /// </summary>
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
        {
            Assert.True(result[axis].High - result[axis].Low < (baseline[axis].High - baseline[axis].Low) * .1);
        }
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

    /// <summary>
    ///     Unsupported palette construction keeps the entire existing enclosure without partially refining selected
    ///     slots.
    /// </summary>
    /// <param name="native">Whether the joint retains a typed native frame.</param>
    /// <param name="scaleShear">Whether its current frame selects the distinct x87 palette branch.</param>
    /// <param name="jointLocal">Whether the skin explicitly omits inverse binds.</param>
    /// <param name="mixedNative">Whether just the second joint uses ordinary composition.</param>
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, true)]
    public void UnsupportedPalettePoliciesRetainOriginalEnclosure(bool native, bool scaleShear, bool jointLocal,
        bool mixedNative)
    {
        var evaluator = CreateEvaluator(SceneGranny2Precision.Pc53, native, scaleShear, jointLocal, mixedNative);
        var pose = Enclose(evaluator, 0, 1);
        var indices = mixedNative ? ZeroPolicyJoint : DuplicateJoints;
        var weights = mixedNative ? SingleWeight : RawWeights;
        var result = Refined(pose, indices, weights);
        AssertEndpointBits(Original(pose, indices, weights), result);
        AssertSamples(evaluator, pose, indices, weights, result);
    }

    /// <summary>
    ///     Successful refinement and refused requests never mutate the immutable source pose or partially publish result
    ///     lanes.
    /// </summary>
    [Fact]
    public void ValidationAndCancellationRetainCallerAndSourceState()
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(CreateEvaluator(SceneGranny2Precision.Pc53), 0, 1);
        var sourceBefore = Snapshot(pose);
        Refined(pose, DuplicateJoints, RawWeights);
        Refined(pose, SameJoint, SingleWeight);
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

    /// <summary>Neither zero weights nor the sole-unit identity can excuse an overflowing original point intermediate.</summary>
    /// <param name="unitWeight">Whether the optional identity would otherwise recognize the source bytes.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalDomainFailurePrecedesPointRefinement(bool unitWeight)
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(CreateEvaluator(SceneGranny2Precision.Pc53), 0, 1);
        var sourceBefore = Snapshot(pose);
        var position = new Vector3(float.MaxValue, 0, 0);
        var weights = unitWeight ? SingleWeight : ZeroWeights;
        var original = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            position, SameJoint, weights, pose.SkinMatrices[0], original, token));
        var result = Sentinels();
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            position, SameJoint, weights, pose, 0, result, token));
        AssertEndpointBits(Sentinels(), original);
        AssertEndpointBits(original, result);
        AssertEndpointBits(sourceBefore, Snapshot(pose));
    }

    /// <summary>Builds a complete native pose from a translation box and unchanged identity inverse bind.</summary>
    /// <param name="low">Inclusive stored translation minimum in every axis.</param>
    /// <param name="high">Inclusive stored translation maximum in every axis.</param>
    /// <returns>Admitted native local, world and palette ranges over a nonsingleton query window.</returns>
    private static SceneSourcePoseEnclosure TranslationPose(float low, float high)
    {
        var token = TestContext.Current.CancellationToken;
        var frame = new SceneGranny2Frame(new SceneGrannySrt(new Vector3(low), Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53);
        var lanes = SceneGranny2FrameBounds.FromFrame(frame, token).Lanes.ToArray();
        for (var axis = 0; axis < 3; axis++)
        {
            lanes[axis] = Bound.FromBounds(low, high);
        }

        var bounds = new SceneGranny2FrameBounds(lanes, frame.Components, frame.Precision);
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var local = SceneGranny2TransformBounds.BuildLocalComposite(bounds, token);
        var world = SceneGranny2TransformBounds.ComposeWorld(bounds, identity, token);
        var skin = SceneGranny2TransformBounds.ComposeSkinMatrix(Matrix4x4.Identity, world,
            frame.Components, frame.Precision, token);
        var document = new ModelDocument("fixture", "stored translation identities",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("native", frame)], [], skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        return new SceneSourcePoseEnclosure(document, null, 0, 1, [local], [world], [[skin]], [bounds], new[] { -1 });
    }

    /// <summary>Admits the full native kernel before measuring its optional reference-error enclosure.</summary>
    /// <param name="pose">Complete original source evidence.</param>
    /// <param name="position">Unchanged stored point.</param>
    /// <param name="weights">All four original source bytes.</param>
    /// <returns>Three independently published arithmetic bounds.</returns>
    private static double[] AdmittedReferenceErrors(SceneSourcePoseEnclosure pose, Vector3 position, byte[] weights)
    {
        var token = TestContext.Current.CancellationToken;
        SceneGranny2SkinBounds.TransformPositionDefined(position, SameJoint, weights, pose.SkinMatrices[0], Sentinels(),
            token);
        var errors = new double[3];
        Assert.True(
            SceneGranny2SkinImages.TryEncloseReferenceErrors(position, SameJoint, weights, pose, 0, errors, token));
        return errors;
    }

    /// <summary>Checks published source bounds against the independent native world, palette and skin kernels.</summary>
    /// <param name="pose">Complete original native translation enclosure.</param>
    /// <param name="position">Original stored point.</param>
    /// <param name="weights">Original ordered source bytes.</param>
    /// <param name="low">First stored translation.</param>
    /// <param name="high">Last stored translation.</param>
    private static void AssertTranslationSamples(SceneSourcePoseEnclosure pose, Vector3 position, byte[] weights,
        float low, float high)
    {
        var token = TestContext.Current.CancellationToken;
        var sourceBefore = Snapshot(pose);
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(position, SameJoint, weights, pose, 0, result, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var translation = low + (high - low) * (sample / 16f);
            var frame = new SceneGrannySrt(new Vector3(translation), Quaternion.Identity, Matrix4x4.Identity);
            var world = SceneGranny2TransformMath.ComposeWorld(frame, Matrix4x4.Identity,
                SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53, token);
            var palette = SceneGranny2TransformMath.ComposeSkinMatrix(Matrix4x4.Identity, world,
                SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53, token);
            var actual = SceneGranny2SkinMath.TransformPosition(position, SameJoint, weights, [palette], token);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(actual[axis], result[axis].Low, result[axis].High);
            }
        }

        Assert.Equal(Bound.Exact(94), result[3]);
        AssertEndpointBits(sourceBefore, Snapshot(pose));
    }

    /// <summary>Creates a varying ordinary parent and two native joints with authored inverse binds near the test position.</summary>
    /// <param name="precision">The native frame arithmetic policy.</param>
    /// <param name="native">Retains typed frames when true.</param>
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
        Matrix4x4[] inverse = jointLocal
            ? []
            : [Matrix4x4.CreateTranslation(-1000, 500, -64), Matrix4x4.CreateTranslation(-999.75f, 499.5f, -64.5f)];
        var skin = new SceneSkin("original skin", [1, 2], inverse, 0)
        {
            BindMode = jointLocal ? SceneSkinBindMode.JointLocalIdentity : SceneSkinBindMode.InverseBind
        };
        var document = new ModelDocument("fixture", "inverse bind point", [new SceneDefinition("scene", [0])], nodes,
            [],
            animations:
            [
                new SceneAnimation("parent motion", [], matrixTracks:
                    [new SceneMatrixTrack(0, [0, 1], [First, Last], SceneMatrixInterpolation.LinearClamped)])
            ], skins: [skin]);
        return ScenePoseEvaluator.CreateSourceSpace(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Uses the public source producer and an explicit ordinary-node envelope for the unchanged parent track.</summary>
    /// <param name="evaluator">The original validated source evaluator.</param>
    /// <param name="first">Inclusive start time.</param>
    /// <param name="last">Inclusive stop time.</param>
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
        {
            lanes[lane] = Bound.FromBounds(Math.Min(start[lane / 4, lane % 4], stop[lane / 4, lane % 4]),
                Math.Max(start[lane / 4, lane % 4], stop[lane / 4, lane % 4]));
        }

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
    /// <param name="pose">Original complete pose evidence.</param>
    /// <param name="indices">Four ordered palette identities.</param>
    /// <param name="weights">Four original bytes.</param>
    /// <returns>The three result lanes and retained trailing sentinel.</returns>
    private static Bound[] Original(SceneSourcePoseEnclosure pose, int[] indices, byte[] weights)
    {
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(Position, indices, weights, pose.SkinMatrices[0], result,
            TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Runs the pose-aware entry with the same immutable source and original slots.</summary>
    /// <param name="pose">Original complete pose evidence.</param>
    /// <param name="indices">Four ordered palette identities.</param>
    /// <param name="weights">Four original bytes.</param>
    /// <returns>The contracted lanes and retained trailing sentinel.</returns>
    private static Bound[] Refined(SceneSourcePoseEnclosure pose, int[] indices, byte[] weights)
    {
        var result = Sentinels();
        SceneGranny2SkinBounds.TransformPositionDefined(Position, indices, weights, pose, 0, result,
            TestContext.Current.CancellationToken);
        return result;
    }

    /// <summary>Samples the actual original hierarchy and skin kernel independently of the range arithmetic.</summary>
    /// <param name="evaluator">Original source evaluator.</param>
    /// <param name="pose">The admitted source time window.</param>
    /// <param name="indices">Original ordered slots.</param>
    /// <param name="weights">Original unnormalized byte weights.</param>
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
            var actual = SceneGranny2SkinMath.TransformPosition(Position, indices, weights,
                workspace.GetSkinMatrices(0).Span, token);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(actual[axis], bounds[axis].Low, bounds[axis].High);
            }
        }
    }

    /// <summary>
    ///     Copies every published matrix component so successful and failed calls can prove they leave source evidence
    ///     unchanged.
    /// </summary>
    /// <param name="pose">The caller-owned immutable source enclosure.</param>
    /// <returns>All published matrix lanes in stable order.</returns>
    private static Bound[] Snapshot(SceneSourcePoseEnclosure pose)
    {
        return pose.LocalMatrices.Concat(pose.WorldMatrices).Concat(pose.SkinMatrices.SelectMany(palette => palette))
            .SelectMany(matrix => matrix.Components).ToArray();
    }

    /// <summary>Allocates distinct result sentinels, including one lane beyond the required three.</summary>
    /// <returns>The unchanged values expected after refusal and for the unused trailing lane.</returns>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(91), Bound.Exact(92), Bound.Exact(93), Bound.Exact(94)];
    }

    /// <summary>Checks exact lower and upper endpoint bits without treating signed zero as interchangeable.</summary>
    /// <param name="expected">Retained original endpoint values.</param>
    /// <param name="actual">The result after the tested operation.</param>
    private static void AssertEndpointBits(Bound[] expected, Bound[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var lane = 0; lane < expected.Length; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }
}
