using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact quadratic matrix controls, terminal duration and reusable pose sampling.</summary>
public sealed class SceneGrannyQuadraticMatrixTests
{
    /// <summary>Independent polynomial values expose interpolation, duplicate-knot and terminal-selection errors.</summary>
    /// <param name="seconds">An absolute source time, including preroll and extrapolation.</param>
    /// <param name="expected">The hand-evaluated X translation.</param>
    [Theory]
    [InlineData(-3, 10)]
    [InlineData(-2, 10)]
    [InlineData(-.5f, 15.625f)]
    [InlineData(0, 20)]
    [InlineData(1, 32.5f)]
    [InlineData(2, 50)]
    [InlineData(4, 100)]
    public void NegativeAndRepeatedKnotsKeepTheQuadraticPolynomial(float seconds, float expected)
    {
        var curve = new SceneMatrixCurve(Track([-2, 0, 0, 2], [10, 20, 30, 50], 4));
        Assert.Equal(expected, curve.Sample(seconds, TestContext.Current.CancellationToken).M41);
    }

    /// <summary>The source endpoint duration remains independent from the clip's playback duration.</summary>
    [Fact]
    public void PoseUsesRetainedCurveDurationAndDoesNotAccumulateShear()
    {
        var token = TestContext.Current.CancellationToken;
        var first = Matrix4x4.Identity;
        var second = Matrix4x4.Identity;
        var third = Matrix4x4.Identity;
        var fourth = Matrix4x4.Identity;
        first.M12 = 0;
        second.M12 = 8;
        third.M12 = 16;
        fourth.M12 = 32;
        Matrix4x4[] controls = [first, second, third, fourth];
        float[] times = [0, 1, 2, 3];
        var track = new SceneMatrixTrack(0, times, controls, SceneMatrixInterpolation.QuadraticGranny2, 5);
        var document = new ModelDocument("fixture", "quadratic", [new SceneDefinition("scene", [0])],
            [new SceneNode("joint", Matrix4x4.Identity)], [],
            animations: [new SceneAnimation("clip", [], matrixTracks: [track], durationSeconds: 9)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        controls[1] = Matrix4x4.Identity;
        times[1] = 500;
        evaluator.EvaluateClip(pose, 0, 3.5f, token);
        Assert.Equal(new Vector3(1, 28, 0), Vector3.Transform(new Vector3(1, 1, 0), pose.WorldMatrices.Span[0]));
        Assert.Equal(9, pose.AuthoredDurationSeconds);
        evaluator.EvaluateClip(pose, 0, 1.5f, token);
        Assert.Equal(8, pose.WorldMatrices.Span[0].M12);
        evaluator.EvaluateClip(pose, 0, 3.5f, token);
        Assert.Equal(27, pose.WorldMatrices.Span[0].M12);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(Matrix4x4.Identity, pose.WorldMatrices.Span[0]);
        Assert.Equal(8, track.Matrices[1].M12);
        Assert.Equal(1, track.Times[1]);
    }

    /// <summary>Zero uses the final knot rather than either a playback duration or a guessed interval.</summary>
    [Fact]
    public void ZeroDurationKeepsTheSourceFallback()
    {
        var implicitDuration = new SceneMatrixCurve(Track([0, 1, 2], [10, 20, 50], 0));
        var explicitDuration = new SceneMatrixCurve(Track([0, 1, 2], [10, 20, 50], 2));
        var longerDuration = new SceneMatrixCurve(Track([0, 1, 2], [10, 20, 50], 4));
        Assert.Equal(50, implicitDuration.Sample(2, TestContext.Current.CancellationToken).M41);
        Assert.Equal(implicitDuration.Sample(2, TestContext.Current.CancellationToken),
            explicitDuration.Sample(2, TestContext.Current.CancellationToken));
        Assert.Equal(30, longerDuration.Sample(2, TestContext.Current.CancellationToken).M41);
    }

    /// <summary>Single controls and equal-knot runs retain the source's explicit zero-denominator convention.</summary>
    [Fact]
    public void DegenerateIntervalsRemainFiniteAndAffine()
    {
        var single = new SceneMatrixCurve(Track([-2], [17], 0));
        Assert.Equal(17, single.Sample(float.MinValue, TestContext.Current.CancellationToken).M41);
        Assert.Equal(17, single.Sample(float.MaxValue, TestContext.Current.CancellationToken).M41);
        var repeated = new SceneMatrixCurve(Track([1, 2, 2], [10, 20, 50], 4));
        Assert.Equal(20, repeated.Sample(2, TestContext.Current.CancellationToken).M41);
        var equal = new SceneMatrixCurve(Track([1, 1, 1], [10, 20, 50], 4));
        Assert.Equal(10, equal.Sample(1, TestContext.Current.CancellationToken).M41);
        Assert.Equal(10, equal.Sample(100, TestContext.Current.CancellationToken).M41);
        Assert.Equal(1, equal.Sample(100, TestContext.Current.CancellationToken).M44);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            single.Sample(float.NaN, TestContext.Current.CancellationToken));
    }

    /// <summary>Finite controls do not authorize publishing an overflowing extrapolated matrix.</summary>
    [Fact]
    public void ExtrapolationOverflowFailsWithoutMutatingTheCurve()
    {
        var curve = new SceneMatrixCurve(Track([0, 1, 2], [0, 0, float.MaxValue], 4));
        Assert.Throws<ArithmeticException>(() => curve.Sample(10, TestContext.Current.CancellationToken));
        Assert.Equal(0, curve.Sample(0, TestContext.Current.CancellationToken).M41);
        Assert.Equal(1, curve.Sample(0, TestContext.Current.CancellationToken).M44);
    }

    /// <summary>Invalid endpoint metadata is rejected before sampling, even for a single constant key.</summary>
    /// <param name="duration">An invalid source duration.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void InvalidCurveDurationFailsAdmission(float duration)
    {
        Assert.Throws<InvalidDataException>(() => new SceneMatrixCurve(Track([0], [1], duration)));
    }

    /// <summary>Existing policies cannot silently ignore newly supplied endpoint metadata.</summary>
    /// <param name="policy">A preexisting matrix convention.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey)]
    [InlineData(SceneMatrixInterpolation.NextKey)]
    [InlineData(SceneMatrixInterpolation.LinearClamped)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd)]
    public void OlderPoliciesRejectNonzeroCurveDuration(SceneMatrixInterpolation policy)
    {
        Assert.Throws<InvalidDataException>(() => new SceneMatrixCurve(new SceneMatrixTrack(0, [0],
            [Matrix4x4.Identity], policy, 2)));
    }

    /// <summary>Builds owned affine controls whose X translation exposes the quadratic coefficients.</summary>
    /// <param name="times">Finite nondecreasing source knots.</param>
    /// <param name="values">The X translation of each source control.</param>
    /// <param name="duration">Source endpoint duration, independent of playback.</param>
    /// <returns>The retained track, validated by the sampler or pose evaluator.</returns>
    private static SceneMatrixTrack Track(float[] times, float[] values, float duration)
    {
        return new SceneMatrixTrack(0, times, values.Select(static value => Matrix4x4.CreateTranslation(value, 0, 0)),
            SceneMatrixInterpolation.QuadraticGranny2, duration);
    }
}
