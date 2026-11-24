// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the Bernstein controls of Granny 1 knot spans against hand-derived values and the qualified sampler.</summary>
public sealed class SceneGranny1CurveSpansTests
{
    /// <summary>
    ///     On unit knots the Granny 1 quadratic is the uniform quadratic B-spline, whose span (k[i-1], k[i]] has
    ///     Bernstein controls (c[i-2] + c[i-1]) / 2, c[i-1], (c[i-1] + c[i]) / 2; the stored padding repeats c[0].
    ///     The last span's following knot is the repeated last knot, so its weights are (1-u)^2/2, (1+2u-3u^2)/2 and
    ///     u^2, and it ends on the last control: controls (c[1] + c[2]) / 2, c[2], c[3].
    /// </summary>
    [Fact]
    public void QuadraticSpansAreTheirBernsteinControls()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2, 3], [0, 0, 0, 4, 0, 0, 8, 0, 0, 4, 0, 0], 3);
        var spans = SceneGranny1CurveSpans.Enumerate(curve, 0, 3, token);
        Assert.Equal(3, spans.Count);
        Assert.Equal((0f, 1f), (spans[0].StartSeconds, spans[0].EndSeconds));
        Assert.Equal((2f, 3f), (spans[2].StartSeconds, spans[2].EndSeconds));
        double[][] expected = [[0, 0, 2], [2, 4, 6], [6, 8, 4]];
        for (var span = 0; span < 3; span++)
        {
            for (var control = 0; control < 3; control++)
            {
                Assert.Equal(expected[span][control], spans[span].Controls[control * 3], 12);
                Assert.Equal(0, spans[span].Controls[control * 3 + 1]);
            }
        }

        Span<float> sampled = stackalloc float[3];
        foreach (var (start, end, controls) in spans)
        {
            for (var step = 0; step <= 16; step++)
            {
                var u = step / 16d;
                var seconds = (float)(start + (end - start) * u);
                u = (seconds - (double)start) / ((double)end - start);
                var bernstein = (1 - u) * (1 - u) * controls[0] + 2 * u * (1 - u) * controls[3] + u * u * controls[6];
                SceneGranny1CurveSampler.Sample(curve, seconds, sampled, token);
                Assert.InRange(Math.Abs(bernstein - sampled[0]), 0, 1e-6);
            }
        }
    }

    /// <summary>A clipped span keeps the polynomial: its controls are the blossom values of the clipped interval.</summary>
    [Fact]
    public void ClippedSpanKeepsItsPolynomial()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2, 3], [0, 0, 0, 4, 0, 0, 8, 0, 0, 4, 0, 0], 3);
        var spans = SceneGranny1CurveSpans.Enumerate(curve, .5f, 2.5f, token);
        Assert.Equal(3, spans.Count);
        Assert.Equal((.5f, 1f), (spans[0].StartSeconds, spans[0].EndSeconds));
        Assert.Equal(.5, spans[0].Controls[0], 12);
        Assert.Equal(1, spans[0].Controls[3], 12);
        Assert.Equal(2, spans[0].Controls[6], 12);
        Assert.Equal((2f, 2.5f), (spans[2].StartSeconds, spans[2].EndSeconds));
    }

    /// <summary>A degree-one span is its chord, elevated with the midpoint as the middle control.</summary>
    [Fact]
    public void LinearSpanIsElevated()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = new SceneGrannyCurve(1, 3, [0, 2], [1, 0, 0, 5, 0, 0]);
        var span = Assert.Single(SceneGranny1CurveSpans.Enumerate(curve, 0, 2, token));
        Assert.Equal([1d, 0, 0, 3, 0, 0, 5, 0, 0], span.Controls);
    }

    /// <summary>Degree zero, repeated knots and an uncovered window have no exact spans.</summary>
    [Fact]
    public void UnsupportedShapesAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentException>(() => SceneGranny1CurveSpans.Enumerate(
            new SceneGrannyCurve(0, 3, [0, 1], [0, 0, 0, 1, 0, 0]), 0, 1, token));
        Assert.Throws<ArgumentException>(() => SceneGranny1CurveSpans.Enumerate(
            new SceneGrannyCurve(1, 3, [0, 1, 1, 2], new float[12]), 0, 2, token));
        Assert.Throws<ArgumentException>(() => SceneGranny1CurveSpans.Enumerate(
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), 0, 2, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny1CurveSpans.Enumerate(
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), 1, 1, token));
    }
}
