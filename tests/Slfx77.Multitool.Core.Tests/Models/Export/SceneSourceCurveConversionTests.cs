// SPDX-License-Identifier: 0BSD

using System.Collections;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks target-independent derivative conversion against original source sampling and boundary rules.</summary>
public sealed class SceneSourceCurveConversionTests
{
    /// <summary>Signed, unequal intervals scale each side separately while keeping vector values and source buffers intact.</summary>
    [Fact]
    public void HermiteRetainsSignedTimesUnequalIntervalsAndSamples()
    {
        float[] times = [-3, -1, 2];
        float[] values = [99, -99, 1, 2, 4, -2, 6, -4, 5, 7, 9, 3, -3, 12, 9, -1, 88, 77];
        var originalTimes = times.ToArray();
        var originalValues = values.ToArray();
        var token = TestContext.Current.CancellationToken;
        SceneSourceCurveConversion.Validate(times, values, 2, SceneInterpolation.Hermite, null, null, token);

        var actual = SceneSourceCurveConversion.Lower(times, values, 2, SceneInterpolation.Hermite, null, null, token);

        Assert.Equal(SceneInterpolation.CubicSpline, actual.Interpolation);
        Assert.Equal(new float[] { 0, 0, 1, 2, 2, -1, 3, -2, 5, 7, 3, 1, -1, 4, 9, -1, 0, 0 }, actual.Values);
        var source = new SceneCurve(2, times, values, SceneInterpolation.Hermite);
        var converted = new SceneCurve(2, times, actual.Values, actual.Interpolation);
        Span<float> expected = stackalloc float[2];
        Span<float> sampled = stackalloc float[2];
        foreach (var time in new[] { -5, -3, -2.5f, -1, -.25f, 1, 2, 5 })
        {
            source.Sample(time, expected, token);
            converted.Sample(time, sampled, token);
            for (var component = 0; component < 2; component++)
            {
                Assert.InRange(Math.Abs(expected[component] - sampled[component]), 0, .000001f);
            }
        }

        Assert.Equal(originalTimes, times);
        Assert.Equal(originalValues, values);
        Assert.NotSame(values, actual.Values);
    }

    /// <summary>Named TBC continuity and bias keep their distinct effects after adjacent interval conversion.</summary>
    [Fact]
    public void TbcUsesNamedInteriorParametersAndExplicitBoundaries()
    {
        float[] times = [-2, -.75f, 0];
        float[] values = [0, 4, 10];
        SceneTbcParameters[] parameters = [new(0, 0, 0), new(0, .5f, -.25f), new(0, 0, 0)];
        var endpoints = new SceneTbcEndpointTangents([5], [-3]);
        var token = TestContext.Current.CancellationToken;
        SceneSourceCurveConversion.Validate(times, values, 1, SceneInterpolation.Tbc, parameters, endpoints, token);

        var actual =
            SceneSourceCurveConversion.Lower(times, values, 1, SceneInterpolation.Tbc, parameters, endpoints, token);

        Assert.Equal(SceneInterpolation.CubicSpline, actual.Interpolation);
        Assert.Equal(new[] { 0, 0, 4, 6.375f, 4, 4.125f, -4, 10, 0 }, actual.Values);
        Assert.Equal(new[] { -2, -.75f, 0 }, times);
        Assert.Equal(new float[] { 0, 4, 10 }, values);
        Assert.Equal(.5f, parameters[1].Continuity);
        Assert.Equal(-.25f, parameters[1].Bias);
        Assert.Equal(new float[] { 5 }, endpoints.StartOutgoing);
        Assert.Equal(new float[] { -3 }, endpoints.EndIncoming);
    }

    /// <summary>A singleton retains an ordinary non-unit width-four value and discards only unused tangent storage.</summary>
    /// <param name="interpolation">The original source tangent policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public void SingletonBecomesStepWithoutNormalization(SceneInterpolation interpolation)
    {
        float[] value = [.5f, 1, 2, 3];
        var values = interpolation == SceneInterpolation.Hermite
            ? new[] { float.MaxValue, 7, 8, 9, .5f, 1, 2, 3, 9, 8, 7, float.MaxValue }
            : value;
        SceneTbcParameters[]? parameters =
            interpolation == SceneInterpolation.Tbc ? [new SceneTbcParameters(0, .5f, -.25f)] : null;
        var token = TestContext.Current.CancellationToken;
        SceneSourceCurveConversion.Validate([-4], values, 4, interpolation, parameters, null, token);

        var actual = SceneSourceCurveConversion.Lower([-4], values, 4, interpolation, parameters, null, token);

        Assert.Equal(SceneInterpolation.Step, actual.Interpolation);
        Assert.Equal(value, actual.Values);
        Assert.NotSame(values, actual.Values);
    }

    /// <summary>Both admission and emission refuse to replace a nonzero tangent with infinity or zero.</summary>
    /// <param name="underflow">Whether the finite source derivative vanishes instead of overflowing.</param>
    /// <param name="interpolation">The source tangent policy.</param>
    [Theory]
    [InlineData(false, SceneInterpolation.Hermite)]
    [InlineData(true, SceneInterpolation.Hermite)]
    [InlineData(false, SceneInterpolation.Tbc)]
    [InlineData(true, SceneInterpolation.Tbc)]
    public void UnrepresentableDerivativesAreRefused(bool underflow, SceneInterpolation interpolation)
    {
        float[] times = [0, underflow ? float.MaxValue : float.Epsilon];
        var tangent = underflow ? float.Epsilon : float.MaxValue;
        float[] values = interpolation == SceneInterpolation.Hermite ? [0, 0, tangent, 0, 1, 0] : [0, 1];
        SceneTbcParameters[]? parameters = interpolation == SceneInterpolation.Tbc
            ? [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)]
            : null;
        var endpoints = interpolation == SceneInterpolation.Tbc ? new SceneTbcEndpointTangents([tangent], [0]) : null;
        var original = values.ToArray();
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<NotSupportedException>(() => SceneSourceCurveConversion.Validate(times, values, 1,
            interpolation, parameters, endpoints, token));
        Assert.Throws<NotSupportedException>(() => SceneSourceCurveConversion.Lower(times, values, 1,
            interpolation, parameters, endpoints, token));

        Assert.Equal(original, values);
    }

    /// <summary>Cancellation during a real traversal never publishes the partially constructed derived array.</summary>
    /// <param name="emit">Whether this traversal allocates output rather than checking representability.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationDuringTraversalKeepsSourceAndOutputUnpublished(bool emit)
    {
        using var cancellation = new CancellationTokenSource();
        float[] values = [0, 1, 2, 3, 4, 0];
        var source = new CancelingValues(values, cancellation);
        float[]? published = null;

        Assert.ThrowsAny<OperationCanceledException>(() =>
        {
            if (emit)
            {
                published = SceneSourceCurveConversion.Lower([0, 2], source, 1,
                    SceneInterpolation.Hermite, null, null, cancellation.Token).Values;
            }
            else
            {
                SceneSourceCurveConversion.Validate([0, 2], source, 1,
                    SceneInterpolation.Hermite, null, null, cancellation.Token);
            }
        });

        Assert.Null(published);
        Assert.Equal(new float[] { 0, 1, 2, 3, 4, 0 }, values);
    }

    /// <summary>Existing cancellation is observed even before inspecting the source payload's immediate shape.</summary>
    [Fact]
    public void CancellationBeforeConversionIsObservedByBothEntries()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => SceneSourceCurveConversion.Validate([0], [0, 1, 0], 1,
            SceneInterpolation.Hermite, null, null, cancellation.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => SceneSourceCurveConversion.Lower([0], [0, 1, 0], 1,
            SceneInterpolation.Hermite, null, null, cancellation.Token));
    }

    /// <summary>Exposes immutable values while signaling cancellation on the first used outgoing tangent.</summary>
    /// <param name="values">Original source data retained without mutation.</param>
    /// <param name="cancellation">The independently owned cancellation source for this test.</param>
    private sealed class CancelingValues(float[] values, CancellationTokenSource cancellation) : IReadOnlyList<float>
    {
        /// <summary>The exact source extent.</summary>
        public int Count => values.Length;

        /// <summary>Returns the original scalar while canceling at the first conversion segment.</summary>
        /// <param name="index">The source scalar index.</param>
        public float this[int index]
        {
            get
            {
                if (index == 2)
                {
                    cancellation.Cancel();
                }

                return values[index];
            }
        }

        /// <summary>Enumerates the unchanged underlying source values.</summary>
        /// <returns>The original array's read-only enumeration.</returns>
        public IEnumerator<float> GetEnumerator()
        {
            return ((IEnumerable<float>)values).GetEnumerator();
        }

        /// <summary>Provides the same immutable sequence to nongeneric callers.</summary>
        /// <returns>The original value enumerator.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
