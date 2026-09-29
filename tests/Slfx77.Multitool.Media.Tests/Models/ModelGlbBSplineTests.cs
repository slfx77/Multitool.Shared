// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks emitted GLB spline channels using serialized keys and independent glTF interpolation.</summary>
public sealed class ModelGlbBSplineTests : IProgress<ModelWriteProgress>
{
    private static readonly short[] CompactControls =
    [
        -32768, 0, 32767, -16000, 9000, 14000, 8000, -12000, 23000, 20000, 15000, -4000, 32767, 24000, -22000, 0,
        -32768, 17000
    ];

    private static readonly float[] OverflowControls =
        [0, 0, 0, float.MaxValue, 0, 0, float.MaxValue, 0, 0, float.MaxValue, 0, 0];

    private static readonly float[] UnderflowControls =
        [0, 0, 0, float.Epsilon, 0, 0, float.Epsilon, 0, 0, float.Epsilon, 0, 0];

    private static readonly float[] SingularRotationControls = [0, 0, 0, 1, 0, 0, 0, -1];

    private static readonly float[] BoundControls =
        [0.125f, -3.25f, 8.0625f, 2.75f, 1.125f, -4.3125f, 6.625f, -2.875f, 3.375f, -1.0625f, 4.75f, 0.15625f];

    private CancellationTokenSource? _cancelAtLower;

    /// <summary>Cancels synchronously at the writer's lowering boundary.</summary>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        if (value.Phase == "lower") _cancelAtLower?.Cancel();
    }

    /// <summary>Each polynomial degree uses its matching GLB interpolation and retains nonuniformly rounded span times.</summary>
    /// <param name="degree">The source polynomial degree.</param>
    /// <param name="property">The independently exercised transform component.</param>
    [Theory]
    [InlineData(0, SceneTransformProperty.Translation)]
    [InlineData(1, SceneTransformProperty.Translation)]
    [InlineData(2, SceneTransformProperty.Translation)]
    [InlineData(3, SceneTransformProperty.Translation)]
    [InlineData(0, SceneTransformProperty.Scale)]
    [InlineData(1, SceneTransformProperty.Scale)]
    [InlineData(2, SceneTransformProperty.Scale)]
    [InlineData(3, SceneTransformProperty.Scale)]
    public async Task VectorDegreesPreserveActualSerializedSamples(int degree, SceneTransformProperty property)
    {
        var controls = VectorControls(degree + 3);
        var curve = new SceneBSplineCurve(degree, 3, degree == 0 ? 0 : 0.2f, degree == 0 ? 3 : 2.9f, controls);
        await AssertVectorConversion(curve, property);
        Assert.Equal(controls, curve.ControlPoints);
    }

    /// <summary>
    ///     Compact source controls retain the full signed range and quantization while emitted channels use decoded
    ///     values.
    /// </summary>
    [Fact]
    public async Task CompactCubicControlsPreserveSourceAndDescriptor()
    {
        var curve = new SceneBSplineCurve(3, 3, 0.3f, 3.7f, CompactControls, 1.25f, -2.5f);
        await AssertVectorConversion(curve, SceneTransformProperty.Translation);
        Assert.Equal(CompactControls, curve.QuantizedControlPoints);
        Assert.Empty(curve.ControlPoints);
        Assert.Equal(1.25f, curve.Bias);
        Assert.Equal(-2.5f, curve.Multiplier);
    }

    /// <summary>Zero values and exact nonnegative knots do not spuriously require an error or derivative workaround.</summary>
    [Fact]
    public async Task ZeroCubicWithExactKnotsIsSupported()
    {
        var curve = new SceneBSplineCurve(3, 3, 0, 2, new float[15]);
        await AssertVectorConversion(curve, SceneTransformProperty.Translation);
    }

    /// <summary>
    ///     The published translation bound encloses actual serialized derivative error against an independent
    ///     double-precision source polynomial.
    /// </summary>
    [Fact]
    public async Task PublishedTranslationBoundEnclosesSerializedCurveError()
    {
        var curve = new SceneBSplineCurve(3, 3, 0.3f, 2.9f, BoundControls);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, Document(curve, SceneTransformProperty.Translation));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var bounds = Assert.IsType<ModelFidelityBounds>(SplineRow(plan).Bounds);
        Assert.Equal("meters", bounds.Unit);
        Assert.True(bounds.ObservedError.HasValue);
        var reported = bounds.ObservedError.Value;
        Assert.True(reported > 0);
        var directory = Directory.CreateTempSubdirectory("multitool-spline-reported-bound-").FullName;
        try
        {
            var path = Path.Combine(directory, "bound.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var sampler = Assert.Single(graph.LogicalAnimations).FindTranslationChannel(graph.LogicalNodes[0])
                .GetTranslationSampler();
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
            var keys = sampler.GetCubicKeys().ToArray();
            Assert.Equal(2, keys.Length);
            var duration = (double)curve.StopSeconds - curve.StartSeconds;
            Assert.NotEqual(3 * ((double)BoundControls[3] - BoundControls[0]) / duration, keys[0].Value.TangentOut.X);
            var maximumError = 0d;
            for (var index = 0; index <= 8192; index++)
            {
                var time = curve.StartSeconds + duration * index / 8192;
                var u = (time - curve.StartSeconds) / duration;
                var v = 1 - u;
                var squaredError = 0d;
                for (var component = 0; component < 3; component++)
                {
                    // A clamped cubic with exactly four controls is a Bezier curve. Read the
                    // original Float32 controls as doubles, never through the production sampler.
                    var source = v * v * v * BoundControls[component] +
                                 3 * v * v * u * BoundControls[3 + component] +
                                 3 * v * u * u * BoundControls[6 + component] +
                                 u * u * u * BoundControls[9 + component];
                    var output = SampleCubicComponent(keys, time, component);
                    var difference = source - output;
                    squaredError += difference * difference;
                }

                var error = Math.Sqrt(squaredError);
                Assert.InRange(error, 0, reported);
                maximumError = Math.Max(maximumError, error);
            }

            Assert.True(maximumError > 0);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Quaternion output holds discontinuous values or adaptively interpolates normalized source orientations within
    ///     its declared bound.
    /// </summary>
    /// <param name="degree">Zero gives STEP; continuous source curves use bounded LINEAR output.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task QuaternionChannelsPreserveSampledOrientation(int degree)
    {
        var controls = RotationControls(degree + 3);
        var curve = new SceneBSplineCurve(degree, 4, 0, 3, controls);
        var source = Document(curve, SceneTransformProperty.Rotation);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = SplineRow(plan);
        Assert.Equal("animation.bspline-converted", row.ReasonCode);
        if (degree != 0)
        {
            Assert.NotNull(row.Bounds);
            Assert.True(row.Bounds.IsWithinLimit);
            Assert.InRange(row.Bounds.MaximumError, 0, 0.1);
        }

        var directory = Directory.CreateTempSubdirectory("multitool-spline-rotation-").FullName;
        try
        {
            var path = Path.Combine(directory, "rotation.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var animation = Assert.Single(graph.LogicalAnimations);
            var sampler = animation.FindRotationChannel(graph.LogicalNodes[0]).GetRotationSampler();
            Assert.Equal(degree == 0 ? AnimationInterpolationMode.STEP : AnimationInterpolationMode.LINEAR,
                sampler.InterpolationMode);
            var keys = sampler.GetLinearKeys().ToArray();
            Assert.Equal(curve.StartSeconds, keys[0].Key);
            Assert.Equal(curve.StopSeconds, keys[^1].Key);
            Assert.Equal(curve.StopSeconds, animation.Duration);
            Assert.All(keys, key => Assert.InRange(Math.Abs(key.Value.LengthSquared() - 1), 0, 0.000001f));
            var sample = new float[4];
            for (var index = 0; index <= 768; index++)
            {
                var time = 3f * index / 768;
                curve.Sample(time, sample, TestContext.Current.CancellationToken);
                var expected = new Quaternion(sample[0], sample[1], sample[2], sample[3]);
                var actual = SampleRotation(keys, time, degree == 0);
                Assert.InRange(AngularError(expected, actual), 0, degree == 0 ? 0.001 : 0.1001);
            }

            AssertDescriptor(graph, curve, SceneTransformProperty.Rotation);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(controls, curve.ControlPoints);
        Assert.Empty(source.Animations[0].TransformTracks[0].Times);
    }

    /// <summary>Unsafe output domains are refused before publication, preserving any existing destination.</summary>
    /// <param name="failure">The source issue requiring a deliberate refusal.</param>
    [Theory]
    [InlineData("collapsed knots")]
    [InlineData("overflow derivative")]
    [InlineData("underflow derivative")]
    [InlineData("negative timeline")]
    [InlineData("rounded jump")]
    [InlineData("rounded jump with separated exponents")]
    [InlineData("zero quaternion")]
    public async Task UnrepresentableSplinesCannotPublish(string failure)
    {
        var property = failure == "zero quaternion"
            ? SceneTransformProperty.Rotation
            : SceneTransformProperty.Translation;
        var curve = failure switch
        {
            "collapsed knots" => new SceneBSplineCurve(1, 3, 1, MathF.BitIncrement(1), VectorControls(4)),
            "overflow derivative" => new SceneBSplineCurve(3, 3, 0, float.Epsilon, OverflowControls),
            "underflow derivative" => new SceneBSplineCurve(3, 3, 0, float.MaxValue, UnderflowControls),
            "negative timeline" => new SceneBSplineCurve(1, 3, -1, 1, VectorControls(3)),
            "rounded jump" => new SceneBSplineCurve(0, 3, 0, 1, VectorControls(3)),
            // Its middle knot is (1 + float.Epsilon) / 2, which rounds to 0.5 even in double.
            "rounded jump with separated exponents" => new SceneBSplineCurve(0, 3, float.Epsilon, 1, VectorControls(2)),
            _ => new SceneBSplineCurve(1, 4, 0, 1, SingularRotationControls)
        };
        var writer = new ModelGlbWriter();
        var source = Document(curve, property);
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.Equal("animation.bspline-unrepresentable", SplineRow(plan).ReasonCode);
        var directory = Directory.CreateTempSubdirectory("multitool-spline-refusal-").FullName;
        try
        {
            var path = Path.Combine(directory, "existing.glb");
            await File.WriteAllTextAsync(path, "preserve existing output", TestContext.Current.CancellationToken);
            var skipped =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Skipped, skipped.Outcome);
            Assert.Equal(0, skipped.BytesWritten);
            Assert.Equal("preserve existing output",
                await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            var absentPath = Path.Combine(directory, "not-published.glb");
            await Assert.ThrowsAsync<NotSupportedException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, absentPath), TestContext.Current.CancellationToken));
            Assert.False(File.Exists(absentPath));
            var overwritePlan = await Plan(writer, source, true);
            await Assert.ThrowsAsync<NotSupportedException>(() =>
                writer.WriteAsync(new ModelWriteRequest(overwritePlan, path), TestContext.Current.CancellationToken));
            Assert.Equal("preserve existing output",
                await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Cancellation after admission but before conversion leaves the source and destination untouched.</summary>
    [Fact]
    public async Task CancellationBeforeLoweringPreservesSourceAndOutput()
    {
        var controls = VectorControls(6);
        var curve = new SceneBSplineCurve(3, 3, 0.2f, 2.9f, controls);
        var writer = new ModelGlbWriter();
        var source = Document(curve, SceneTransformProperty.Translation);
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-spline-cancel-").FullName;
        using var cancellation = new CancellationTokenSource();
        _cancelAtLower = cancellation;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "cancelled.glb"), this), cancellation.Token));
            Assert.Empty(Directory.GetFiles(directory));
            Assert.Equal(controls, curve.ControlPoints);
            Assert.Same(curve, source.Animations[0].TransformTracks[0].Spline);
        }
        finally
        {
            _cancelAtLower = null;
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Writes and reloads one vector channel, then compares serialized interpolation against source evaluation.</summary>
    private static async Task AssertVectorConversion(SceneBSplineCurve curve, SceneTransformProperty property)
    {
        var source = Document(curve, property);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = SplineRow(plan);
        Assert.Equal("animation.bspline-converted", row.ReasonCode);
        if (curve.StartSeconds != 0)
        {
            Assert.NotNull(row.Bounds);
            Assert.True(row.Bounds.IsWithinLimit);
            Assert.True(row.Bounds.ObservedError > 0);
            Assert.InRange(row.Bounds.MaximumError, 0,
                property == SceneTransformProperty.Translation ? 0.0005 : 0.000001);
        }

        var directory = Directory.CreateTempSubdirectory("multitool-spline-vector-").FullName;
        try
        {
            var path = Path.Combine(directory, "curve.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var animation = Assert.Single(graph.LogicalAnimations);
            var sampler = property == SceneTransformProperty.Translation
                ? animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler()
                : animation.FindScaleChannel(graph.LogicalNodes[0]).GetScaleSampler();
            var interpolation = curve.Degree switch
            {
                0 => AnimationInterpolationMode.STEP, 1 => AnimationInterpolationMode.LINEAR,
                _ => AnimationInterpolationMode.CUBICSPLINE
            };
            Assert.Equal(interpolation, sampler.InterpolationMode);
            var linear = interpolation == AnimationInterpolationMode.CUBICSPLINE
                ? []
                : sampler.GetLinearKeys().ToArray();
            var cubic = interpolation == AnimationInterpolationMode.CUBICSPLINE ? sampler.GetCubicKeys().ToArray() : [];
            var times = interpolation == AnimationInterpolationMode.CUBICSPLINE
                ? cubic.Select(key => key.Key).ToArray()
                : linear.Select(key => key.Key).ToArray();
            Assert.Equal(curve.ControlPointCount - curve.Degree + 1, times.Length);
            Assert.Equal(curve.StartSeconds, times[0]);
            Assert.Equal(curve.StopSeconds, times[^1]);
            Assert.Equal(curve.StopSeconds, animation.Duration);
            for (var key = 1; key < times.Length; key++) Assert.True(times[key] > times[key - 1]);
            var sample = new float[3];
            var scaleDomain = property == SceneTransformProperty.Scale
                ? Math.Max(1, curve.ControlPoints.Max(value => Math.Abs(value)))
                : 1;
            for (var index = 0; index <= 600; index++)
            {
                var time = (float)(curve.StartSeconds + ((double)curve.StopSeconds - curve.StartSeconds) * index / 600);
                curve.Sample(time, sample, TestContext.Current.CancellationToken);
                var actual = interpolation == AnimationInterpolationMode.CUBICSPLINE
                    ? SampleCubic(cubic, time)
                    : SampleLinear(linear, time, interpolation == AnimationInterpolationMode.STEP);
                var error = Math.Max(Math.Abs((double)sample[0] - actual.X),
                                Math.Max(Math.Abs((double)sample[1] - actual.Y),
                                    Math.Abs((double)sample[2] - actual.Z))) /
                            scaleDomain;
                Assert.InRange(error, 0, property == SceneTransformProperty.Translation ? 0.0005 : 0.000001);
            }

            AssertDescriptor(graph, curve, property);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        var track = source.Animations[0].TransformTracks[0];
        Assert.Empty(track.Times);
        Assert.Empty(track.Values);
        Assert.Same(curve, track.Spline);
        Assert.Equal(SceneInterpolation.BSpline, track.Interpolation);
        Assert.Null(source.Animations[0].DurationSeconds);
    }

    /// <summary>Checks the bounded source descriptor without duplicating source controls in the GLB carrier.</summary>
    private static void AssertDescriptor(ModelRoot graph, SceneBSplineCurve curve, SceneTransformProperty property)
    {
        var clip = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]!;
        var row = clip["transformTracks"]![0]!;
        Assert.Equal(0, row["sourceTrack"]!.GetValue<int>());
        Assert.Equal(0, row["sourceNode"]!.GetValue<int>());
        Assert.Equal(property.ToString(), row["property"]!.GetValue<string>());
        Assert.Equal("BSpline", row["interpolation"]!.GetValue<string>());
        var spline = row["spline"]!.AsObject();
        Assert.Equal(curve.Degree, spline["degree"]!.GetValue<int>());
        Assert.Equal(curve.ComponentCount, spline["componentCount"]!.GetValue<int>());
        Assert.Equal(curve.ControlPointCount, spline["controlPointCount"]!.GetValue<int>());
        Assert.Equal(curve.StartSeconds, spline["startSeconds"]!.GetValue<float>());
        Assert.Equal(curve.StopSeconds, spline["stopSeconds"]!.GetValue<float>());
        Assert.Equal(curve.IsQuantized, spline["isQuantized"]!.GetValue<bool>());
        Assert.Equal(curve.Bias, spline["bias"]?.GetValue<float>());
        Assert.Equal(curve.Multiplier, spline["multiplier"]?.GetValue<float>());
        Assert.False(spline.ContainsKey("controlPoints"));
        Assert.False(spline.ContainsKey("quantizedControlPoints"));
    }

    /// <summary>Evaluates actual serialized cubic tangents with the glTF interval multiplier absent from the vendor sampler.</summary>
    private static Vector3 SampleCubic((float Key, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut) Value)[] keys,
        float time)
    {
        if (time <= keys[0].Key) return keys[0].Value.Value;
        for (var index = 1; index < keys.Length; index++)
        {
            if (time > keys[index].Key) continue;
            var previous = keys[index - 1];
            var next = keys[index];
            var duration = (double)next.Key - previous.Key;
            var u = ((double)time - previous.Key) / duration;
            var u2 = u * u;
            var u3 = u2 * u;
            var a = 2 * u3 - 3 * u2 + 1;
            var b = (u3 - 2 * u2 + u) * duration;
            var c = -2 * u3 + 3 * u2;
            var d = (u3 - u2) * duration;
            return new Vector3(
                (float)(a * previous.Value.Value.X + b * previous.Value.TangentOut.X + c * next.Value.Value.X +
                        d * next.Value.TangentIn.X),
                (float)(a * previous.Value.Value.Y + b * previous.Value.TangentOut.Y + c * next.Value.Value.Y +
                        d * next.Value.TangentIn.Y),
                (float)(a * previous.Value.Value.Z + b * previous.Value.TangentOut.Z + c * next.Value.Value.Z +
                        d * next.Value.TangentIn.Z));
        }

        return keys[^1].Value.Value;
    }

    /// <summary>
    ///     Evaluates one component of a reloaded single GLB segment entirely in double precision, including its duration
    ///     multiplier.
    /// </summary>
    private static double SampleCubicComponent(
        (float Key, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut) Value)[] keys,
        double time, int component)
    {
        var duration = (double)keys[1].Key - keys[0].Key;
        var u = (time - keys[0].Key) / duration;
        var u2 = u * u;
        var u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * keys[0].Value.Value[component] +
               (u3 - 2 * u2 + u) * duration * keys[0].Value.TangentOut[component] +
               (-2 * u3 + 3 * u2) * keys[1].Value.Value[component] +
               (u3 - u2) * duration * keys[1].Value.TangentIn[component];
    }

    /// <summary>Evaluates actual serialized STEP or LINEAR vectors with right-continuous source jumps.</summary>
    private static Vector3 SampleLinear((float Key, Vector3 Value)[] keys, float time, bool step)
    {
        if (time <= keys[0].Key) return keys[0].Value;
        for (var index = 1; index < keys.Length; index++)
        {
            if (time >= keys[index].Key) continue;
            var previous = keys[index - 1];
            return step
                ? previous.Value
                : Vector3.Lerp(previous.Value, keys[index].Value,
                    (time - previous.Key) / (keys[index].Key - previous.Key));
        }

        return keys[^1].Value;
    }

    /// <summary>Evaluates GLB quaternion STEP or shortest-path LINEAR orientation without using the writer's evaluator.</summary>
    private static Quaternion SampleRotation((float Key, Quaternion Value)[] keys, float time, bool step)
    {
        if (time <= keys[0].Key) return keys[0].Value;
        for (var index = 1; index < keys.Length; index++)
        {
            if (time >= keys[index].Key) continue;
            var previous = keys[index - 1];
            return step
                ? previous.Value
                : Quaternion.Slerp(previous.Value, keys[index].Value,
                    (time - previous.Key) / (keys[index].Key - previous.Key));
        }

        return keys[^1].Value;
    }

    /// <summary>Measures sign-invariant orientation error in degrees using double normalization.</summary>
    private static double AngularError(Quaternion expected, Quaternion actual)
    {
        var dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y + (double)expected.Z * actual.Z +
                  (double)expected.W * actual.W;
        var first = (double)expected.X * expected.X + (double)expected.Y * expected.Y +
                    (double)expected.Z * expected.Z + (double)expected.W * expected.W;
        var second = (double)actual.X * actual.X + (double)actual.Y * actual.Y + (double)actual.Z * actual.Z +
                     (double)actual.W * actual.W;
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(first * second), 0, 1)) * 180 / Math.PI;
    }

    /// <summary>Creates asymmetric finite controls with changes in every vector component.</summary>
    private static float[] VectorControls(int count)
    {
        var values = new float[count * 3];
        for (var index = 0; index < count; index++)
        {
            values[index * 3] = 1 + index * 0.4f;
            values[index * 3 + 1] = 1.5f + index % 3 * 0.3f;
            values[index * 3 + 2] = 2 - index * 0.1f;
        }

        return values;
    }

    /// <summary>Creates nonunit, noncollinear quaternion controls whose positive W keeps the continuous curve nonsingular.</summary>
    private static float[] RotationControls(int count)
    {
        var values = new float[count * 4];
        for (var index = 0; index < count; index++)
        {
            values[index * 4] = 0.15f * (index % 3);
            values[index * 4 + 1] = 0.2f * index;
            values[index * 4 + 2] = -0.1f * (index % 2);
            values[index * 4 + 3] = 1 + 0.1f * index;
        }

        return values;
    }

    /// <summary>Finds the one source-indexed spline decision rather than matching a display name.</summary>
    private static ModelFidelityRow SplineRow(ModelGlbPlan plan)
    {
        return Assert.Single(plan.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Animation, 0) &&
                   row.FeatureId == "animation/transform-tracks/0/spline");
    }

    /// <summary>Plans through the actual writer's preflight and source admission.</summary>
    /// <param name="writer">The issuing writer.</param>
    /// <param name="source">The original spline document.</param>
    /// <param name="overwrite">Whether writing may replace an existing destination.</param>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source, bool overwrite = false)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment,
            new ModelConvertOptions(overwrite: overwrite), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates visible geometry with an authored identity TRS and units, without declaring a separate clip duration.</summary>
    private static ModelDocument Document(SceneBSplineCurve curve, SceneTransformProperty property)
    {
        return new ModelDocument("synthetic", "B-spline", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations:
            [
                new SceneAnimation("clip", [], transformTracks:
                    [new SceneTransformTrack(0, property, [], [], SceneInterpolation.BSpline, spline: curve)])
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
