// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks whole-cell ideal algebra separately from unqualified native evaluation and geometry.</summary>
public sealed class BlendDirectRigConversionBoundTests
{
    /// <summary>A large original rotation does not become an error merely because the authored interval is wide.</summary>
    [Fact]
    public void SharedQuaternionMotionCancelsBeforeTakingRanges()
    {
        var source = Native(null, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 2, 0, 1, 0, 1.75f]));
        var track = Prepare(source);
        Assert.Same(source, track.Source);
        Assert.Equal(0, track.SourceClip);
        Assert.Equal(0, track.Joint);
        var bound = track.Enclose(0, 1, TestContext.Current.CancellationToken);
        Assert.InRange(bound.LinearComponentError, 0, 1e-10);
        Assert.InRange(bound.TranslationComponentError, 0, 1e-10);
        Assert.InRange(bound.PositionError(100), 0, 1e-7);
        Assert.False(bound.HasRuntimeCertificate);
    }

    /// <summary>A rolled actual rest and fixed reflected scale retain a small ideal bound through a complete rotating cell.</summary>
    [Fact]
    public void ActualRestBasisAndReflectionRemainInTheBound()
    {
        SceneGrannyCurve[] scale =
        [new(0, 3, [0], [1, 0, 0]), new(0, 3, [0], [0, 1, 0]), new(0, 3, [0], [0, 0, -1])];
        var source = Native(null, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 2, .5f, 0, 0, 1.75f]), scale);
        var track = Prepare(source, actualRest: Matrix4x4.CreateRotationY(.65f));
        var bound = track.Enclose(0, 1, TestContext.Current.CancellationToken);
        Assert.InRange(bound.LinearComponentError, 0, 1e-4);
        Assert.False(bound.HasRuntimeCertificate);
    }

    /// <summary>A rotating bind-helper offset is a real translation loss and is never hidden by the linear projection.</summary>
    [Fact]
    public void RotatingHelperTranslationHasItsOwnNonzeroTerm()
    {
        var source = Native(null, new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, 0, 0, 1, 1]));
        var track = Prepare(source, inverseBind: Matrix4x4.CreateTranslation(3, 0, 0));
        var bound = track.Enclose(0, 1, TestContext.Current.CancellationToken);
        Assert.True(bound.RotatingHelperTranslation >= 3);
        Assert.InRange(bound.FixedTranslationResidual, 0, 1e-10);
        Assert.InRange(bound.LinearComponentError, 0, 1e-10);
        Assert.True(bound.PositionError(0) >= 3 * Math.Sqrt(2));
    }

    /// <summary>The first-pose shear projection remains a separate nonzero whole-cell matrix allowance.</summary>
    [Fact]
    public void FixedShearProjectionIsNotMistakenForQuaternionInterpolation()
    {
        SceneGrannyCurve[] scale =
        [new(0, 3, [0], [1, .25f, 0]), new(0, 3, [0], [0, 1, 0]), new(0, 3, [0], [0, 0, 1])];
        var track = Prepare(Native(null, null, scale));
        var bound = track.Enclose(0, 1, TestContext.Current.CancellationToken);
        Assert.True(bound.FixedLinearProjection > .01);
        Assert.InRange(bound.QuaternionMapNormalization, 0, 1e-10);
        Assert.InRange(bound.TranslationComponentError, 0, 1e-10);
    }

    /// <summary>Original quadratic cells account for Float32 control values and rounded one-third handle times.</summary>
    [Fact]
    public void QuadraticStorageAndTimeWarpStaySeparateFromTheRigProjection()
    {
        var translation = new SceneGrannyCurve(2, 3, [0, .3f, 1],
            [0, 0, 0, 1.234567f, 0, 0, 3.456789f, 0, 0], curveDurationSeconds: 1);
        var track = Prepare(Native(translation, null));
        var bound = track.Enclose(0, .3f, TestContext.Current.CancellationToken);
        Assert.InRange(bound.TranslationChannelError, double.Epsilon, 1e-4);
        Assert.InRange(bound.FixedLinearProjection, 0, 1e-10);
        Assert.InRange(bound.FixedTranslationResidual, 0, 1e-10);
        Assert.Throws<NotSupportedException>(() => track.Enclose(0, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>A pruned constant channel compares against the true rest default, not the un-emitted candidate value.</summary>
    [Fact]
    public void SparseChannelOmissionRemainsVisibleInItsBound()
    {
        var position = new SceneGrannyCurve(0, 3, [0], [.00001f, 0, 0]);
        var track = Prepare(Native(position, null), omission: .0001);
        var bound = track.Enclose(0, 1, TestContext.Current.CancellationToken);
        Assert.True(bound.TranslationChannelError >= (double).00001f);
        Assert.InRange(bound.TranslationChannelError, 0, .000011);
    }

    /// <summary>A raw domain that might contain zero cannot authorize a normalized rotation bound.</summary>
    [Fact]
    public void UncertainQuaternionNormRefusesInsteadOfSamplingAroundIt()
    {
        var identity = BlendDirectRigMath.Row(Matrix4x4.Identity);
        var basis = BlendDirectRigConversionMath.Column(identity);
        var map = new I[16];
        map[3] = map[4] = map[9] = map[14] = I.Exact(1); // XYZW -> WXYZ.
        I[] raw = [I.FromBounds(-1, 1), I.FromBounds(-1, 1), I.FromBounds(-1, 1), I.FromBounds(-1, 1)];
        Assert.Throws<NotSupportedException>(() => BlendDirectRigConversionMath.Linear(basis, basis, map, raw, [1, 1, 1]));
    }

    /// <summary>Cancellation never becomes an apparently valid zero-error result.</summary>
    [Fact]
    public void CancellationPropagatesBeforeAnyBoundPublication()
    {
        var track = Prepare(Native(null, null));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => track.Enclose(0, 1, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
    }

    /// <summary>Builds the actual producer-owned correspondence with an original typed source and measured rest.</summary>
    private static BlendDirectRigConversionTrack Prepare(SceneGranny2SrtCurve native,
        Matrix4x4? actualRest = null, Matrix4x4? inverseBind = null, double omission = 0)
    {
        var source = new ModelDocument("granny2", "ideal conversion", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))], [],
            animations: [new SceneAnimation("clip", [], matrixTracks: [new SceneMatrixTrack(0, native)], durationSeconds: 1)],
            skins: [new SceneSkin("skin", [0], [inverseBind ?? Matrix4x4.Identity], 0)]);
        Assert.True(BlendDirectRigChannels.TryCreate(source, 0, [Matrix4x4.Identity],
            [actualRest ?? Matrix4x4.Identity], out var candidate, out var refusal,
            staticDifferenceThreshold: omission, token: TestContext.Current.CancellationToken), refusal);
        return Assert.Single(Assert.IsType<BlendDirectRigActions>(candidate).ConversionTracks);
    }

    /// <summary>Preserves the original native normalization and operation policies, which this ideal bound does not certify.</summary>
    private static SceneGranny2SrtCurve Native(SceneGrannyCurve? position, SceneGrannyCurve? rotation,
        IReadOnlyList<SceneGrannyCurve>? scale = null) =>
        new(SceneGrannySrt.Identity, position, rotation, scale, SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
}
