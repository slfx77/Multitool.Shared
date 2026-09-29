// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks component packing independently of morph identities and property-export interpretation.</summary>
public sealed class ModelGltfNumericPackingTests
{
    /// <summary>Independent already-lowered RGB and alpha clocks share union knots while untouched components retain rest.</summary>
    [Fact]
    public void IndependentRgbAndAlphaKnotsRetainRestAndCountSharedBuffersOnce()
    {
        float[] rgbTimes = [0, 2];
        float[] rgbValues = [-2, 3, 4, 2, 7, 8];
        var rgb = new ModelGltfNumericCurve(rgbTimes, rgbValues, 3, SceneInterpolation.Linear);
        var alpha = new ModelGltfNumericCurve([.5f, 1.5f], [.25f, .75f], 1, SceneInterpolation.Linear);
        ModelGltfNumericComponent[] components = [new(rgb, 0, 0), new(rgb, 1, 1), new(rgb, 2, 2), new(alpha, 0, 3)];
        float[] rest = [100, 101, 102, 103, 42];
        var token = TestContext.Current.CancellationToken;

        var admitted = ModelGltfNumericPacking.Build(components, 5, rest, false, token,
            out var plannedKeys, out var plannedBytes, out var plannedError);
        var output = ModelGltfNumericPacking.Build(components, 5, rest, true, token,
            out var keys, out var bytes, out var error)!;

        Assert.Null(admitted);
        Assert.Equal(5, output.Width);
        Assert.Equal(SceneInterpolation.Linear, output.Interpolation);
        Assert.Equal(new[] { 0, .5f, 1.5f, 2 }, output.Times);
        Assert.Equal(new[]
        {
            -2, 3, 4, .25f, 42, -1, 4, 5, .25f, 42,
            1, 6, 7, .75f, 42, 2, 7, 8, .75f, 42
        }, output.Values);
        Assert.Equal(4, keys);
        Assert.Equal(576, bytes);
        Assert.Equal((plannedKeys, plannedBytes, plannedError), (keys, bytes, error));
        Assert.InRange(error, 0, ModelGltfNumericPacking.DefaultAllowedError);
        Assert.Same(rgbTimes, rgb.Times);
        Assert.Same(rgbValues, rgb.Values);
        Assert.Equal(new float[] { -2, 3, 4, 2, 7, 8 }, rgbValues);
        Assert.Equal(new float[] { 100, 101, 102, 103, 42 }, rest);
    }

    /// <summary>Width-four input remains ordinary signed numeric components when reordered into an output vector.</summary>
    [Fact]
    public void FourComponentValuesAreReorderedWithoutNormalizationOrSignCorrection()
    {
        var curve = new ModelGltfNumericCurve([0, 1], [2, -4, 6, -8, -2, 4, -6, 8], 4, SceneInterpolation.Linear);
        var output = ModelGltfNumericPacking.Build(
            [
                new ModelGltfNumericComponent(curve, 3, 0), new ModelGltfNumericComponent(curve, 2, 1),
                new ModelGltfNumericComponent(curve, 1, 2), new ModelGltfNumericComponent(curve, 0, 3)
            ],
            4, null, true, TestContext.Current.CancellationToken, out _, out _, out _)!;
        Assert.Equal(new float[] { -8, 6, -4, 2, 8, -6, 4, -2 }, output.Values);
        Assert.Equal(SceneInterpolation.Linear, output.Interpolation);
    }

    /// <summary>Union subdivision preserves different incoming and outgoing derivatives and constant-component tangents.</summary>
    [Fact]
    public void CubicSubdivisionRetainsOneSidedDerivativesAndEndpointHolds()
    {
        var cubic = new ModelGltfNumericCurve([0, 1, 2],
            [999, 888, 0, 5, 1, 0, 1, 0, 1, 5, -2, 0, -2, 0, -1, 5, 999, 888],
            2, SceneInterpolation.CubicSpline);
        var linear = new ModelGltfNumericCurve([.5f, 1.5f], [9, 10], 1, SceneInterpolation.Linear);
        var output = ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(cubic, 0, 0), new ModelGltfNumericComponent(linear, 0, 1)],
            3, [0, 0, 3], true, TestContext.Current.CancellationToken, out _, out _, out var error)!;

        Assert.Equal(SceneInterpolation.CubicSpline, output.Interpolation);
        Assert.Equal(new[] { 0, .5f, 1, 1.5f, 2 }, output.Times);
        Assert.InRange(error, 0, ModelGltfNumericPacking.DefaultAllowedError);
        float[] expected = [0, .5f, 1, 0, -1];
        for (var key = 0; key < output.Times.Count; key++)
        {
            Assert.InRange(Math.Abs(expected[key] - (double)Value(output, key, 1, 0)),
                0, ModelGltfNumericPacking.DefaultAllowedError);
            Assert.Equal(3, Value(output, key, 1, 2));
            Assert.Equal(0, Value(output, key, 0, 2));
            Assert.Equal(0, Value(output, key, 2, 2));
        }

        Assert.Equal(1, Value(output, 2, 0, 0));
        Assert.Equal(-2, Value(output, 2, 2, 0));
        Assert.Equal(0, Value(output, 0, 0, 0));
        Assert.Equal(0, Value(output, 4, 2, 0));
        Assert.Equal(0, Value(output, 1, 0, 1));
        Assert.Equal(1, Value(output, 1, 2, 1));
        Assert.Equal(1, Value(output, 3, 0, 1));
        Assert.Equal(0, Value(output, 3, 2, 1));
    }

    /// <summary>Only mapped components impose interpolation policy; unused STEP motion cannot block a held component.</summary>
    [Fact]
    public void HeldMappedStepComponentCanShareContinuousOutput()
    {
        var step = new ModelGltfNumericCurve([0, 1], [7, 0, 7, 1], 2, SceneInterpolation.Step);
        var linear = new ModelGltfNumericCurve([0, 1], [0, 1], 1, SceneInterpolation.Linear);
        var output = ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(step, 0, 0), new ModelGltfNumericComponent(linear, 0, 1)], 2, null, true,
            TestContext.Current.CancellationToken, out _, out _, out _)!;
        Assert.Equal(SceneInterpolation.Linear, output.Interpolation);
        Assert.Equal(new float[] { 7, 0, 7, 1 }, output.Values);

        var error = Assert.Throws<NotSupportedException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(step, 1, 0), new ModelGltfNumericComponent(linear, 0, 1)], 2, null, false,
            TestContext.Current.CancellationToken,
            out _, out _, out _));
        Assert.Contains("STEP and continuous", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Working-byte and union-key bounds apply during planning as well as output construction.</summary>
    /// <param name="emit">Whether the caller requests an output buffer.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NumericBudgetsHaveExactBoundaries(bool emit)
    {
        var curve = new ModelGltfNumericCurve([0, 1], [0, 1], 1, SceneInterpolation.Linear);
        var token = TestContext.Current.CancellationToken;
        _ = ModelGltfNumericPacking.Build([new ModelGltfNumericComponent(curve, 0, 0)], 1, null, emit, token,
            out var keys, out var bytes, out _, maximumWorkingBytes: 208);
        Assert.Equal(2, keys);
        Assert.Equal(208, bytes);
        Assert.Throws<NotSupportedException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(curve, 0, 0)],
            1, null, emit, token, out _, out _, out _, maximumWorkingBytes: 207));

        var offset = new ModelGltfNumericCurve([.5f, 1.5f], [0, 1], 1, SceneInterpolation.Linear);
        Assert.Throws<NotSupportedException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(curve, 0, 0), new ModelGltfNumericComponent(offset, 0, 1)],
            2, null, emit, token, out _, out _, out _, maximumKeys: 2));
        Assert.Throws<NotSupportedException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(curve, 0, 0)],
            int.MaxValue, null, emit, token, out _, out _, out _));
    }

    /// <summary>A caller's precision allowance cannot be bypassed by successful key collection.</summary>
    [Fact]
    public void NonrepresentableSubdivisionRequiresItsDeclaredErrorAllowance()
    {
        var curve = new ModelGltfNumericCurve([0, 3], [0, 1], 1, SceneInterpolation.Linear);
        var held = new ModelGltfNumericCurve([1], [0], 1, SceneInterpolation.Step);
        ModelGltfNumericComponent[] components = [new(curve, 0, 0), new(held, 0, 1)];
        var token = TestContext.Current.CancellationToken;
        _ = ModelGltfNumericPacking.Build(components, 2, null, false, token, out _, out _, out var error);
        Assert.True(error > 0);
        Assert.Throws<NotSupportedException>(() => ModelGltfNumericPacking.Build(components, 2, null,
            false, token, out _, out _, out _, 0));
    }

    /// <summary>Cancellation propagates before publication while all borrowed curve and rest buffers remain unchanged.</summary>
    /// <param name="emit">Whether the canceled caller requested output buffers.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationLeavesBorrowedInputsUnchanged(bool emit)
    {
        float[] times = [0, 1];
        float[] values = [-2, 4];
        float[] rest = [9, 10];
        var curve = new ModelGltfNumericCurve(times, values, 1, SceneInterpolation.Linear);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(curve, 0, 0)], 2,
            rest, emit, cancellation.Token, out _, out _, out _));
        Assert.Equal(new float[] { 0, 1 }, times);
        Assert.Equal(new float[] { -2, 4 }, values);
        Assert.Equal(new float[] { 9, 10 }, rest);
    }

    /// <summary>Duplicate destination components cannot silently overwrite one independently sampled source.</summary>
    [Fact]
    public void DuplicateOutputComponentsRefuse()
    {
        var curve = new ModelGltfNumericCurve([0, 1], [0, 1], 1, SceneInterpolation.Linear);
        Assert.Throws<InvalidDataException>(() => ModelGltfNumericPacking.Build(
            [new ModelGltfNumericComponent(curve, 0, 0), new ModelGltfNumericComponent(curve, 0, 0)],
            2, null, true, TestContext.Current.CancellationToken, out _, out _, out _));
    }

    /// <summary>Reads one component of an emitted cubic key using the interchange vector layout.</summary>
    /// <param name="curve">The packed cubic curve.</param>
    /// <param name="key">The original union-knot ordinal.</param>
    /// <param name="part">Incoming zero, value one, or outgoing two.</param>
    /// <param name="component">The complete output component identity.</param>
    /// <returns>The emitted finite Float32 scalar.</returns>
    private static float Value(ModelGltfNumericCurve curve, int key, int part, int component)
    {
        return curve.Values[(key * 3 + part) * curve.Width + component];
    }
}
