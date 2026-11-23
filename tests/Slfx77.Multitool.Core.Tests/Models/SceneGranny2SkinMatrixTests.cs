// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native palette reduction order, precision and current-frame dispatch with synthetic inputs.</summary>
public sealed class SceneGranny2SkinMatrixTests
{
    private const float Large = 16777216;

    private static readonly SceneGranny2Precision[] Precisions =
        [SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53];

    /// <summary>All flags still multiply the inverse bind; only scale/shear selects the x87 reduction.</summary>
    /// <param name="flags">The complete admitted native component mask.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0)]
    [InlineData((SceneGranny2TransformComponents)1)]
    [InlineData((SceneGranny2TransformComponents)2)]
    [InlineData((SceneGranny2TransformComponents)3)]
    [InlineData((SceneGranny2TransformComponents)4)]
    [InlineData((SceneGranny2TransformComponents)5)]
    [InlineData((SceneGranny2TransformComponents)6)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void ComponentDispatchPreservesOrderedPaletteArithmetic(SceneGranny2TransformComponents flags)
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = Matrix4x4.CreateTranslation(1, 1, 1);
        var translationOrder = new Matrix4x4(Large, 0, 0, 0, 1, 1, 0, 0, 1, 0, 1, 0, -Large, 0, 0, 1);
        var retainedPrecision = new Matrix4x4(1, 0, 0, 0, -Large, 1, 0, 0, Large, 0, 1, 0, 0, 0, 0, 1);
        var scale = (flags & SceneGranny2TransformComponents.ScaleShear) != 0;
        foreach (var precision in Precisions)
        {
            // SSE: RN(Large + 1) = Large, then -Large, then 1 gives 1.
            // Moving world translation after the third product instead gives 0.
            // x87's X order is z,x,y,translation: PC24 gives 0; PC53 gives 2.
            var translationX = 1f;
            if (scale)
            {
                translationX = precision == SceneGranny2Precision.Pc24 ? 0 : 2;
            }

            var expected = translationOrder;
            expected.Translation = new Vector3(translationX, 1, 1);
            Assert.Equal(Bits(expected), Bits(SceneGranny2TransformMath.ComposeSkinMatrix(inverse,
                translationOrder, flags, precision, token)));

            // ((Large + 1) - Large) retains 1 only at PC53; the SSE x,y,z order gives 1 in both modes.
            var precisionX = scale && precision == SceneGranny2Precision.Pc24 ? 0f : 1f;
            expected = retainedPrecision;
            expected.Translation = new Vector3(precisionX, 1, 1);
            var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, flags, precision);
            Assert.Equal(Bits(expected), Bits(frame.ComposeSkinMatrix(inverse, retainedPrecision, token)));
        }
    }

    /// <summary>SSE stores signed homogeneous zeros while the full affine helper writes its positive-zero border.</summary>
    /// <param name="flags">The source path selecting SSE or the full x87 helper.</param>
    [Theory]
    [InlineData(SceneGranny2TransformComponents.None)]
    [InlineData(SceneGranny2TransformComponents.ScaleShear)]
    public void HomogeneousBorderPreservesTheSelectedStorePolicy(SceneGranny2TransformComponents flags)
    {
        var world = Matrix4x4.Identity;
        world.M14 = world.M24 = world.M34 = BitConverter.Int32BitsToSingle(int.MinValue);
        var expected = flags == SceneGranny2TransformComponents.None ? world : Matrix4x4.Identity;
        foreach (var precision in Precisions)
        {
            Assert.Equal(Bits(expected), Bits(SceneGranny2TransformMath.ComposeSkinMatrix(Matrix4x4.Identity,
                world, flags, precision, TestContext.Current.CancellationToken)));
        }
    }

    /// <summary>Invalid frames, policies, affine operands, overflow and cancellation cannot return a palette.</summary>
    [Fact]
    public void InvalidInputsAndCancellationAreRejectedBeforePublication()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Matrix4x4.Identity;
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        Assert.Throws<ArgumentException>(() => default(SceneGranny2Frame).ComposeSkinMatrix(identity, identity, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.ComposeSkinMatrix(identity,
            identity, (SceneGranny2TransformComponents)8, SceneGranny2Precision.Pc24, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2TransformMath.ComposeSkinMatrix(identity,
            identity, SceneGranny2TransformComponents.None, (SceneGranny2Precision)(-1), token));
        var projective = identity;
        projective.M14 = 1;
        var nonfinite = identity;
        nonfinite.M22 = float.NaN;
        Assert.Throws<ArgumentException>(() => frame.ComposeSkinMatrix(projective, identity, token));
        Assert.Throws<ArgumentException>(() => frame.ComposeSkinMatrix(identity, projective, token));
        Assert.Throws<ArgumentException>(() => frame.ComposeSkinMatrix(nonfinite, identity, token));
        Assert.Throws<ArgumentException>(() => frame.ComposeSkinMatrix(identity, nonfinite, token));
        var largeInverse = Matrix4x4.CreateScale(float.MaxValue, 1, 1);
        var doubled = Matrix4x4.CreateScale(2, 1, 1);
        foreach (var precision in Precisions)
        {
            Assert.Throws<ArithmeticException>(() => SceneGranny2TransformMath.ComposeSkinMatrix(largeInverse,
                doubled, SceneGranny2TransformComponents.None, precision, token));
            Assert.Throws<ArithmeticException>(() => SceneGranny2TransformMath.ComposeSkinMatrix(largeInverse,
                doubled, SceneGranny2TransformComponents.ScaleShear, precision, token));
        }

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => frame.ComposeSkinMatrix(identity, identity, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => SceneGranny2TransformMath.ComposeSkinMatrix(identity,
            identity, SceneGranny2TransformComponents.ScaleShear, SceneGranny2Precision.Pc53, canceled.Token));
    }

    /// <summary>Skin positions expose sampled flag changes, empty and omitted tracks, both banks, layers and rest reset.</summary>
    /// <param name="precision">The explicit precision retained by rest and sampled frames.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void PosePaletteUsesCurrentFramesAndResetsBothBanks(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var parent = new Matrix4x4(Large, 0, 0, 0, 1, 1, 0, 0, -Large, 0, 1, 0, 1, 0, 0, 1);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var scale = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
        [
            new SceneGrannyCurve(0, 3, [0], [1, 0, 0]), new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
            new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
        ], precision, precision, token);
        var empty = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null, precision, precision, token);
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitZ, Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]));
        var document = new ModelDocument("fixture", "native-palette", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("parent", parent, [1]), new SceneNode("joint", rest),
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])], animations:
            [
                new SceneAnimation("scale", [], matrixTracks: [new SceneMatrixTrack(1, scale)]),
                new SceneAnimation("present empty", [], matrixTracks: [new SceneMatrixTrack(1, empty)]),
                new SceneAnimation("omitted", [], clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.CreateTranslation(1, 1, 1)], 1)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        for (var repeat = 0; repeat < 2; repeat++)
        {
            evaluator.EvaluateRest(pose, token);
            AssertPalettePositions(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            AssertPalettePositions(pose, 2);
            Assert.Equal(parent, pose.WorldMatrices.Span[1]);
            var version = pose.Version;
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
            Assert.Equal(version, pose.Version);
            AssertPalettePositions(pose, 2);
            evaluator.EvaluateClip(pose, 1, 0, token);
            AssertPalettePositions(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            evaluator.EvaluateClip(pose, 2, 0, token);
            AssertPalettePositions(pose, 0);
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 0, token);
            AssertPalettePositions(pose, 2);
            evaluator.EvaluateLayers(pose, [], 0, token);
            AssertPalettePositions(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            evaluator.EvaluateRest(pose, token);
            AssertPalettePositions(pose, 0);
            Assert.Null(pose.ClipIndex);
        }
    }

    /// <summary>Checks visible deformation using hand-derived palette translations and unchanged stored basis rows.</summary>
    /// <param name="pose">The published production workspace.</param>
    /// <param name="translationX">Zero for SSE or two for the x87 order in this exact-integer fixture.</param>
    private static void AssertPalettePositions(ScenePoseWorkspace pose, float translationX)
    {
        Assert.Single(pose.Instances);
        var positions = pose.GetWorldPositions(0).Span;
        Assert.Equal(3, positions.Length);
        Assert.Equal(new Vector3(translationX, 1, 1), positions[0]);
        Assert.Equal(new Vector3(translationX + 1, 2, 1), positions[1]);
        Assert.Equal(new Vector3(translationX - Large, 1, 2), positions[2]);
    }

    /// <summary>Reads every stored matrix bit, retaining signed zeros in comparisons.</summary>
    /// <param name="value">The complete row-vector matrix.</param>
    /// <returns>Sixteen ordered IEEE binary32 encodings.</returns>
    private static int[] Bits(Matrix4x4 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.M11), BitConverter.SingleToInt32Bits(value.M12),
            BitConverter.SingleToInt32Bits(value.M13), BitConverter.SingleToInt32Bits(value.M14),
            BitConverter.SingleToInt32Bits(value.M21), BitConverter.SingleToInt32Bits(value.M22),
            BitConverter.SingleToInt32Bits(value.M23), BitConverter.SingleToInt32Bits(value.M24),
            BitConverter.SingleToInt32Bits(value.M31), BitConverter.SingleToInt32Bits(value.M32),
            BitConverter.SingleToInt32Bits(value.M33), BitConverter.SingleToInt32Bits(value.M34),
            BitConverter.SingleToInt32Bits(value.M41), BitConverter.SingleToInt32Bits(value.M42),
            BitConverter.SingleToInt32Bits(value.M43), BitConverter.SingleToInt32Bits(value.M44)
        ];
    }
}
