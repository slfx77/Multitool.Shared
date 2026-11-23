using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Preserves Granny's native knot domain and exact boundary selection without changing standard timelines.</summary>
public sealed class SceneNativeMatrixTimingTests
{
    private static readonly float[] NativeTimes = [-2, 0, 0, 2];

    /// <summary>Negative and repeated knots keep the next-knot selector's strict equality and endpoint behavior.</summary>
    /// <param name="policy">Explicit native matrix interpolation.</param>
    /// <param name="time">Absolute sample time, including pre-roll and final extrapolation.</param>
    /// <param name="expected">Independently selected or interpolated translation.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.NextKey, -3, 10)]
    [InlineData(SceneMatrixInterpolation.NextKey, -2, 20)]
    [InlineData(SceneMatrixInterpolation.NextKey, 0, 50)]
    [InlineData(SceneMatrixInterpolation.NextKey, 4, 50)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, -3, 10)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, -2, 10)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, -.5f, 17.5f)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 0, 30)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 1, 40)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, 4, 70)]
    public void NativeKnotDomainRetainsSourceSelection(SceneMatrixInterpolation policy, float time, float expected)
    {
        var curve = new SceneMatrixCurve(Track([-2, 0, 0, 2], [10, 20, 30, 50], policy),
            TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(expected, 0, 0),
            Vector3.Transform(Vector3.Zero, curve.Sample(time, TestContext.Current.CancellationToken)));
    }

    /// <summary>An equal final interval uses zero interpolation amount, preserving the earlier final-pair matrix.</summary>
    [Fact]
    public void RepeatedFinalKnotsDoNotDivideByZeroOrSelectTheLaterMatrix()
    {
        var curve = new SceneMatrixCurve(Track([1, 2, 2], [10, 20, 50], SceneMatrixInterpolation.LinearExtrapolatedEnd),
            TestContext.Current.CancellationToken);
        Assert.Equal(15, curve.Sample(1.5f, TestContext.Current.CancellationToken).M41);
        Assert.Equal(20, curve.Sample(2, TestContext.Current.CancellationToken).M41);
        Assert.Equal(20, curve.Sample(100, TestContext.Current.CancellationToken).M41);
        var equal = new SceneMatrixCurve(Track([1, 1, 1], [10, 20, 50], SceneMatrixInterpolation.LinearExtrapolatedEnd),
            TestContext.Current.CancellationToken);
        Assert.Equal(10, equal.Sample(0, TestContext.Current.CancellationToken).M41);
        Assert.Equal(20, equal.Sample(1, TestContext.Current.CancellationToken).M41);
        Assert.Equal(20, equal.Sample(100, TestContext.Current.CancellationToken).M41);
        var single = new SceneMatrixCurve(Track([-2], [10], SceneMatrixInterpolation.LinearExtrapolatedEnd),
            TestContext.Current.CancellationToken);
        Assert.Equal(10, single.Sample(-3, TestContext.Current.CancellationToken).M41);
        Assert.Equal(10, single.Sample(100, TestContext.Current.CancellationToken).M41);
    }

    /// <summary>The complete pose path preserves outside-duration knots and does not accumulate a previously sampled matrix.</summary>
    [Fact]
    public void PoseSamplingRetainsNativeTimesOutsideAuthoredDuration()
    {
        var track = Track(NativeTimes, [10, 20, 30, 50], SceneMatrixInterpolation.LinearExtrapolatedEnd);
        var document = new ModelDocument("fixture", "native-knots", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", Matrix4x4.Identity)], [],
            animations: [new SceneAnimation("clip", [], matrixTracks: [track], durationSeconds: .5f)]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 4, token);
        Assert.Equal(70, pose.WorldMatrices.Span[0].M41);
        Assert.Equal(.5f, pose.AuthoredDurationSeconds);
        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Equal(30, pose.WorldMatrices.Span[0].M41);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(Matrix4x4.Identity, pose.WorldMatrices.Span[0]);
        Assert.Equal(NativeTimes, track.Times);
    }

    /// <summary>Native policies still reject missing, descending and non-finite source keys.</summary>
    /// <param name="policy">A policy permitted to retain repeated and negative knots.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.NextKey)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2)]
    public void NativeKnotAdmissionStillRejectsUndefinedDomains(SceneMatrixInterpolation policy)
    {
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([], [], policy), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([0, -1], [10, 20], policy), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([0, float.NaN], [10, 20], policy), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([0, float.PositiveInfinity], [10, 20], policy),
                TestContext.Current.CancellationToken));
    }

    /// <summary>Non-native matrix policies retain their strict time domain.</summary>
    /// <param name="policy">The ordinary clamped or previous-key policy.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey)]
    [InlineData(SceneMatrixInterpolation.LinearClamped)]
    public void OrdinaryMatrixPoliciesRemainStrict(SceneMatrixInterpolation policy)
    {
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([-1, 1], [10, 20], policy), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(Track([1, 1], [10, 20], policy), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates authored translations whose selected origin is an independent timing oracle.</summary>
    /// <param name="times">Unmodified source knots.</param>
    /// <param name="translations">Translation X parallel to the knots.</param>
    /// <param name="policy">Explicit source sampling convention.</param>
    /// <returns>An owned matrix channel, validated by its actual consumer.</returns>
    private static SceneMatrixTrack Track(float[] times, float[] translations, SceneMatrixInterpolation policy)
    {
        return new SceneMatrixTrack(0, times,
            translations.Select(static value => Matrix4x4.CreateTranslation(value, 0, 0)), policy);
    }
}
