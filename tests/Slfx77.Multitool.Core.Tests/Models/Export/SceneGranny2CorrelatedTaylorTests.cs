// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks that correlated source controls retain useful Taylor references without discarding native execution
///     error.
/// </summary>
public sealed class SceneGranny2CorrelatedTaylorTests
{
    /// <summary>
    ///     The captured first root-rotation window admits one pose-normalization branch and encloses actual native
    ///     frames.
    /// </summary>
    /// <param name="precision">The original native operation precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void CapturedRootRotationHasConsistentFullAndEndpointReferences(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        // Original first keys from source-normalization-consumer-5337; boundary padding belongs to the sampler.
        var rotation = new SceneGrannyCurve(2, 4, [0, .0016666668f, .03290365f],
        [
            0, 0, -.6787619f, .73435843f, 0, 0, -.678782f, .73433983f,
            0, 0, -.6794215f, .73374844f
        ], 4);
        var before = rotation.ControlPoints.ToArray();
        var bind = new SceneGrannySrt(Vector3.Zero, new Quaternion(0, 0, -.70710623f, .70710725f), Matrix4x4.Identity);
        var source = new SceneGranny2SrtCurve(bind, null, rotation, null, SceneGranny2Precision.Pc53, precision, token);
        const float first = 0;
        const float last = .00020833335f;
        var admitted = SceneGranny2SrtBounds.EncloseDefined(source, first, last, token);
        var full = new Node[16];
        SceneGranny2SrtTaylor.EncloseAdmitted(source, first, last, admitted.RotationSigns, full, token);

        Assert.All(full, node => Assert.True(node.IsFinite));
        for (var lane = 3; lane < 7; lane++)
        {
            Assert.InRange(full[lane].Value.High - full[lane].Value.Low, 0, .0001);
        }

        foreach (var seconds in new[] { first, last })
        {
            var endpoint = new Node[16];
            SceneGranny2SrtTaylor.EncloseAdmitted(source, seconds, seconds, admitted.RotationSigns, endpoint, token);
            for (var lane = 0; lane < full.Length; lane++)
            {
                Assert.InRange(endpoint[lane].Value.Low, full[lane].Value.Low, full[lane].Value.High);
                Assert.InRange(endpoint[lane].Value.High, full[lane].Value.Low, full[lane].Value.High);
                Assert.InRange(endpoint[lane].First.Low, full[lane].First.Low, full[lane].First.High);
                Assert.InRange(endpoint[lane].First.High, full[lane].First.Low, full[lane].First.High);
            }

            AssertFrameContained(source, seconds, endpoint);
        }

        for (var sample = 0; sample <= 32; sample++)
        {
            AssertFrameContained(source, (float)((double)last * sample / 32), full);
        }

        Assert.Equal(before, rotation.ControlPoints);
    }

    /// <summary>
    ///     Identical controls produce a constant reference while the original weighted runtime still retains its error
    ///     allowance.
    /// </summary>
    /// <param name="degree">The native linear or quadratic source degree.</param>
    /// <param name="precision">The arithmetic policy charged independently of the ideal constant reference.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void EqualControlsRetainNearZeroReferenceDerivativesAndNativeError(int degree,
        SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 1, [0, 1, 2], [.75f, .75f, .75f], degree == 2 ? 2 : 0);
        var nodes = new Node[1];
        SceneGranny2CurveTaylor.Enclose(curve, .125f, .875f, precision, false, nodes,
            TestContext.Current.CancellationToken);

        Assert.True(nodes[0].IsFinite);
        Assert.InRange(.75, nodes[0].Value.Low, nodes[0].Value.High);
        Assert.InRange(nodes[0].Value.High - nodes[0].Value.Low, 0, 1e-12);
        Assert.InRange(0d, nodes[0].First.Low, nodes[0].First.High);
        Assert.InRange(0d, nodes[0].Second.Low, nodes[0].Second.High);
        Assert.InRange(nodes[0].First.Magnitude(), 0, 1e-10);
        Assert.InRange(nodes[0].Second.Magnitude(), 0, 1e-10);
        Assert.True(nodes[0].Error > 0);
        AssertNumericSamples(curve, precision, .125f, .875f, nodes[0]);
    }

    /// <summary>A large common control offset does not become spurious motion in the independent first-span polynomial.</summary>
    /// <param name="degree">The original interpolation degree.</param>
    /// <param name="precision">The native runtime policy surrounding the common ideal reference.</param>
    [Theory]
    [InlineData(1, SceneGranny2Precision.Pc24)]
    [InlineData(2, SceneGranny2Precision.Pc24)]
    [InlineData(1, SceneGranny2Precision.Pc53)]
    [InlineData(2, SceneGranny2Precision.Pc53)]
    public void CommonOffsetPreservesAnalyticalValueAndDerivativeBounds(int degree, SceneGranny2Precision precision)
    {
        var curve = new SceneGrannyCurve(degree, 1, [0, 1, 2, 3], [1024, 1024.25f, 1024.5f, 1024.75f],
            degree == 2 ? 3 : 0);
        var full = new Node[1];
        var endpoint = new Node[1];
        var token = TestContext.Current.CancellationToken;
        SceneGranny2CurveTaylor.Enclose(curve, .125f, .875f, precision, false, full, token);

        Assert.InRange(full[0].Value.High - full[0].Value.Low, 0, .3);
        Assert.InRange(full[0].First.High - full[0].First.Low, 0, .2);
        Assert.InRange(full[0].Second.High - full[0].Second.Low, 0, 1e-10);
        for (var sample = 0; sample <= 8; sample++)
        {
            var seconds = .125f + .75f * sample / 8;
            // Repeated first control makes the quadratic reference 1024 + t²/8; the linear one is 1024 + t/4.
            var expectedValue = degree == 1 ? 1024 + seconds / 4d : 1024 + (double)seconds * seconds / 8;
            var expectedFirst = degree == 1 ? .25 : seconds / 4d;
            var expectedSecond = degree == 1 ? 0 : .25;
            AssertContains(full[0].Value, expectedValue);
            AssertContains(full[0].First, expectedFirst);
            AssertContains(full[0].Second, expectedSecond);
            SceneGranny2CurveTaylor.Enclose(curve, seconds, seconds, precision, false, endpoint, token);
            AssertContains(endpoint[0].Value, expectedValue);
            AssertContains(endpoint[0].First, expectedFirst);
            AssertContains(endpoint[0].Second, expectedSecond);
        }

        AssertNumericSamples(curve, precision, .125f, .875f, full[0]);
    }

    /// <summary>Checks all sixteen stored native frame lanes against a completed source Taylor enclosure.</summary>
    /// <param name="source">The unchanged native source track.</param>
    /// <param name="seconds">Actual source sample time.</param>
    /// <param name="nodes">The full-window or endpoint reference and retained execution error.</param>
    private static void AssertFrameContained(SceneGranny2SrtCurve source, float seconds, Node[] nodes)
    {
        var token = TestContext.Current.CancellationToken;
        var frame = SceneGranny2FrameBounds.FromFrame(source.SampleFrame(seconds, token), token);
        for (var lane = 0; lane < nodes.Length; lane++)
        {
            Assert.InRange(frame.Lanes[lane].Low, nodes[lane].LowInclusive, nodes[lane].HighInclusive);
        }
    }

    /// <summary>Checks independent native numeric samples without differentiating the rounded runtime values.</summary>
    /// <param name="curve">The original one-component source.</param>
    /// <param name="precision">Its arithmetic policy.</param>
    /// <param name="first">The first stored sample time.</param>
    /// <param name="last">The final stored sample time.</param>
    /// <param name="node">The complete full-window reference and runtime error.</param>
    private static void AssertNumericSamples(SceneGrannyCurve curve, SceneGranny2Precision precision,
        float first, float last, Node node)
    {
        var sample = new float[1];
        for (var index = 0; index <= 32; index++)
        {
            var seconds = (float)(first + ((double)last - first) * index / 32);
            SceneGranny2NumericSampler.Sample(curve, seconds, precision, sample, TestContext.Current.CancellationToken);
            Assert.InRange(sample[0], node.LowInclusive, node.HighInclusive);
        }
    }

    /// <summary>Checks a value or derivative from an independently expanded source polynomial.</summary>
    /// <param name="bound">The computed outward reference enclosure.</param>
    /// <param name="value">The analytic value.</param>
    private static void AssertContains(Bound bound, double value)
    {
        Assert.InRange(value, bound.Low, bound.High);
    }
}
