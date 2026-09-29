// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks component TBC math without inventing an engine boundary or rotation policy.</summary>
public sealed class SceneTbcTangentsTests
{
    private static readonly SceneTbcParameters Neutral = new(0, 0, 0);
    private static readonly float[] PreservedTimes = [0, 1.25f, 2];
    private static readonly float[] PreservedValues = [0, 4, 10];
    private static readonly float[] StartBoundary = [7, -2, 3];
    private static readonly float[] EndBoundary = [-4, 8, 6];
    private static readonly float[] PreservedOutput = [41, 42];

    /// <summary>
    ///     Named continuity and bias affect the measured incoming formula distinctly, with separate unequal-interval
    ///     scales.
    /// </summary>
    [Fact]
    public void InteriorTangentsUseNamedParametersAndUnequalIntervalAdjustment()
    {
        float[] times = [0, 1.25f, 2];
        float[] values = [0, 4, 10];
        SceneTbcParameters[] parameters = [Neutral, new(0, .5f, -.25f), Neutral];
        var actual = SceneTbcTangents.GetComponent(times, values, 1, parameters, null, 1, 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(7.96875f, actual.Incoming);
        Assert.Equal(3.09375f, actual.Outgoing);
        parameters[1] = new SceneTbcParameters(0, -.25f, .5f);
        var swapped = SceneTbcTangents.GetComponent(times, values, 1, parameters, null, 1, 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(6.09375f, swapped.Incoming);
        Assert.NotEqual(actual.Incoming, swapped.Incoming);
        Assert.Equal(PreservedTimes, times);
        Assert.Equal(PreservedValues, values);
    }

    /// <summary>Arbitrary component widths and a uniform change in time units retain normalized-segment tangents.</summary>
    [Fact]
    public void VectorAndScalarAccessAgreeWithoutFixedWidthOrTimeUnitDependence()
    {
        float[] times = [0, 2, 3];
        float[] scaledTimes = [-10, 10, 20];
        float[] values = [0, 2, 4, 6, 8, 4, 2, 2, 10, -4, 10, 0, -4, 11, 2];
        SceneTbcParameters[] parameters = [Neutral, Neutral, Neutral];
        var incoming = new float[6];
        var outgoing = new float[6];
        incoming[5] = 17;
        outgoing[5] = 23;
        SceneTbcTangents.Get(times, values, 5, parameters, null, 1, incoming, outgoing,
            TestContext.Current.CancellationToken);
        for (var component = 0; component < 5; component++)
        {
            var difference = values[10 + component] - values[component];
            Assert.Equal((float)(difference * (2d / 3d)), incoming[component]);
            Assert.Equal((float)(difference / 3d), outgoing[component]);
            var scalar = SceneTbcTangents.GetComponent(scaledTimes, values, 5, parameters, null, 1, component,
                TestContext.Current.CancellationToken);
            Assert.Equal(incoming[component], scalar.Incoming);
            Assert.Equal(outgoing[component], scalar.Outgoing);
        }

        Assert.Equal(17, incoming[5]);
        Assert.Equal(23, outgoing[5]);
    }

    /// <summary>
    ///     Boundary vectors are independently owned and used directly; unused boundary sides are zero without time
    ///     rescaling.
    /// </summary>
    [Fact]
    public void ExplicitBoundariesOwnTheirValuesAndDoNotGuessNeighbors()
    {
        float[] start = [7, -2, 3];
        float[] end = [-4, 8, 6];
        var endpoints = new SceneTbcEndpointTangents(start, end);
        start[0] = 999;
        end[0] = 999;
        float[] times = [-5, 1, 4];
        float[] values = [0, 1, 2, 10, 20, 30, 50, 60, 70];
        SceneTbcParameters[] parameters = [new(2, 3, -4), Neutral, new(-5, 6, 7)];
        var incoming = new float[3];
        var outgoing = new float[3];
        SceneTbcTangents.Get(times, values, 3, parameters, endpoints, 0, incoming, outgoing,
            TestContext.Current.CancellationToken);
        Assert.All(incoming, static value => Assert.Equal(0, value));
        Assert.Equal(StartBoundary, outgoing);
        SceneTbcTangents.Get(times, values, 3, parameters, endpoints, 2, incoming, outgoing,
            TestContext.Current.CancellationToken);
        Assert.Equal(EndBoundary, incoming);
        Assert.All(outgoing, static value => Assert.Equal(0, value));
        Assert.Equal(StartBoundary, endpoints.StartOutgoing);
        Assert.Equal(EndBoundary, endpoints.EndIncoming);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)endpoints.StartOutgoing)[0] = 0);
        Assert.Throws<NotSupportedException>(() => ((IList<float>)endpoints.EndIncoming)[0] = 0);
    }

    /// <summary>A lone key has no interpolation segments and needs no fabricated boundary controls.</summary>
    [Fact]
    public void SingleKeyReturnsZeroOnBothSidesWithoutEndpoints()
    {
        float[] incoming = [41, 42];
        float[] outgoing = [41, 42];
        SceneTbcTangents.Get([-17], [6, -3], 2, [new SceneTbcParameters(2, -4, 8)], null, 0, incoming, outgoing,
            TestContext.Current.CancellationToken);
        Assert.All(incoming, static value => Assert.Equal(0, value));
        Assert.All(outgoing, static value => Assert.Equal(0, value));
    }

    /// <summary>Two-key curves use only explicit boundary tangents; neither endpoint's TCB values imply a neighbor convention.</summary>
    [Fact]
    public void TwoKeysRequireAndUseOnlySuppliedBoundaryTangents()
    {
        float[] times = [0, 20];
        float[] values = [-2, 15];
        SceneTbcParameters[] parameters = [new(2, -3, 4), new(-5, 6, -7)];
        var endpoints = new SceneTbcEndpointTangents([12], [-9]);
        var first = SceneTbcTangents.GetComponent(times, values, 1, parameters, endpoints, 0, 0,
            TestContext.Current.CancellationToken);
        var last = SceneTbcTangents.GetComponent(times, values, 1, parameters, endpoints, 1, 0,
            TestContext.Current.CancellationToken);
        Assert.Equal((0f, 12f), first);
        Assert.Equal((-9f, 0f), last);
        Assert.Throws<ArgumentException>(() => SceneTbcTangents.GetComponent(times, values, 1, parameters, null, 0, 0,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneTbcTangents.GetComponent(times, values, 1, parameters, null, 1, 0,
            TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Finite named parameters preserve their original range and signed zero; invalid boundary payloads fail
    ///     explicitly.
    /// </summary>
    [Fact]
    public void ParametersAndBoundariesRejectOnlyInvalidNumericPayloads()
    {
        var parameters = new SceneTbcParameters(2, -3, -0.0f);
        Assert.Equal(2, parameters.Tension);
        Assert.Equal(-3, parameters.Continuity);
        Assert.Equal(BitConverter.SingleToInt32Bits(-0.0f), BitConverter.SingleToInt32Bits(parameters.Bias));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTbcParameters(invalid, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTbcParameters(0, invalid, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTbcParameters(0, 0, invalid));
            Assert.Throws<ArgumentException>(() => new SceneTbcEndpointTangents([invalid], [0]));
            Assert.Throws<ArgumentException>(() => new SceneTbcEndpointTangents([0], [invalid]));
        }

        Assert.Throws<ArgumentException>(() => new SceneTbcEndpointTangents([], []));
        Assert.Throws<ArgumentException>(() => new SceneTbcEndpointTangents([0], [0, 1]));
        Assert.Throws<ArgumentNullException>(() => new SceneTbcEndpointTangents(null!, [0]));
    }

    /// <summary>Double intermediates admit wide finite time spans, while nonfinite result values are never returned.</summary>
    [Fact]
    public void ExtremeIntervalsAndTangentOverflowAreHandledExplicitly()
    {
        var actual = SceneTbcTangents.GetComponent([float.MinValue, 0, float.MaxValue], [-2, 0, 2], 1,
            [Neutral, Neutral, Neutral], null, 1, 0, TestContext.Current.CancellationToken);
        Assert.Equal((2f, 2f), actual);
        Assert.Throws<ArithmeticException>(() => SceneTbcTangents.GetComponent([0, 1, 2], [-2, 0, 2], 1,
            [Neutral, new SceneTbcParameters(float.MinValue, 0, 0), Neutral], null, 1, 0,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneTbcTangents.GetComponent([0, 0, 1], [0, 1, 2], 1,
            [Neutral, Neutral, Neutral], null, 1, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Extreme unequal intervals cannot silently erase a nonzero incoming tangent when converting it to Float32.</summary>
    [Fact]
    public void NonzeroTangentUnderflowIsRejectedWhileExactZeroRemainsValid()
    {
        float[] times = [0, float.Epsilon, float.MaxValue];
        SceneTbcParameters[] parameters = [Neutral, Neutral, Neutral];
        Assert.Throws<ArithmeticException>(() => SceneTbcTangents.GetComponent(times, [-1, 0, 1], 1,
            parameters, null, 1, 0, TestContext.Current.CancellationToken));
        var exactZero = SceneTbcTangents.GetComponent(times, [2, 2, 2], 1,
            parameters, null, 1, 0, TestContext.Current.CancellationToken);
        Assert.Equal((0f, 0f), exactZero);
    }

    /// <summary>Cancellation and invalid destination domains fail before writes; vector outputs cannot overlap.</summary>
    [Fact]
    public void CancellationAndImmediateDomainGuardsPreserveUnwrittenStorage()
    {
        float[] incoming = [41, 42];
        float[] outgoing = [41, 42];
        float[] times = [0, 1, 2];
        float[] values = [0, 1, 2, 3, 4, 5];
        SceneTbcParameters[] parameters = [Neutral, Neutral, Neutral];
        Assert.Throws<OperationCanceledException>(() => SceneTbcTangents.Get(times, values, 2, parameters, null, 1,
            incoming, outgoing, new CancellationToken(true)));
        Assert.Throws<OperationCanceledException>(() => SceneTbcTangents.GetComponent(times, values, 2, parameters,
            null, 1,
            0, new CancellationToken(true)));
        Assert.Throws<ArgumentException>(() => SceneTbcTangents.Get(times, values, 2, parameters, null, 1,
            incoming, incoming, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => SceneTbcTangents.Get(times, values, 2, parameters, null, 1,
            incoming.AsSpan(0, 1), outgoing, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneTbcTangents.GetComponent(times, values, 2, parameters,
            null, 1,
            2, TestContext.Current.CancellationToken));
        Assert.Equal(PreservedOutput, incoming);
        Assert.Equal(PreservedOutput, outgoing);
    }
}
