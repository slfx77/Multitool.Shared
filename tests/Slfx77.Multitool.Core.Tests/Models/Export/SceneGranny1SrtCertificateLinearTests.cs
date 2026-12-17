// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks shared linear-coefficient error against independent affine formulas and actual qualified sampling.</summary>
public sealed class SceneGranny1SrtCertificateLinearTests
{
    /// <summary>Dense knots amplify only the control difference; reference and derivative enclosures remain unchanged.</summary>
    [Fact]
    public void SharedCoefficientRetainsTaylorDataWithoutIndependentTimeErrorCopies()
    {
        var firstTime = .75f;
        var lastTime = .75f + 1f / 512;
        var start = MathF.BitIncrement(firstTime);
        var source = new SceneGrannyCurve(1, 3, [firstTime, lastTime],
            [firstTime, 1024, -firstTime, lastTime, 1024, -lastTime]);
        var time = SceneGranny1SrtCertificateTime.Enclose(start, lastTime);
        var amount = Divide(Subtract(time, Node.Constant(firstTime)), (double)lastTime - firstTime);
        Span<Node> refined = stackalloc Node[3];
        SceneGranny1SrtCertificateCurve.Enclose(source, start, lastTime, time, refined);
        for (var lane = 0; lane < 3; lane++)
        {
            var original = Store(Add(
                Multiply(Subtract(Node.Constant(1), amount), Node.Constant(source.ControlPoints[lane])),
                Multiply(amount, Node.Constant(source.ControlPoints[3 + lane]))));
            Assert.Equal(original.Value, refined[lane].Value);
            Assert.Equal(original.First, refined[lane].First);
            Assert.Equal(original.Second, refined[lane].Second);
            Assert.True(refined[lane].Error < original.Error / 16);
        }

        var token = TestContext.Current.CancellationToken;
        Span<float> actual = stackalloc float[3];
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds = start + ((double)lastTime - start) * sample / 64;
            SceneGranny1CurveSampler.Sample(source, (float)seconds, actual, token);
            Assert.InRange(Math.Abs(actual[0] - seconds), 0, refined[0].Error);
            Assert.InRange(Math.Abs(actual[1] - 1024d), 0, refined[1].Error);
            Assert.InRange(Math.Abs(actual[2] + seconds), 0, refined[2].Error);
        }
    }

    /// <summary>Signed controls, repeated prefix ownership and terminal extrapolation retain native weighted arithmetic.</summary>
    /// <param name="start">First unrounded source second on one stable selector branch.</param>
    /// <param name="stop">Last source second on that same branch.</param>
    [Theory]
    [InlineData(-3f, -2.5f)]
    [InlineData(-1.75f, -1.25f)]
    [InlineData(1f, 2f)]
    public void PaddingAndExtrapolationEncloseIndependentSignedAffineValues(float start, float stop)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGrannyCurve(1, 4, [-2, -1], [7, -4, .125f, 2, 8, -3, -.25f, -2]);
        var controls = source.ControlPoints.ToArray();
        Span<Node> lanes = stackalloc Node[4];
        SceneGranny1SrtCertificateCurve.Enclose(source, start, stop,
            SceneGranny1SrtCertificateTime.Enclose(start, stop), lanes);
        Span<float> actual = stackalloc float[4];
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds = start + ((double)stop - start) * sample / 64;
            SceneGranny1CurveSampler.Sample(source, (float)seconds, actual, token);
            var amount = stop <= -2 ? 0 : seconds + 2;
            for (var lane = 0; lane < 4; lane++)
            {
                var expected = controls[lane] + (controls[4 + lane] - (double)controls[lane]) * amount;
                Assert.InRange(Math.Abs(actual[lane] - expected), 0, lanes[lane].Error);
            }
        }

        Assert.Equal(controls, source.ControlPoints);
    }

    /// <summary>The unchanged 513-key source lowers completely instead of exhausting Float32 time resolution.</summary>
    [Fact]
    public void DenseTranslationSourceCompletesWithinOriginalComponentBudget()
    {
        var token = TestContext.Current.CancellationToken;
        var times = Enumerable.Range(0, 513).Select(static index => index / 512f).ToArray();
        var controls = new float[times.Length * 3];
        for (var index = 0; index < times.Length; index++)
        {
            controls[index * 3] = times[index];
        }

        var translation = new SceneGrannyCurve(1, 3, times, controls);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, translation, null, cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 1, token);
        Assert.Same(source, result.Source);
        Assert.InRange(result.MaximumNormalizedComponentError, 0,
            SceneGranny1SrtComponentConversion.MaximumNormalizedComponentError);
        var emitted = result.Times.ToHashSet();
        foreach (var time in times)
        {
            Assert.Contains(time, emitted);
        }

        for (var key = 0; key < result.Times.Count; key++)
        {
            Assert.InRange(Math.Abs(result.Values[key * 16 + 12] - (double)result.Times[key]), 0,
                result.MaximumAbsoluteComponentError);
        }

        Assert.Equal(times, translation.Times);
        Assert.Equal(controls, translation.ControlPoints);
    }
}
