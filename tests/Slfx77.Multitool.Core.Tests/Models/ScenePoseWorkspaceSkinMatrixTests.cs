// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact palette identity and the public borrowed-view publication contract.</summary>
public sealed class ScenePoseWorkspaceSkinMatrixTests
{
    /// <summary>Every document skin keeps its complete authored joint order, including joints outside the selected scene.</summary>
    [Fact]
    public void CompletePalettesKeepIndependentSkinAndJointOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var root = Matrix4x4.CreateTranslation(2, 3, 4);
        var child = Matrix4x4.CreateScale(2, 1, 1);
        var sibling = Matrix4x4.CreateTranslation(9, -2, 7);
        var separate = Matrix4x4.CreateTranslation(-3, 6, 2);
        var separateChild = Matrix4x4.CreateScale(1, 3, 2);
        var first = new SceneSkin("duplicate", [2, 0, 1],
        [
            Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateScale(.5f, 2, 1), Matrix4x4.CreateTranslation(0, 5, 0)
        ]);
        var second = new SceneSkin("duplicate", [4, 3],
            [Matrix4x4.CreateScale(3, 1, 2), Matrix4x4.CreateTranslation(-1, 4, 2)]);
        var document = new ModelDocument("fixture", "palette-order", [new SceneDefinition("selected", [0])],
            [
                new SceneNode("root", root, [1, 2]), new SceneNode("child", child), new SceneNode("sibling", sibling),
                new SceneNode("separate", separate, [4]), new SceneNode("separate child", separateChild)
            ],
            [], skins: [first, second]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);

        Assert.Empty(pose.Instances);
        Matrix4x4[] expectedFirst =
        [
            first.InverseBindMatrices[0] * sibling * root, first.InverseBindMatrices[1] * root,
            first.InverseBindMatrices[2] * child * root
        ];
        Matrix4x4[] expectedSecond =
            [second.InverseBindMatrices[0] * separateChild * separate, second.InverseBindMatrices[1] * separate];
        var borrowed = pose.GetSkinMatrices(0);
        Assert.Equal(expectedFirst, borrowed.ToArray());
        Assert.Equal(expectedSecond, pose.GetSkinMatrices(1).ToArray());
        Assert.Equal(borrowed, pose.GetSkinMatrices(0));
        Assert.NotEqual(borrowed, pose.GetSkinMatrices(1));
    }

    /// <summary>Invalid skin identities fail before publication checks; a valid unpublished palette requires a completed pose.</summary>
    [Fact]
    public void SkinRangeIsValidatedBeforePublishedPose()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "unpublished", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", Matrix4x4.Identity)], [],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        ReadOnlySpan<int> invalidIndices = [-1, 1, int.MinValue, int.MaxValue];
        foreach (var index in invalidIndices)
        {
            Assert.Equal("skinIndex",
                Assert.Throws<ArgumentOutOfRangeException>(() => pose.GetSkinMatrices(index)).ParamName);
        }

        Assert.Throws<InvalidOperationException>(() => pose.GetSkinMatrices(0));
        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);

        evaluator.EvaluateRest(pose, token);
        Assert.Equal(Matrix4x4.Identity, Assert.Single(pose.GetSkinMatrices(0).ToArray()));
        foreach (var index in invalidIndices)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => pose.GetSkinMatrices(index));
        }
    }

    /// <summary>The getter exposes the current GR2 palette dispatch, independently of unchanged joint-world matrices.</summary>
    /// <param name="precision">The explicit arithmetic precision for rest and sampled frames.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void Granny2PaletteUsesCurrentFrameArithmetic(SceneGranny2Precision precision)
    {
        const float large = 16777216;
        var token = TestContext.Current.CancellationToken;
        var parent = new Matrix4x4(large, 0, 0, 0, 1, 1, 0, 0, -large, 0, 1, 0, 1, 0, 0, 1);
        var inverse = Matrix4x4.CreateTranslation(1, 1, 1);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var scale = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
        [
            new SceneGrannyCurve(0, 3, [0], [1, 0, 0]), new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
            new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
        ], precision, precision, token);
        var document = new ModelDocument("fixture", "granny2-palette", [new SceneDefinition("scene", [0])],
            [new SceneNode("parent", parent, [1]), new SceneNode("joint", rest)], [],
            animations: [new SceneAnimation("scale", [], matrixTracks: [new SceneMatrixTrack(1, scale)])],
            skins: [new SceneSkin("skin", [1], [inverse], 1)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);

        evaluator.EvaluateRest(pose, token);
        var restPalette = Assert.Single(pose.GetSkinMatrices(0).ToArray());
        Assert.Equal(parent, pose.WorldMatrices.Span[1]);
        Assert.Equal(Bits(rest.ComposeSkinMatrix(inverse, parent, token)), Bits(restPalette));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(restPalette.M41));

        evaluator.EvaluateClip(pose, 0, 0, token);
        var sampledPalette = Assert.Single(pose.GetSkinMatrices(0).ToArray());
        Assert.Equal(parent, pose.WorldMatrices.Span[1]);
        Assert.Equal(Bits(scale.SampleFrame(0, token).ComposeSkinMatrix(inverse, parent, token)), Bits(sampledPalette));
        Assert.Equal(2f, sampledPalette.M41);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(Bits(restPalette), Bits(Assert.Single(pose.GetSkinMatrices(0).ToArray())));
    }

    /// <summary>
    ///     Failed and canceled work preserves borrowed views; successful publication requires a new view, while an
    ///     explicit copy survives recycling.
    /// </summary>
    [Fact]
    public void BorrowedViewSurvivesFailureAndCopySurvivesSuccessfulBankRecycling()
    {
        var token = TestContext.Current.CancellationToken;
        var inverse = Matrix4x4.CreateTranslation(4, 5, 6);
        var moved = Matrix4x4.CreateTranslation(2, 3, 4);
        var document = new ModelDocument("fixture", "publication", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", Matrix4x4.Identity)], [], animations:
            [
                new SceneAnimation("move", [], matrixTracks:
                    [new SceneMatrixTrack(0, [0], [moved], SceneMatrixInterpolation.PreviousKey)]),
                new SceneAnimation("overflow second palette", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0], [Matrix4x4.CreateScale(8, 1, 1)], SceneMatrixInterpolation.PreviousKey)
                ])
            ],
            skins:
            [
                new SceneSkin("first", [0], [inverse]),
                new SceneSkin("second", [0], [Matrix4x4.CreateScale(float.MaxValue / 4, 1, 1)])
            ]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var borrowed = pose.GetSkinMatrices(0);
        var borrowedSecond = pose.GetSkinMatrices(1);
        var retainedCopy = borrowed.ToArray();
        var secondCopy = borrowedSecond.ToArray();
        var version = pose.Version;

        // The first working palette is written before the second palette overflows.
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 1, 0, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            evaluator.EvaluateClip(pose, 0, 0, canceled.Token)).CancellationToken);
        Assert.Equal(version, pose.Version);
        Assert.Null(pose.ClipIndex);
        Assert.Equal(borrowed, pose.GetSkinMatrices(0));
        Assert.Equal(borrowedSecond, pose.GetSkinMatrices(1));
        Assert.Equal(retainedCopy, borrowed.ToArray());
        Assert.Equal(secondCopy, borrowedSecond.ToArray());

        for (var repeat = 0; repeat < 2; repeat++)
        {
            evaluator.EvaluateClip(pose, 0, 0, token);
            Assert.Equal(0, pose.ClipIndex);
            Assert.Equal(inverse * moved, Assert.Single(pose.GetSkinMatrices(0).ToArray()));
            evaluator.EvaluateRest(pose, token);
            Assert.Null(pose.ClipIndex);
            Assert.Equal(inverse, Assert.Single(pose.GetSkinMatrices(0).ToArray()));
        }

        Assert.Equal(version + 4, pose.Version);
        Assert.Equal(inverse, Assert.Single(retainedCopy));
        // Earlier borrowed views have expired; only the explicit copy is read after successful publication.
    }

    /// <summary>Copies every stored matrix bit to make the native arithmetic assertion include signed zero lanes.</summary>
    /// <param name="value">The complete stored row-vector matrix.</param>
    /// <returns>Sixteen IEEE binary32 encodings in row-major order.</returns>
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
