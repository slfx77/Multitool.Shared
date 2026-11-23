// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded native hierarchy point contraction against the original evaluator's stored world matrices.</summary>
public sealed class SceneGranny2WorldPointBoundsTests
{
    private static readonly Matrix4x4 First = new(
        1, .25f, -.5f, 0, -.75f, 1.5f, .125f, 0, .5f, -.25f, 2, 0, 7, -3, 5, 1);

    private static readonly Matrix4x4 Last = new(
        1.25f, .5f, -.25f, 0, -.5f, 1.25f, .375f, 0, .25f, -.5f, 1.75f, 0, 7, -3, 5, 1);

    private static readonly Vector3 Offset = new(1000, -500, 64);
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly byte[] ZeroWeights = [0, 0, 0, 0];

    /// <summary>
    ///     Canceling local translations remain correlated before the varying ancestor rather than widening at every
    ///     descendant.
    /// </summary>
    /// <param name="precision">The original precision of each translation-only world operation.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void LongCopyAndTranslationChainContractsWorldPoint(SceneGranny2Precision precision)
    {
        var evaluator = Chain(precision, 12, false);
        var pose = Enclose(evaluator, true);
        var point = PointBox();
        var result = Sentinels();
        var charged = 0;
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(pose, 12, point, result, count => charged += count,
            TestContext.Current.CancellationToken));
        Assert.Equal(13, charged);
        var original = BoxPoint(pose.WorldMatrices[12], point);
        for (var axis = 0; axis < 3; axis++)
        {
            var width = original[axis].High - original[axis].Low;
            Assert.True(width > 100);
            Assert.True(result[axis].High - result[axis].Low < width * .1);
        }

        AssertSamples(evaluator, 12, point, result);
        Assert.Equal(PointBox(), point);
        Assert.Equal(Bound.Exact(94), result[3]);
    }

    /// <summary>
    ///     Root and descendant SSE dispatch use actual native rotation coefficients alongside copy and x87 translation
    ///     branches.
    /// </summary>
    /// <param name="precision">
    ///     The frame precision, which must not replace SSE world coefficients with generic local
    ///     coefficients.
    /// </param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativeRootAndRotationChainContainActualStoredWorlds(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = NativeRoot(precision);
        var pose = Enclose(evaluator, false);
        var point = PointBox();
        var result = Sentinels();
        var charged = 0;
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(pose, 3, point, result, count => charged += count, token));
        Assert.Equal(4, charged);
        AssertSamples(evaluator, 3, point, result);
        if (precision == SceneGranny2Precision.Pc53)
        {
            var frame = evaluator.Document.Nodes[1].Granny2Transform!.Value;
            Assert.NotEqual(frame.ToLocalMatrix(token), frame.ComposeWorld(Matrix4x4.Identity, token));
        }
    }

    /// <summary>Prepared coefficients belong to a single time window and remain private when callers reuse scratch.</summary>
    [Fact]
    public void PreparingTheSameJointKeepsWindowsAndCallerBuffersIndependent()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = NativeRoot(SceneGranny2Precision.Pc53);
        var start = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 0, cancellationToken: token);
        var end = SceneSourcePoseBounds.Enclose(evaluator, 0, 1, 1, cancellationToken: token);
        var local = new Bound[16];
        var roundoff = new double[16];
        Assert.True(SceneGranny2WorldPointImages.TryPrepareLocal(start, 0, local, roundoff, token));
        var startLocal = local.ToArray();
        var startRoundoff = roundoff.ToArray();
        Assert.True(SceneGranny2WorldPointImages.TryPrepareLocal(end, 0, local, roundoff, token));
        Assert.True(startLocal[12].High < local[12].Low);

        Array.Fill(local, Bound.Exact(-999));
        Array.Fill(roundoff, -999);
        Assert.True(SceneGranny2WorldPointImages.TryPrepareLocal(start, 0, local, roundoff, token));
        Assert.Equal(startLocal, local);
        Assert.Equal(startRoundoff, roundoff);
    }

    /// <summary>
    ///     Ordinary, scale/shear and rigid nodes terminate refinement at their complete admitted world, preserving their
    ///     distinct behavior.
    /// </summary>
    /// <param name="kind">
    ///     Zero selects an ordinary transform, one selects native scale/shear, and two selects a rigid palette
    ///     replacement.
    /// </param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void UnsupportedCompositionCutsAtOriginalWorld(int kind)
    {
        var evaluator = CutDocument(kind);
        var pose = Enclose(evaluator, true);
        var point = PointBox();
        var result = Sentinels();
        var charged = 0;
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(pose, 2, point, result, count => charged += count,
            TestContext.Current.CancellationToken));
        Assert.Equal(2, charged);
        AssertSamples(evaluator, 2, point, result);
        var completeCut = BoxPoint(pose.WorldMatrices[1], point);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(completeCut[axis].Center(), result[axis].Low, result[axis].High);
            Assert.True(result[axis].High - result[axis].Low >= .99 * (completeCut[axis].High - completeCut[axis].Low));
        }
    }

    /// <summary>
    ///     The fixed traversal cap charges each visited node and conservatively uses the remaining complete world without
    ///     allocating a chain.
    /// </summary>
    [Fact]
    public void DepthLimitRetainsACompleteWorldCut()
    {
        var evaluator = Chain(SceneGranny2Precision.Pc53, 300, true);
        var pose = Enclose(evaluator, true);
        var result = Sentinels();
        var point = PointBox();
        var charged = 0;
        Assert.True(SceneGranny2WorldPointImages.TryEnclose(pose, 300, point, result, count => charged += count,
            TestContext.Current.CancellationToken));
        Assert.Equal(256, charged);
        AssertSamples(evaluator, 300, point, result);
    }

    /// <summary>Cancellation and caller budget failures propagate without replacing any result lane or changing source inputs.</summary>
    [Fact]
    public void CanceledAndRefusedWorkPreservesAtomicPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(Chain(SceneGranny2Precision.Pc53, 12, false), true);
        var point = PointBox();
        var savedPoint = point.ToArray();
        var savedWorld = pose.WorldMatrices[12].Components.ToArray();
        var result = Sentinels();
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        var charged = 0;
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2WorldPointImages.TryEnclose(pose, 12, point, result, count =>
            {
                charged += count;
                if (charged == 3)
                {
                    canceled.Cancel();
                }
            }, canceled.Token)).CancellationToken);
        Assert.Equal(3, charged);
        Assert.Equal(Sentinels(), result);
        var failure = new NotSupportedException("The caller's persistent work allowance is exhausted.");
        charged = 0;
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            SceneGranny2WorldPointImages.TryEnclose(pose, 12, point, result, count =>
            {
                charged += count;
                if (charged == 3)
                {
                    throw failure;
                }
            }, token)));
        Assert.Equal(3, charged);
        Assert.Equal(Sentinels(), result);
        Assert.Equal(savedPoint, point);
        Assert.Equal(savedWorld, pose.WorldMatrices[12].Components);
    }

    /// <summary>
    ///     Only positive optional contributions traverse ancestors, after the complete original four-slot kernel has
    ///     proved its domain.
    /// </summary>
    [Fact]
    public void PublicSkinEntryChargesOnlyPositiveContributionsAfterOriginalAdmission()
    {
        var token = TestContext.Current.CancellationToken;
        var pose = Enclose(Chain(SceneGranny2Precision.Pc53, 12, false), true);
        var result = Sentinels();
        var charged = 0;
        SceneGranny2SkinBounds.TransformPositionDefined(Vector3.Zero, SameJoint, SingleWeight,
            pose, 0, result, count => charged += count, token);
        Assert.Equal(13, charged);
        Assert.Equal(Bound.Exact(94), result[3]);

        result = Sentinels();
        charged = 0;
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformPositionDefined(
            new Vector3(float.MaxValue, 0, 0), SameJoint, ZeroWeights, pose, 0, result,
            count => charged += count, token));
        Assert.Equal(0, charged);
        Assert.Equal(Sentinels(), result);
    }

    /// <summary>Builds an admitted source hierarchy with alternating inverse translations and intervening native copy nodes.</summary>
    /// <param name="precision">Original translation arithmetic.</param>
    /// <param name="count">Number of native descendants.</param>
    /// <param name="copyOnly">Uses only copy nodes to isolate the traversal cap when true.</param>
    /// <returns>The original source evaluator with an ordinary animated root.</returns>
    private static ScenePoseEvaluator Chain(SceneGranny2Precision precision, int count, bool copyOnly)
    {
        var nodes = new SceneNode[count + 1];
        nodes[0] = new SceneNode("ordinary root", First, [1]);
        for (var index = 1; index <= count; index++)
        {
            var copy = copyOnly || index % 3 == 2;
            var translation = Vector3.Zero;
            if (!copy)
            {
                translation = index % 3 == 1 ? Offset : -Offset;
            }

            var frame = new SceneGranny2Frame(new SceneGrannySrt(translation, Quaternion.Identity, Matrix4x4.Identity),
                copy ? SceneGranny2TransformComponents.None : SceneGranny2TransformComponents.Translation, precision);
            nodes[index] = new SceneNode("native descendant", frame, index < count ? [index + 1] : []);
        }

        return Evaluator(nodes, OrdinaryAnimation(), [new SceneSkin("tip palette", [count], [Matrix4x4.Identity])]);
    }

    /// <summary>Builds native root motion followed by a rotation, a translation-only frame and a copy frame.</summary>
    /// <param name="precision">The original source precision.</param>
    /// <returns>The native source evaluator without ordinary callbacks.</returns>
    private static ScenePoseEvaluator NativeRoot(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = new Quaternion(BitConverter.Int32BitsToSingle(-1086495650),
            BitConverter.Int32BitsToSingle(-1088867597),
            BitConverter.Int32BitsToSingle(1032150180), BitConverter.Int32BitsToSingle(1050271262));
        var transform = new SceneGrannySrt(new Vector3(2, 3, 5), rotation, Matrix4x4.Identity);
        var frame = new SceneGranny2Frame(transform,
            SceneGranny2TransformComponents.Rotation | SceneGranny2TransformComponents.Translation, precision);
        var source = new SceneGranny2SrtCurve(transform,
            new SceneGrannyCurve(1, 3, [0, 1], [2, 3, 5, 3, 4, 6]),
            new SceneGrannyCurve(0, 4, [0], [rotation.X, rotation.Y, rotation.Z, rotation.W]), null, precision,
            precision, token);
        SceneNode[] nodes =
        [
            new("native root", frame, [1]), new("native rotation", frame, [2]),
            new("native translation", new SceneGranny2Frame(new SceneGrannySrt(new Vector3(4, -2, 1),
                Quaternion.Identity,
                Matrix4x4.Identity), SceneGranny2TransformComponents.Translation, precision), [3]),
            new("native copy",
                new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision))
        ];
        return Evaluator(nodes,
            new SceneAnimation("native motion", [], matrixTracks: [new SceneMatrixTrack(0, source)]));
    }

    /// <summary>Places one native copy after a composition that must retain its complete existing world enclosure.</summary>
    /// <param name="kind">Selects ordinary, scale/shear or rigid palette composition.</param>
    /// <returns>The validated source evaluator.</returns>
    private static ScenePoseEvaluator CutDocument(int kind)
    {
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53);
        var cut = kind switch
        {
            0 => new SceneNode("ordinary cut", Matrix4x4.CreateTranslation(-8, 4, 2), [2]),
            1 => new SceneNode("scale cut", new SceneGranny2Frame(new SceneGrannySrt(new Vector3(1, 2, 3),
                    Quaternion.Identity, Matrix4x4.CreateScale(2, 3, 4)), SceneGranny2TransformComponents.ScaleShear,
                SceneGranny2Precision.Pc53), [2]),
            _ => new SceneNode("rigid cut", Matrix4x4.Identity, [2], 0)
                { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) }
        };
        SceneNode[] nodes = [new("root", First, [1]), cut, new("copy after cut", frame)];
        var triangle = new ScenePrimitive("rigid triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        var document = new ModelDocument("fixture", "hierarchy cut", [new SceneDefinition("scene", [0])], nodes,
            kind == 2 ? [new SceneMesh("rigid", [triangle])] : [], animations: [OrdinaryAnimation()],
            skins: kind == 2 ? [new SceneSkin("rigid bind", [0], [Matrix4x4.CreateTranslation(-8, 4, 2)])] : []);
        return ScenePoseEvaluator.CreateSourceSpace(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Retains one original hierarchy and clip without creating destination transforms or replacement samplers.</summary>
    /// <param name="nodes">Original node order and explicit composition policies.</param>
    /// <param name="animation">The unchanged source clip.</param>
    /// <param name="skins">Optional original palettes used by the public skin entry.</param>
    /// <returns>The admitted source-space evaluator.</returns>
    private static ScenePoseEvaluator Evaluator(SceneNode[] nodes, SceneAnimation animation, SceneSkin[]? skins = null)
    {
        return ScenePoseEvaluator.CreateSourceSpace(new ModelDocument("fixture", "native world point",
            [new SceneDefinition("scene", [0])],
            nodes, [], animations: [animation], skins: skins), TestContext.Current.CancellationToken);
    }

    /// <summary>Provides the shared ordinary root's unchanged affine interpolation.</summary>
    /// <returns>The original matrix track between the finite stored endpoints.</returns>
    private static SceneAnimation OrdinaryAnimation()
    {
        return new SceneAnimation("parent motion", [], matrixTracks:
            [new SceneMatrixTrack(0, [0, 1], [First, Last], SceneMatrixInterpolation.LinearClamped)]);
    }

    /// <summary>
    ///     Completes original pose admission before optional point refinement, supplying the ordinary root box only where
    ///     required.
    /// </summary>
    /// <param name="evaluator">The original source evaluator.</param>
    /// <param name="ordinaryRoot">Whether root animation needs the explicit ordinary callback.</param>
    /// <returns>The completed immutable pose over the full clip.</returns>
    private static SceneSourcePoseEnclosure Enclose(ScenePoseEvaluator evaluator, bool ordinaryRoot)
    {
        if (!ordinaryRoot)
        {
            return SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1,
                cancellationToken: TestContext.Current.CancellationToken);
        }

        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Bound.FromBounds(Math.Min(First[lane / 4, lane % 4], Last[lane / 4, lane % 4]),
                Math.Max(First[lane / 4, lane % 4], Last[lane / 4, lane % 4]));
        }

        var ordinary = new SceneAffineMatrixEnvelope(lanes);
        return SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, (node, _, _) =>
        {
            Assert.Equal(0, node);
            return ordinary;
        }, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Uses independent interval matrix coefficients as the unchanged conservative comparison.</summary>
    /// <param name="matrix">The existing complete stored world enclosure.</param>
    /// <param name="point">Independent exact-real point ranges.</param>
    /// <returns>The ordinary interval point image without ancestor contraction.</returns>
    private static Bound[] BoxPoint(SceneAffineMatrixEnvelope matrix, Bound[] point)
    {
        var result = new Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var value = matrix.Components[12 + axis];
            for (var lane = 0; lane < 3; lane++)
            {
                value += point[lane] * matrix.Components[lane * 4 + axis];
            }

            result[axis] = value;
        }

        return result;
    }

    /// <summary>
    ///     Checks all dyadic point-box corners against sampled stored source matrices; these bounded sums are exact in
    ///     binary64.
    /// </summary>
    /// <param name="evaluator">The original sampler and hierarchy.</param>
    /// <param name="node">Original target node identity.</param>
    /// <param name="point">The unchanged dyadic point box.</param>
    /// <param name="result">The candidate exact-real world-point bounds.</param>
    private static void AssertSamples(ScenePoseEvaluator evaluator, int node, Bound[] point, Bound[] result)
    {
        var token = TestContext.Current.CancellationToken;
        var workspace = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            evaluator.EvaluateClip(workspace, 0, sample / 16f, token);
            var world = workspace.WorldMatrices.Span[node];
            for (var corner = 0; corner < 8; corner++)
            for (var axis = 0; axis < 3; axis++)
            {
                double value = world[3, axis];
                for (var lane = 0; lane < 3; lane++)
                {
                    value += ((corner & (1 << lane)) == 0 ? point[lane].Low : point[lane].High) * world[lane, axis];
                }

                Assert.InRange(value, result[axis].Low, result[axis].High);
            }
        }
    }

    /// <summary>Returns independent dyadic point ranges without implying they are rounded source vertex samples.</summary>
    /// <returns>Three caller-owned finite point intervals.</returns>
    private static Bound[] PointBox()
    {
        return [Bound.FromBounds(-.25, .25), Bound.FromBounds(-.5, .5), Bound.FromBounds(-1, 1)];
    }

    /// <summary>Allocates caller output sentinels, including a trailing lane that every successful result must preserve.</summary>
    /// <returns>The complete output buffer before publication.</returns>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(91), Bound.Exact(92), Bound.Exact(93), Bound.Exact(94)];
    }
}
