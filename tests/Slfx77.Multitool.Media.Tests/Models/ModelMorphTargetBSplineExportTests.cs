// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.Models.ModelMorphTargetExportTests;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks serialized scalar morph splines against an independent De Boor reference and exact source descriptors.</summary>
public sealed class ModelMorphTargetBSplineExportTests
{
    private const double AbsoluteAllowance = 0.0000005;
    private static readonly float[] FloatControls = [-0.75f, 0.5f, 1.25f, -0.5f, 0.25f, 0.875f];
    private static readonly short[] CompactControls = [short.MinValue, short.MaxValue, -16000, 12000, 0, 23000];

    /// <summary>Every admitted degree preserves scalar playback, endpoint holds and the complete node weight domain.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Float32DegreesPreserveSerializedPlayback(int degree)
    {
        var controls = FloatControls.Take(degree + 3).ToArray();
        var spline = new SceneBSplineCurve(degree, 1, 0, 3, controls);
        var weight = Weight(spline);
        var source = Document([
            new SceneAnimation("scalar spline", [], morphTargetTracks: [new SceneMorphTargetTrack(0, 1, weight)])
        ]);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Single(animation.Channels);
        var sampler = animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(Mode(degree), sampler.InterpolationMode);
        Assert.Equal(new float[] { 0, 1, 2, 3 }, Times(sampler));
        foreach (var time in Samples(0, 3))
        {
            AssertWeights(sampler, time,
                [-0.75, DeBoor(spline, controls.Select(value => (double)value).ToArray(), time), 1.25],
                AbsoluteAllowance);
        }

        Assert.Equal(3f, animation.Duration);
        AssertDescriptor(graph, spline, 0, 1);
        AssertSourceUnchanged(source, weight, spline);
        Assert.Equal(controls, spline.ControlPoints);
        Assert.Empty(spline.QuantizedControlPoints);
    }

    /// <summary>
    ///     Signed compact controls use the complete Int16 range and negative multiplier without clamping or changing
    ///     source encoding.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task QuantizedDegreesPreserveNegativeMultiplierAndFullSignedRange(int degree)
    {
        var controls = CompactControls.Take(degree + 3).ToArray();
        const float bias = 0.125f;
        const float multiplier = -0.25f;
        var spline = new SceneBSplineCurve(degree, 1, 0, 3, controls, bias, multiplier);
        var weight = Weight(spline);
        var source = Document([
            new SceneAnimation("compact scalar spline", [],
                morphTargetTracks: [new SceneMorphTargetTrack(0, 1, weight)])
        ]);
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(Mode(degree), sampler.InterpolationMode);
        // The format decodes each signed control in Float32 before spline evaluation; -32768 is not clamped to -32767.
        var decoded = controls.Select(value => Decode(value, bias, multiplier)).ToArray();
        Assert.True(decoded[0] > bias - multiplier);
        foreach (var time in Samples(0, 3))
        {
            AssertWeights(sampler, time, [-0.75, DeBoor(spline, decoded, time), 1.25], AbsoluteAllowance);
        }

        AssertDescriptor(graph, spline, 0, 1);
        AssertSourceUnchanged(source, weight, spline);
        Assert.Equal(controls, spline.QuantizedControlPoints);
        Assert.Empty(spline.ControlPoints);
        Assert.Equal(bias, spline.Bias);
        Assert.Equal(multiplier, spline.Multiplier);
    }

    /// <summary>
    ///     A neighboring scalar with unrelated knots retains its independent interpolation and forces complete union-grid
    ///     packing.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task SplineAndOrdinaryTargetPreserveUnequalCompatibleGrids(int degree)
    {
        var controls = FloatControls.Take(degree + 3).ToArray();
        var spline = new SceneBSplineCurve(degree, 1, 0, 3, controls);
        var interpolation = degree == 0 ? SceneInterpolation.Step : SceneInterpolation.Linear;
        float[] ordinaryTimes = [0.25f, 1.5f, 2.75f];
        var ordinary = new SceneCurve(1, ordinaryTimes, [-0.5f, 0.75f, 0.25f], interpolation);
        var source = Document([
            new SceneAnimation("unequal spline knots", [], morphTargetTracks:
                [new SceneMorphTargetTrack(0, 2, ordinary), new SceneMorphTargetTrack(0, 0, Weight(spline))])
        ]);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Single(animation.Channels);
        var sampler = animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(Mode(degree), sampler.InterpolationMode);
        Assert.Equal(new[] { 0, 0.25f, 1, 1.5f, 2, 2.75f, 3 }, Times(sampler));
        foreach (var time in Samples(0, 3).Concat(ordinaryTimes))
        {
            var other = time <= 0.25f
                ? -0.5
                : time >= 2.75f
                    ? 0.25
                    : time < 1.5f
                        ? degree == 0 ? -0.5 : -0.5 + time - 0.25
                        : degree == 0
                            ? 0.75
                            : 0.75 - 0.4 * (time - 1.5);
            AssertWeights(sampler, time,
                [DeBoor(spline, controls.Select(value => (double)value).ToArray(), time), 0.25, other],
                AbsoluteAllowance);
        }

        AssertDescriptor(graph, spline, 1, 0);
        Assert.Equal(controls, spline.ControlPoints);
        Assert.Equal(ordinaryTimes, ordinary.Times);
        Assert.Equal(new[] { -0.5f, 0.75f, 0.25f }, ordinary.Values);
    }

    /// <summary>Signed source origins survive forward, negative-frequency and repeating reverse controller maps.</summary>
    [Theory]
    [InlineData("forward")]
    [InlineData("negative-frequency")]
    [InlineData("reverse-cycle")]
    public async Task SignedSplineUnderControllerClocksPreservesActualPlayback(string direction)
    {
        float[] controls = [0.125f, 0.5f, -0.25f, 0.75f];
        var spline = new SceneBSplineCurve(3, 1, -1, 1, controls);
        var weight = Weight(spline);
        var clock = direction == "negative-frequency"
            ? new SceneAnimationClock(-1, 1, -1, 1, SceneAnimationCycle.Clamp)
            : new SceneAnimationClock(1, -1, -1, 1,
                direction == "reverse-cycle" ? SceneAnimationCycle.Reverse : SceneAnimationCycle.Clamp);
        var source = Document([
            new SceneAnimation("signed clocked spline", [],
                morphTargetTracks: [new SceneMorphTargetTrack(0, 1, weight, clock)])
        ]);
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        var duration = direction == "reverse-cycle" ? 4f : 2f;
        foreach (var time in Enumerable.Range(0, 257).Select(index => duration * index / 256))
        {
            var sourceTime = direction == "negative-frequency" ? 1 - time
                : direction == "reverse-cycle" && time > 2 ? 3 - time : -1 + time;
            AssertWeights(sampler, time,
                [-0.75, DeBoor(spline, controls.Select(value => (double)value).ToArray(), sourceTime), 1.25],
                AbsoluteAllowance);
        }

        Assert.Equal(duration, graph.LogicalAnimations[0].Duration);
        var clip = Metadata(graph);
        Assert.Equal(duration, clip["outputWindowSeconds"]!.GetValue<double>());
        var descriptor = clip["morphTargetTracks"]![0]!["clock"]!;
        Assert.Equal(clock.Frequency, descriptor["frequency"]!.GetValue<float>());
        Assert.Equal(clock.PhaseSeconds, descriptor["phaseSeconds"]!.GetValue<float>());
        Assert.Equal(clock.Cycle.ToString(), descriptor["cycle"]!.GetValue<string>());
        AssertDescriptor(graph, spline, 0, 1);
        AssertSourceUnchanged(source, weight, spline);
        Assert.Same(clock, source.Animations[0].MorphTargetTracks[0].Clock);
        Assert.Equal(controls, spline.ControlPoints);
    }

    /// <summary>
    ///     Nonrepresentable discontinuities, collapsed keys and excessive component precision error refuse complete
    ///     publication.
    /// </summary>
    [Theory]
    [InlineData("rounded jump")]
    [InlineData("collapsed knots")]
    [InlineData("overflow derivative")]
    [InlineData("underflow derivative")]
    [InlineData("absolute precision")]
    public async Task UnrepresentableSplineRefusesBeforePublishing(string failure)
    {
        var spline = failure switch
        {
            "rounded jump" => new SceneBSplineCurve(0, 1, 0, 1, [0f, 1, -1]),
            "collapsed knots" => new SceneBSplineCurve(1, 1, 1, MathF.BitIncrement(1), [0f, 1, -1, 0]),
            "overflow derivative" => new SceneBSplineCurve(3, 1, 0, float.Epsilon,
                [0f, float.MaxValue, float.MaxValue, float.MaxValue]),
            "underflow derivative" => new SceneBSplineCurve(3, 1, 0, float.MaxValue,
                [0f, float.Epsilon, float.Epsilon, float.Epsilon]),
            _ => new SceneBSplineCurve(3, 1, 0.2f, 2.9f, [0.125f, 10000000f, -5000000f, 0.15625f])
        };
        var weight = Weight(spline);
        var source = Document([
            new SceneAnimation("refused scalar spline", [],
                morphTargetTracks: [new SceneMorphTargetTrack(0, 1, weight)])
        ]);
        var controls = spline.ControlPoints.ToArray();
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "animation/morph-target-nodes/0/packing" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "animation/morph-target-tracks/0/spline" &&
                                                   row.ReasonCode == "animation.bspline-unrepresentable");
        var directory = Directory.CreateTempSubdirectory("multitool-scalar-spline-refusal-").FullName;
        try
        {
            var path = Path.Combine(directory, "refused.glb");
            await Assert.ThrowsAsync<NotSupportedException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        AssertSourceUnchanged(source, weight, spline);
        Assert.Equal(controls, spline.ControlPoints);
    }

    /// <summary>Declares a scalar source spline with an unrelated keyed fallback that playback must not substitute.</summary>
    private static SceneCurve Weight(SceneBSplineCurve spline)
    {
        return new SceneCurve(1, [], [], SceneInterpolation.BSpline, staticValue: [77], spline: spline);
    }

    /// <summary>Maps polynomial degree to the expected standard numeric output interpolation.</summary>
    private static AnimationInterpolationMode Mode(int degree)
    {
        return degree switch
        {
            0 => AnimationInterpolationMode.STEP, 1 => AnimationInterpolationMode.LINEAR,
            _ => AnimationInterpolationMode.CUBICSPLINE
        };
    }

    /// <summary>Reads the serialized key grid from either standard sampler representation.</summary>
    private static IEnumerable<float> Times(IAnimationSampler<float[]> sampler)
    {
        return sampler.InterpolationMode == AnimationInterpolationMode.CUBICSPLINE
            ? sampler.GetCubicKeys().Select(key => key.Key)
            : sampler.GetLinearKeys().Select(key => key.Key);
    }

    /// <summary>Includes dense interior samples and both Float32 neighbors of the source's exact interior knots.</summary>
    private static IEnumerable<float> Samples(float start, float stop)
    {
        return Enumerable.Range(0, 385)
            .Select(index => start + (stop - start) * index / 384)
            .Concat(new[]
            {
                MathF.BitDecrement(1), 1f, MathF.BitIncrement(1), MathF.BitDecrement(2), 2f, MathF.BitIncrement(2), 4f
            });
    }

    /// <summary>
    ///     Independently applies the documented ordered Float32 compact-control decode without narrowing the signed
    ///     domain.
    /// </summary>
    private static double Decode(short value, float bias, float multiplier)
    {
        var normalized = value / 32767f;
        var scaled = normalized * multiplier;
        return bias + scaled;
    }

    /// <summary>
    ///     Evaluates a materialized clamped knot vector with the De Boor recurrence, independently of Shared's basis
    ///     evaluator.
    /// </summary>
    private static double DeBoor(SceneBSplineCurve spline, double[] controls, double time)
    {
        if (time <= spline.StartSeconds)
        {
            return controls[0];
        }

        if (time >= spline.StopSeconds)
        {
            return controls[^1];
        }

        var degree = spline.Degree;
        var spans = controls.Length - degree;
        var parameter = (time - spline.StartSeconds) / ((double)spline.StopSeconds - spline.StartSeconds) * spans;
        var knots = Enumerable.Range(0, controls.Length + degree + 1)
            .Select(index => (double)Math.Clamp(index - degree, 0, spans)).ToArray();
        var span = degree;
        while (span + 1 < controls.Length && parameter >= knots[span + 1])
        {
            span++;
        }

        var work = controls.Skip(span - degree).Take(degree + 1).ToArray();
        for (var order = 1; order <= degree; order++)
        for (var slot = degree; slot >= order; slot--)
        {
            var index = span - degree + slot;
            var alpha = (parameter - knots[index]) / (knots[index + degree - order + 1] - knots[index]);
            work[slot] = (1 - alpha) * work[slot - 1] + alpha * work[slot];
        }

        return work[degree];
    }

    /// <summary>Reads only the original clip's bounded root metadata, independent of its packed target count.</summary>
    private static JsonNode Metadata(ModelRoot graph)
    {
        return JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]!;
    }

    /// <summary>Checks exact source ordinals, fallback and every descriptor field without copying controls into GLB extras.</summary>
    private static void AssertDescriptor(ModelRoot graph, SceneBSplineCurve source, int ordinal, int target)
    {
        var row = Metadata(graph)["morphTargetTracks"]![ordinal]!;
        Assert.Equal(ordinal, row["sourceTrack"]!.GetValue<int>());
        Assert.Equal(0, row["sourceNode"]!.GetValue<int>());
        Assert.Equal(target, row["sourceTarget"]!.GetValue<int>());
        Assert.Equal("Keyed", row["state"]!.GetValue<string>());
        Assert.Equal("BSpline", row["interpolation"]!.GetValue<string>());
        Assert.Equal(77f, row["staticValue"]![0]!.GetValue<float>());
        var descriptor = row["spline"]!.AsObject();
        Assert.Equal(source.Degree, descriptor["degree"]!.GetValue<int>());
        Assert.Equal(1, descriptor["componentCount"]!.GetValue<int>());
        Assert.Equal(source.ControlPointCount, descriptor["controlPointCount"]!.GetValue<int>());
        Assert.Equal(source.StartSeconds, descriptor["startSeconds"]!.GetValue<float>());
        Assert.Equal(source.StopSeconds, descriptor["stopSeconds"]!.GetValue<float>());
        Assert.Equal(source.IsQuantized, descriptor["isQuantized"]!.GetValue<bool>());
        Assert.Equal(source.Bias, descriptor["bias"]?.GetValue<float>());
        Assert.Equal(source.Multiplier, descriptor["multiplier"]?.GetValue<float>());
        Assert.False(descriptor.ContainsKey("controlPoints"));
        Assert.False(descriptor.ContainsKey("quantizedControlPoints"));
        var fidelity = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolFidelity"]!["rows"]!.AsArray();
        var splineRow = Assert.Single(fidelity,
            item => item!["featureId"]!.GetValue<string>() == $"animation/morph-target-tracks/{ordinal}/spline")!;
        Assert.Equal("animation.bspline-converted", splineRow["reasonCode"]!.GetValue<string>());
        var bounds = splineRow["bounds"]!;
        Assert.Equal("weight", bounds["unit"]!.GetValue<string>());
        Assert.Equal(AbsoluteAllowance, bounds["maximumError"]!.GetValue<double>());
        Assert.InRange(bounds["observedError"]!.GetValue<double>(), 0, AbsoluteAllowance);
    }

    /// <summary>Confirms publication and refusal both retain the original spline object, empty key arrays and exact fallback.</summary>
    private static void AssertSourceUnchanged(ModelDocument source, SceneCurve weight, SceneBSplineCurve spline)
    {
        Assert.Same(weight, source.Animations[0].MorphTargetTracks[0].Weight);
        Assert.Same(spline, weight.Spline);
        Assert.Equal(SceneAnimationChannelState.Keyed, weight.State);
        Assert.Equal(SceneInterpolation.BSpline, weight.Interpolation);
        Assert.Empty(weight.Times);
        Assert.Empty(weight.Values);
        Assert.Equal(new float[] { 77 }, weight.StaticValue);
    }
}
