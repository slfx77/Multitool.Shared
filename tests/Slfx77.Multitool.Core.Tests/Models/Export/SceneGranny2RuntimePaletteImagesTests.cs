// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Checks optional motion images without replacing original source admission or position evidence.</summary>
public sealed class SceneGranny2RuntimePaletteImagesTests
{
    private static readonly int[] JointSlots = [0, 0, 0, 0];
    private static readonly byte[] RawSlots = [63, 0, 128, 64];
    private static readonly float[] WrittenSlots = [.25f, 0, .5f, .25f];
    private static readonly Matrix4x4[] IdentityBind = [Matrix4x4.Identity];
    private static readonly int[] JointNodes = [0];

    /// <summary>Completed target maps become narrower while original source-relative point proofs stay bit-for-bit unchanged.</summary>
    /// <param name="outputScale">Actual and ideal output scale, applied only once to the target palette.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void ActualInfluenceMapNarrowsWithoutChangingOriginalPosition(float outputScale)
    {
        var token = TestContext.Current.CancellationToken;
        var (source, comparison, hierarchy, output) = Fixture(outputScale);
        var baseline = Palette(source, hierarchy, output);
        var refined = Palette(source, hierarchy, output);
        var originalSource = refined.Joint(0).SourceRuntime;
        var originalTarget = refined.Joint(0).DestinationRuntime;
        var originalPoint = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(refined, JointSlots, RawSlots,
            WrittenSlots, Vector3.One, token);
        var motion = comparison.TryPrepareSkin(0, JointNodes, IdentityBind, refined, token);
        Assert.NotNull(motion);
        Assert.Same(originalSource, refined.Joint(0).SourceRuntime);
        Assert.Same(originalTarget, refined.Joint(0).DestinationRuntime);
        var afterPoint = SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(refined, JointSlots, RawSlots,
            WrittenSlots, Vector3.One, token);
        Assert.Equal(originalPoint.MaximumEuclideanDisplacement, afterPoint.MaximumEuclideanDisplacement);

        var before =
            SceneSkinPositionCertificate.PrepareInfluences(baseline, JointSlots, WrittenSlots, WrittenSlots, token);
        var after = SceneSkinPositionCertificate.PrepareInfluences(refined, JointSlots, WrittenSlots, WrittenSlots,
            token);
        Assert.NotNull(before.DestinationRuntimeLinearMap);
        Assert.NotNull(after.DestinationRuntimeLinearMap);
        var broad = before.DestinationRuntimeLinearMap.Components[0];
        var narrow = after.DestinationRuntimeLinearMap.Components[0];
        Assert.True(narrow.High - narrow.Low < (broad.High - broad.Low) * .1);
        Assert.Equal(before.LinearMap.Reference.Components, after.LinearMap.Reference.Components);
        Assert.Equal(before.LinearMap.DestinationErrors, after.LinearMap.DestinationErrors);
        AssertSamples(source, motion, refined, outputScale);
    }

    /// <summary>Factory attachment requires exact source identity and output, and cannot change an existing influence owner.</summary>
    [Fact]
    public void WrongSourceOutputAndLateAttachmentAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, comparison, hierarchy, output) = Fixture(1);
        var copied = new SceneAffineMatrixEnvelope(source.SkinMatrices[0][0].Components);
        var wrongSource =
            SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, IdentityBind, [copied], output, token);
        Assert.Throws<ArgumentException>(() =>
            comparison.TryPrepareSkin(0, JointNodes, IdentityBind, wrongSource, token));
        Assert.Null(wrongSource.MotionDestinationRuntime(0));

        var equivalent = new SceneHierarchyOutputTransform(output.IdealSourceTransform, output.ActualDestinationRoot,
            output.MaximumRootComponentErrors);
        var wrongOutput = new SceneSkinPositionPalette([Palette(source, hierarchy, output).Joint(0)], equivalent);
        Assert.Throws<ArgumentException>(() =>
            comparison.TryPrepareSkin(0, JointNodes, IdentityBind, wrongOutput, token));
        var sealedPalette = Palette(source, hierarchy, output);
        _ = SceneSkinPositionCertificate.PrepareInfluences(sealedPalette, JointSlots, WrittenSlots, WrittenSlots,
            token);
        Assert.Throws<InvalidOperationException>(() =>
            comparison.TryPrepareSkin(0, JointNodes, IdentityBind, sealedPalette, token));
        Assert.Null(sealedPalette.MotionDestinationRuntime(0));

        var attached = Palette(source, hierarchy, output);
        Assert.NotNull(comparison.TryPrepareSkin(0, JointNodes, IdentityBind, attached, token));
        var retained = attached.MotionDestinationRuntime(0);
        Assert.Throws<InvalidOperationException>(() =>
            comparison.TryPrepareSkin(0, JointNodes, IdentityBind, attached, token));
        Assert.Same(retained, attached.MotionDestinationRuntime(0));
    }

    /// <summary>The optional image retains source overflow and invalid zero-weight indices as original hard failures.</summary>
    [Fact]
    public void OriginalInvalidAndOverflowDomainsStillFail()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, comparison, hierarchy, output) = Fixture(1);
        var palette = Palette(source, hierarchy, output);
        var motion = comparison.TryPrepareSkin(0, JointNodes, IdentityBind, palette, token);
        Assert.NotNull(motion);
        Assert.Throws<ArgumentException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            new[] { 0, 1, 0, 0 }, RawSlots, WrittenSlots, Vector3.One, token));
        Assert.Throws<ArithmeticException>(() => SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette,
            JointSlots, RawSlots, WrittenSlots, new Vector3(float.MaxValue, 0, 0), token));
        var original = new B[3];
        Assert.Throws<ArithmeticException>(() => SceneGranny2SkinBounds.TransformDirectionDefined(
            new Vector3(float.MaxValue, 0, 0), JointSlots, RawSlots, source.SkinMatrices[0], original, token));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.PrepareInfluences(palette,
            JointSlots, WrittenSlots, new[] { float.MaxValue, 0, float.MaxValue, float.MaxValue }, token));
    }

    /// <summary>Cancellation publishes neither image attachment nor a partial source direction intersection.</summary>
    [Fact]
    public void CancellationLeavesOwnersAndOriginalResultsUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var (source, comparison, hierarchy, output) = Fixture(1);
        var palette = Palette(source, hierarchy, output);
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() =>
            comparison.TryPrepareSkin(0, JointNodes, IdentityBind, palette, canceled));
        Assert.Null(palette.MotionSourceRuntime(0));
        Assert.Null(palette.MotionDestinationRuntime(0));
        var motion = comparison.TryPrepareSkin(0, JointNodes, IdentityBind, palette, token);
        Assert.NotNull(motion);
        B[] original = [B.FromBounds(1, 2), B.FromBounds(3, 4), B.FromBounds(5, 6), B.Exact(73)];
        var retained = original.ToArray();
        Assert.Throws<OperationCanceledException>(() => motion.RefineSourceDirection(JointSlots, RawSlots,
            Vector3.One, original, canceled));
        Assert.Equal(retained, original);
    }

    /// <summary>Endpoint equality cannot erase a bowed interior or the full-window stored execution error.</summary>
    [Fact]
    public void MatrixChordRetainsCurvatureAndExecutionError()
    {
        var whole = Identity();
        var first = Identity();
        var last = Identity();
        var time = Node.Parameter(B.FromBounds(0, 1), 0);
        var bow = time.Multiply(Node.Constant(1).Subtract(time));
        whole[12] = new Node(bow.Value, bow.First, bow.Second, .125);
        var originalLanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        originalLanes[12] = B.FromBounds(-2, 2);
        var original = new SceneAffineMatrixEnvelope(originalLanes);
        var result = SceneMotionRuntimeImages.Contract(original, whole, first, last, B.Exact(.125),
            TestContext.Current.CancellationToken);
        Assert.True(result.Components[12].Low <= -.125);
        Assert.True(result.Components[12].High >= .375);
        Assert.InRange(result.Components[12].High - result.Components[12].Low, 0, .751);
        Assert.Equal(original.Components[3], result.Components[3]);
        Assert.Equal(original.Components[15], result.Components[15]);
    }

    /// <summary>Nonfinite or inconsistent optional motion leaves every original matrix lane and owner unchanged.</summary>
    /// <param name="nonfinite">Whether a nonfinite error rather than disjoint reference invalidates the optional image.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OptionalFailureIsAtomic(bool nonfinite)
    {
        var whole = Identity();
        var first = Identity();
        var last = Identity();
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        lanes[0] = B.FromBounds(.5, 1.5);
        var original = new SceneAffineMatrixEnvelope(lanes);
        whole[14] = nonfinite ? new Node(B.Exact(0), default, default, double.PositiveInfinity) : Node.Constant(100);
        first[14] = last[14] = whole[14];
        var result = SceneMotionRuntimeImages.Contract(original, whole, first, last, B.Exact(.125),
            TestContext.Current.CancellationToken);
        Assert.Same(original, result);
        Assert.Equal(.5, original.Components[0].Low);
    }

    /// <summary>Builds a real native scale channel and an independently admitted broad written runtime envelope.</summary>
    private static (SceneSourcePoseEnclosure Source, SceneGranny2MotionComparison Comparison,
        IReadOnlyList<SceneHierarchyNodeError> Hierarchy, SceneHierarchyOutputTransform Output) Fixture(
            float outputScale)
    {
        var token = TestContext.Current.CancellationToken;
        SceneGrannyCurve[] rows =
        [
            new(1, 3, [0, 2], [1, 0, 0, 2, 0, 0]), new(1, 3, [0, 2], [0, 1, 0, 0, 1, 0]),
            new(1, 3, [0, 2], [0, 0, 1, 0, 0, 1])
        ];
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, rows,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var document = new ModelDocument("fixture", "runtime contraction", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", frame)], [],
            animations: [new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(0, curve)])],
            skins: [new SceneSkin("skin", JointNodes, IdentityBind, 0)]);
        var source = SceneSourcePoseBounds.Enclose(new ScenePoseEvaluator(document, token), 0, .2f, .3f,
            cancellationToken: token);
        var node = new SceneNode("written", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, 2, 1, 1]);
        var localMotion = SceneTrsLocalMotion.TryCreate(node, [track], .2f, .3f, token);
        Assert.NotNull(localMotion);
        var broad = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        broad[0] = B.FromBounds(.5, 2.5);
        var destination =
            new SceneHierarchyDestinationNode(null, [new SceneAffineMatrixEnvelope(broad)], [localMotion]);
        var transform = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(outputScale));
        var output = new SceneHierarchyOutputTransform(transform, transform, new double[16]);
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(source.WorldMatrices, [destination], output, token);
        var comparison = SceneGranny2MotionComparison.TryCreate(source, JointNodes, [destination], output,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, token);
        Assert.NotNull(comparison);
        return (source, comparison, hierarchy, output);
    }

    /// <summary>Prepares unchanged original evidence, sharing the authoritative source window's exact image owners.</summary>
    private static SceneSkinPositionPalette Palette(SceneSourcePoseEnclosure source,
        IReadOnlyList<SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output)
    {
        return SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, IdentityBind, source.SkinMatrices[0],
            output,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Checks actual original byte kernels and target palettes inside both independently refined image paths.</summary>
    private static void AssertSamples(SceneSourcePoseEnclosure source, SceneGranny2SkinMotion motion,
        SceneSkinPositionPalette palette, float outputScale)
    {
        var token = TestContext.Current.CancellationToken;
        var direction = new Vector3(1, 2, -3);
        var original = new B[3];
        SceneGranny2SkinBounds.TransformDirectionDefined(direction, JointSlots, RawSlots, source.SkinMatrices[0],
            original, token);
        var refined = original.ToArray();
        motion.RefineSourceDirection(JointSlots, RawSlots, direction, refined, token);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.True(refined[axis].Low >= original[axis].Low);
            Assert.True(refined[axis].High <= original[axis].High);
        }

        var evaluator = new ScenePoseEvaluator(source.Document, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds = .2f + .1f * sample / 16;
            evaluator.EvaluateClip(workspace, 0, seconds, token);
            var matrices = workspace.GetSkinMatrices(0).ToArray();
            var actual = SceneGranny2SkinMath.TransformDirection(direction, JointSlots, RawSlots, matrices, token);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(actual[axis], refined[axis].Low, refined[axis].High);
            }

            var writtenScale = 1 + seconds / 2;
            var runtime = palette.MotionDestinationRuntime(0);
            Assert.NotNull(runtime);
            Assert.InRange(writtenScale * outputScale, runtime.Components[0].Low, runtime.Components[0].High);
            Assert.InRange(outputScale, runtime.Components[5].Low, runtime.Components[5].High);
        }
    }

    /// <summary>Creates one exact affine identity Taylor matrix with zero derivatives and no runtime loss.</summary>
    private static Node[] Identity()
    {
        var result = new Node[16];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = Node.Constant(lane % 5 == 0 ? 1 : 0);
        }

        return result;
    }
}
