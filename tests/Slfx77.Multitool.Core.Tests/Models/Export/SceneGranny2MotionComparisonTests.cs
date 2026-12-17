// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>Exercises the admitted source owner through emitted factors, palettes and same-time position comparison.</summary>
public sealed class SceneGranny2MotionComparisonTests
{
    /// <summary>Shared linear motion cancels while a real written translation error remains visible.</summary>
    /// <param name="offset">An independently authored destination displacement.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.25f)]
    public void NativeAndWrittenMotionCompareAtTheSameInstant(float offset)
    {
        var token = TestContext.Current.CancellationToken;
        var (source, destination) = Fixture(offset);
        var charged = 0;
        var comparison = SceneGranny2MotionComparison.TryCreate(source, [0], [destination], null,
            SceneSourcePoseBounds.MaximumWorkItems, count => charged += count, token);
        Assert.NotNull(comparison);
        Assert.True(charged > 0);
        var skin = comparison.TryPrepareSkin(0, [0], [Matrix4x4.Identity], token);
        Assert.NotNull(skin);
        var bound = skin.Refine([0, 0, 0, 0], [255, 0, 0, 0], [1, 0, 0, 0], Vector3.UnitX, 2, token);
        Assert.InRange(bound, Math.Max(0, offset - .00001), offset + .0001);
        // The curve has slope two: independent interval subtraction would retain about .2 displacement.
        if (offset.Equals(0f))
        {
            Assert.True(bound < .001);
        }
    }

    /// <summary>A missing local certificate retains the completed ordinary proof instead of inventing derivatives.</summary>
    [Fact]
    public void MissingFactorMotionDeclinesWithoutChargingSourceWork()
    {
        var (source, destination) = Fixture(0);
        var result = SceneGranny2MotionComparison.TryCreate(source, [0],
            [new SceneHierarchyDestinationNode(null, destination.DestinationFactors)], null,
            SceneSourcePoseBounds.MaximumWorkItems, _ => throw new InvalidOperationException("Must not charge"),
            TestContext.Current.CancellationToken);
        Assert.Null(result);
    }

    /// <summary>Window identity is exact and cannot be inferred from overlapping numeric matrix boxes.</summary>
    [Fact]
    public void DifferentFactorWindowIsRejected()
    {
        var (source, destination) = Fixture(0);
        var held = SceneTrsLocalMotion.CreateConstant(destination.DestinationFactors[0], .21f, .3f,
            TestContext.Current.CancellationToken);
        var mismatch = new SceneHierarchyDestinationNode(null, destination.DestinationFactors, [held]);
        Assert.Throws<ArgumentException>(() => SceneGranny2MotionComparison.TryCreate(source, [0], [mismatch], null,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, TestContext.Current.CancellationToken));
    }

    /// <summary>Caller budget failures are never swallowed by optional arithmetic fallback.</summary>
    [Fact]
    public void CallerBudgetExceptionPropagatesUnchangedFromSourcePreparation()
    {
        var (source, destination) = Fixture(0);
        var failure = new NotSupportedException("External budget");
        var calls = 0;
        var actual = Assert.Throws<NotSupportedException>(() => SceneGranny2MotionComparison.TryCreate(source, [0],
            [destination], null, SceneSourcePoseBounds.MaximumWorkItems,
            _ =>
            {
                if (++calls == 2)
                {
                    throw failure;
                }
            }, TestContext.Current.CancellationToken));
        Assert.Same(failure, actual);
    }

    /// <summary>Cancellation and a changed joint identity cannot publish a palette refinement.</summary>
    [Fact]
    public void CancellationAndWrongPaletteIdentityAreRejected()
    {
        var (source, destination) = Fixture(0);
        var comparison = SceneGranny2MotionComparison.TryCreate(source, [0], [destination], null,
            SceneSourcePoseBounds.MaximumWorkItems, _ => { }, TestContext.Current.CancellationToken);
        Assert.NotNull(comparison);
        Assert.Throws<ArgumentException>(() =>
            comparison.TryPrepareSkin(0, [1], [Matrix4x4.Identity], TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() =>
            comparison.TryPrepareSkin(0, [0], [Matrix4x4.Identity], new CancellationToken(true)));
    }

    /// <summary>Builds independent native and emitted linear channels on a strict interior window.</summary>
    /// <param name="offset">Destination-only translation displacement.</param>
    /// <returns>Complete source and written local inputs.</returns>
    private static (SceneSourcePoseEnclosure Source, SceneHierarchyDestinationNode Destination) Fixture(float offset)
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 4, 0, 0]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53, token);
        var frame = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24);
        var document = new ModelDocument("fixture", "same time", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", frame)], [],
            animations: [new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(0, curve)])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        var source = SceneSourcePoseBounds.Enclose(new ScenePoseEvaluator(document, token), 0, .2f, .3f,
            cancellationToken: token);
        var node = new SceneNode("written", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2],
            [offset, 0, 0, 4 + offset, 0, 0]);
        var motion = SceneTrsLocalMotion.TryCreate(node, [track], .2f, .3f, token);
        Assert.NotNull(motion);
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        lanes[12] = SceneClockInterval.FromBounds(.39 + offset, .61 + offset);
        return (source, new SceneHierarchyDestinationNode(null, [new SceneAffineMatrixEnvelope(lanes)], [motion]));
    }
}
