using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks matrix sampling against explicit transformed points and native endpoint policies.</summary>
public sealed class SceneMatrixCurveTests
{
    /// <summary>Shear survives interpolation and every sample starts from owned source keys.</summary>
    [Fact]
    public void ShearSamplingUsesOriginalKeysWithoutAccumulating()
    {
        var first = Matrix4x4.Identity;
        first.M12 = 2;
        first.M41 = 10;
        var last = Matrix4x4.Identity;
        last.M12 = 6;
        last.M41 = 14;
        Matrix4x4[] matrices = [first, last];
        float[] times = [0, 2];
        var curve = new SceneMatrixCurve(new SceneMatrixTrack(0, times, matrices,
            SceneMatrixInterpolation.LinearClamped));
        matrices[0] = Matrix4x4.Identity;
        times[1] = 99;

        Assert.Equal(new Vector3(13, 5, 0),
            Vector3.Transform(new Vector3(1, 1, 0), curve.Sample(1, TestContext.Current.CancellationToken)));
        Assert.Equal(new Vector3(11.5f, 3.5f, 0),
            Vector3.Transform(new Vector3(1, 1, 0), curve.Sample(.25f, TestContext.Current.CancellationToken)));
        Assert.Equal(new Vector3(13, 5, 0),
            Vector3.Transform(new Vector3(1, 1, 0), curve.Sample(1, TestContext.Current.CancellationToken)));
        Assert.Equal(first, curve.Sample(-20, TestContext.Current.CancellationToken));
        Assert.Equal(last, curve.Sample(20, TestContext.Current.CancellationToken));
    }

    /// <summary>NextKey means strictly later, including exact authored key times.</summary>
    [Theory]
    [InlineData(-1, 10)]
    [InlineData(1, 20)]
    [InlineData(2, 20)]
    [InlineData(3, 50)]
    [InlineData(5, 50)]
    [InlineData(9, 50)]
    public void NextKeyKeepsStrictBoundaryConvention(float time, float expectedX)
    {
        var curve = ThreeTranslations(SceneMatrixInterpolation.NextKey);
        Assert.Equal(new Vector3(expectedX, 0, 0),
            Vector3.Transform(Vector3.Zero, curve.Sample(time, TestContext.Current.CancellationToken)));
    }

    /// <summary>The previous-key policy instead owns its exact key and holds until the next.</summary>
    [Theory]
    [InlineData(-1, 10)]
    [InlineData(1, 10)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(5, 50)]
    [InlineData(9, 50)]
    public void PreviousKeyKeepsItsExactKey(float time, float expectedX)
    {
        var curve = ThreeTranslations(SceneMatrixInterpolation.PreviousKey);
        Assert.Equal(expectedX, curve.Sample(time, TestContext.Current.CancellationToken).M41);
    }

    /// <summary>Only the explicitly selected policy extrapolates the final pair.</summary>
    [Fact]
    public void FinalExtrapolationUsesLastIntervalAndClampsBeforeFirst()
    {
        var curve = ThreeTranslations(SceneMatrixInterpolation.LinearExtrapolatedEnd);
        Assert.Equal(10, curve.Sample(-5, TestContext.Current.CancellationToken).M41);
        Assert.Equal(15, curve.Sample(2, TestContext.Current.CancellationToken).M41);
        Assert.Equal(80, curve.Sample(7, TestContext.Current.CancellationToken).M41);
        Assert.Equal(20, curve.Sample(3, TestContext.Current.CancellationToken).M41);
        Assert.Equal(80, curve.Sample(7, TestContext.Current.CancellationToken).M41);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            curve.Sample(float.NaN, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            curve.Sample(float.PositiveInfinity, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid matrix domains fail before a sampler can publish a pose.</summary>
    [Theory]
    [InlineData("duplicate-time")]
    [InlineData("negative-time")]
    [InlineData("missing-matrix")]
    [InlineData("projective")]
    [InlineData("infinite")]
    [InlineData("unknown-mode")]
    public void InvalidMatrixCurvesAreRejected(string fault)
    {
        float[] times = fault switch { "duplicate-time" => [1, 1], "negative-time" => [-1, 1], _ => [0, 1] };
        var matrix = Matrix4x4.Identity;
        if (fault == "projective")
        {
            matrix.M14 = .5f;
        }

        if (fault == "infinite")
        {
            matrix.M41 = float.PositiveInfinity;
        }

        Matrix4x4[] matrices = fault == "missing-matrix" ? [matrix] : [matrix, matrix];
        var policy = fault == "unknown-mode" ? (SceneMatrixInterpolation)99 : SceneMatrixInterpolation.LinearClamped;
        Assert.Throws<InvalidDataException>(() =>
            new SceneMatrixCurve(new SceneMatrixTrack(0, times, matrices, policy)));
    }

    /// <summary>Three distinct intervals expose both endpoint and latest-key selection mistakes.</summary>
    private static SceneMatrixCurve ThreeTranslations(SceneMatrixInterpolation policy)
    {
        return new SceneMatrixCurve(new SceneMatrixTrack(0,
            [1, 3, 5],
            [
                Matrix4x4.CreateTranslation(10, 0, 0), Matrix4x4.CreateTranslation(20, 0, 0),
                Matrix4x4.CreateTranslation(50, 0, 0)
            ], policy));
    }
}
