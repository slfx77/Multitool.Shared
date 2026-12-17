// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks complete serialized GLB weight channels produced from independently timed scalar target curves.</summary>
public sealed class ModelMorphTargetExportTests
{
    private static readonly float[] MeshDefaultWeights = [0.1f, 0.2f, 0.3f];

    /// <summary>
    ///     Unequal key grids merge by exact target ordinal while retaining undriven values and unrestricted scalar
    ///     weights.
    /// </summary>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public async Task IndependentKeyGridsBecomeOneCompleteSampler(SceneInterpolation interpolation)
    {
        var first = new SceneCurve(1, [0, 2, 5], [-1, 2, -0.5f], interpolation, staticValue: [99]);
        var second = new SceneCurve(1, [0, 1, 4, 5], [1.5f, -2, 3, 0.5f], interpolation);
        var clip = new SceneAnimation("independent", [],
            morphTargetTracks: [new SceneMorphTargetTrack(0, 2, second), new SceneMorphTargetTrack(0, 0, first)]);
        var source = Document([clip]);
        var sourceTimes = first.Times.ToArray();
        var sourceValues = first.Values.ToArray();
        var secondTimes = second.Times.ToArray();
        var secondValues = second.Values.ToArray();
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Single(animation.Channels);
        var sampler = animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(
            interpolation == SceneInterpolation.Step
                ? AnimationInterpolationMode.STEP
                : AnimationInterpolationMode.LINEAR,
            sampler.InterpolationMode);
        Assert.Equal(new float[] { 0, 1, 2, 4, 5 }, sampler.GetLinearKeys().Select(key => key.Key));
        foreach (var time in new[] { 0, 0.25f, 0.999f, 1, 1.5f, 1.999f, 2, 3, 3.999f, 4, 4.5f, 5 })
        {
            var expectedFirst = Keyed(first.Times, first.Values, time, interpolation == SceneInterpolation.Step);
            var expectedSecond = Keyed(second.Times, second.Values, time, interpolation == SceneInterpolation.Step);
            AssertWeights(sampler, time, [expectedFirst, 0.25, expectedSecond]);
        }

        Assert.Equal(sourceTimes, first.Times);
        Assert.Equal(sourceValues, first.Values);
        Assert.Equal(secondTimes, second.Times);
        Assert.Equal(secondValues, second.Values);
        Assert.Equal(new float[] { 99 }, first.StaticValue);
        Assert.Same(second, source.Animations[0].MorphTargetTracks[0].Weight);
        Assert.Equal(2, source.Animations[0].MorphTargetTracks[0].TargetIndex);
    }

    /// <summary>
    ///     Each placement of a shared mesh keeps its own default domain; missing node and mesh defaults fall back to
    ///     zero.
    /// </summary>
    [Fact]
    public async Task SharedMeshInstancesPreserveNodeMeshAndZeroDefaults()
    {
        var weight = new SceneCurve(1, [0, 2], [-2, 2]);
        var source = Document([
            new SceneAnimation("instances", [], morphTargetTracks:
            [
                new SceneMorphTargetTrack(0, 1, weight), new SceneMorphTargetTrack(1, 1, weight),
                new SceneMorphTargetTrack(2, 1, weight)
            ])
        ], true);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(3, animation.Channels.Count);
        Assert.Same(graph.LogicalNodes[0].Mesh, graph.LogicalNodes[1].Mesh);
        foreach (var time in new[] { 0, 0.5f, 1, 1.5f, 2 })
        {
            var value = -2 + 2 * time;
            AssertWeights(animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler(), time,
                [-0.75, value, 1.25]);
            AssertWeights(animation.FindMorphChannel(graph.LogicalNodes[1]).GetMorphSampler(), time, [0.1, value, 0.3]);
            AssertWeights(animation.FindMorphChannel(graph.LogicalNodes[2]).GetMorphSampler(), time, [0, value, 0]);
        }

        Assert.Equal(new[] { -0.75f, 0.25f, 1.25f }, source.Nodes[0].MorphWeights);
        Assert.Null(source.Nodes[1].MorphWeights);
        Assert.Equal(MeshDefaultWeights, source.Meshes[0].MorphWeights);
        Assert.Null(source.Meshes[1].MorphWeights);
    }

    /// <summary>
    ///     Inserting another target's knots preserves cubic derivatives and linear corners, including held source
    ///     endpoints.
    /// </summary>
    [Fact]
    public async Task CubicAndLinearCurvesRetainTheirIndependentPolynomialSegments()
    {
        // The first segment is exactly t squared; the second has distinct incoming and outgoing slopes at t = 2.
        var cubic = new SceneCurve(1, [0, 2, 5], [0, 0, 0, 4, 4, -1, 0.5f, -2, 0], SceneInterpolation.CubicSpline);
        var linear = new SceneCurve(1, [1, 3, 4], [-1, 3, 1]);
        var source = Document([
            new SceneAnimation("cubics", [],
                morphTargetTracks: [new SceneMorphTargetTrack(0, 0, cubic), new SceneMorphTargetTrack(0, 2, linear)])
        ]);
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        var keys = sampler.GetCubicKeys().ToArray();
        Assert.Equal(new float[] { 0, 1, 2, 3, 4, 5 }, keys.Select(key => key.Key));
        foreach (var time in Enumerable.Range(0, 41).Select(index => index / 8f))
        {
            var expected = time <= 2 ? time * time : Hermite(4, -2, -3, 1.5, (time - 2) / 3d);
            AssertWeights(sampler, time, [expected, 0.25, Keyed(linear.Times, linear.Values, time, false)]);
        }

        Assert.Equal(0f, keys[0].Value.TangentIn[2]);
        Assert.Equal(0f, keys[^1].Value.TangentOut[2]);
    }

    /// <summary>Source normalized Hermite and named TBC curves preserve their polynomials across unrelated target knots.</summary>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    public async Task SourceCurvesSurvivePackingAndUnequalIntervals(SceneInterpolation interpolation)
    {
        SceneTbcParameters[] parameters = [new(0.1f, 0.2f, 0.3f), new(0.2f, -0.25f, 0.5f), new(-0.1f, 0.4f, -0.2f)];
        var curve = new SceneCurve(1, [0, 2, 5], interpolation == SceneInterpolation.Hermite
                ? [99, 0, 2, 3, 4, 6, 9, 10, 77]
                : [0, 4, 10], interpolation,
            tbcParameters: interpolation == SceneInterpolation.Tbc ? parameters : null,
            tbcEndpoints: interpolation == SceneInterpolation.Tbc ? new SceneTbcEndpointTangents([2], [9]) : null);
        var other = new SceneCurve(1, [0, 1, 3, 5], [-1, 2, -2, 1]);
        var source = Document([
            new SceneAnimation("source polynomials", [],
                morphTargetTracks: [new SceneMorphTargetTrack(0, 0, curve), new SceneMorphTargetTrack(0, 2, other)])
        ]);
        var original = curve.Values.ToArray();
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
        foreach (var time in Enumerable.Range(0, 41).Select(index => index / 8f))
        {
            var expected = time <= 2
                ? Hermite(0, 4, 2, interpolation == SceneInterpolation.Hermite ? 3 : 3.12, time / 2d)
                : Hermite(4, 10, interpolation == SceneInterpolation.Hermite ? 6 : 3.96, 9, (time - 2) / 3d);
            AssertWeights(sampler, time, [expected, 0.25, Keyed(other.Times, other.Values, time, false)]);
        }

        Assert.Equal(original, curve.Values);
        if (interpolation == SceneInterpolation.Tbc)
        {
            Assert.Equal(parameters, curve.TbcParameters);
            Assert.Equal(new float[] { 2 }, curve.TbcEndpoints!.StartOutgoing);
            Assert.Equal(new float[] { 9 }, curve.TbcEndpoints.EndIncoming);
        }
    }

    /// <summary>A constant-only clip emits a complete hold across its authored duration without inventing source keys.</summary>
    [Fact]
    public async Task ConstantWeightRetainsAuthoredDuration()
    {
        var weight = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [-1.5f]);
        var source = Document([
            new SceneAnimation("constant", [], durationSeconds: 4,
                morphTargetTracks: [new SceneMorphTargetTrack(0, 1, weight)])
        ]);
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(new float[] { 0, 4 }, sampler.GetLinearKeys().Select(key => key.Key));
        foreach (var time in new[] { 0, 0.5f, 2, 4 })
        {
            AssertWeights(sampler, time, [-0.75, -1.5, 1.25]);
        }

        Assert.Empty(weight.Times);
        Assert.Empty(weight.Values);
        Assert.Equal(new[] { -1.5f }, weight.StaticValue);
    }

    /// <summary>Constant targets do not force a continuous neighbor into STEP or make a STEP neighbor incompatible.</summary>
    [Theory]
    [InlineData(SceneInterpolation.Linear)]
    [InlineData(SceneInterpolation.Step)]
    public async Task ConstantTargetsShareTheVaryingTargetsInterpolation(SceneInterpolation interpolation)
    {
        var constant = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [-1.5f]);
        var varying = new SceneCurve(1, [0, 1, 2], [2, -1, 1], interpolation);
        var graph = await Export(Document([
            new SceneAnimation("constant and varying", [],
                morphTargetTracks:
                [new SceneMorphTargetTrack(0, 0, constant), new SceneMorphTargetTrack(0, 2, varying)])
        ]));
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        Assert.Equal(
            interpolation == SceneInterpolation.Step
                ? AnimationInterpolationMode.STEP
                : AnimationInterpolationMode.LINEAR,
            sampler.InterpolationMode);
        foreach (var time in new[] { 0, 0.25f, 0.999f, 1, 1.5f, 1.999f, 2 })
        {
            AssertWeights(sampler, time,
                [-1.5, 0.25, Keyed(varying.Times, varying.Values, time, interpolation == SceneInterpolation.Step)]);
        }
    }

    /// <summary>
    ///     Composed clip and controller clocks preserve negative frequency, reverse traversal and independent controller
    ///     timing.
    /// </summary>
    [Fact]
    public async Task NestedReverseClocksRetainActualPlayback()
    {
        var clipClock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse);
        var trackClock = new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp);
        var first = new SceneCurve(1, [0, 1, 2], [-1, 2, 0]);
        var second = new SceneCurve(1, [0, 0.5f, 2], [1, -2, 2]);
        var source = Document([
            new SceneAnimation("clocked", [], clock: clipClock,
                morphTargetTracks:
                [new SceneMorphTargetTrack(0, 0, first, trackClock), new SceneMorphTargetTrack(0, 2, second)])
        ]);
        var graph = await Export(source);
        var sampler = Assert.Single(graph.LogicalAnimations).FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler();
        var metadata = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]![0]!;
        Assert.Equal(4d, metadata["outputWindowSeconds"]!.GetValue<double>());
        foreach (var time in Enumerable.Range(0, 65).Select(index => index / 16f))
        {
            var clipTime = time <= 2 ? time : 4 - time;
            AssertWeights(sampler, time, [
                Keyed(first.Times, first.Values, 2 - clipTime, false), 0.25,
                Keyed(second.Times, second.Values, clipTime, false)
            ], 0.0002);
        }

        Assert.Same(clipClock, source.Animations[0].Clock);
        Assert.Same(trackClock, source.Animations[0].MorphTargetTracks[0].Clock);
        Assert.Equal(new float[] { 0, 1, 2 }, first.Times);
    }

    /// <summary>Lowering per-target curves leaves ordinary TRS and full legacy weight channels on another node intact.</summary>
    [Fact]
    public async Task PerTargetTracksCoexistWithTrsAndLegacyMorphsOnOtherNodes()
    {
        var clip = new SceneAnimation("mixed", [new SceneMorphTrack(1, 3, [0, 2], [-1, 0.5f, 2, 1, 1.5f, -2])],
            transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 0, 0])],
            morphTargetTracks: [new SceneMorphTargetTrack(0, 1, new SceneCurve(1, [0, 1, 2], [2, -1, 1]))]);
        var graph = await Export(Document([clip], true));
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(3, animation.Channels.Count);
        foreach (var time in new[] { 0, 0.5f, 1, 1.5f, 2 })
        {
            AssertWeights(animation.FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler(), time,
                [-0.75, time <= 1 ? 2 - 3 * time : -1 + 2 * (time - 1), 1.25]);
            AssertWeights(animation.FindMorphChannel(graph.LogicalNodes[1]).GetMorphSampler(), time,
                [-1 + time, 0.5 + time / 2, 2 - 2 * time]);
            Assert.Equal(new Vector3(time, 0, 0), animation.FindTranslationChannel(graph.LogicalNodes[0])
                .GetTranslationSampler().CreateCurveSampler().GetPoint(time));
        }
    }

    /// <summary>Original indices, duplicate names, target order and declared policies survive a preceding metadata-only clip.</summary>
    [Fact]
    public async Task MetadataUsesSourceIdentitiesAfterPackingAndMetadataOnlyClip()
    {
        var policy = new SceneAnimationTrackSourcePolicy(-7, SceneValueProvenance.Authored, "exact target controller");
        var clock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var constant = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [1.75f]);
        var keyed = new SceneCurve(1, [0, 2], [-1, 2], staticValue: [87]);
        var source = Document([
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "metadata only")]),
            new SceneAnimation("same", [], morphTargetTracks:
            [
                new SceneMorphTargetTrack(1, 2, constant, sourcePolicy: policy),
                new SceneMorphTargetTrack(0, 0, keyed, clock)
            ])
        ], true);
        var graph = await Export(source);
        Assert.Single(graph.LogicalAnimations);
        var clips =
            JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
        Assert.Equal(2, clips.Count);
        Assert.Equal(0, clips[0]!["sourceAnimation"]!.GetValue<int>());
        Assert.Null(clips[0]!["outputAnimation"]);
        var clip = clips[1]!;
        Assert.Equal(1, clip["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, clip["outputAnimation"]!.GetValue<int>());
        Assert.Equal("same", clip["name"]!.GetValue<string>());
        Assert.Equal(2d, clip["outputWindowSeconds"]!.GetValue<double>());
        var tracks = clip["morphTargetTracks"]!.AsArray();
        Assert.Equal(2, tracks.Count);
        Assert.Equal(0, tracks[0]!["sourceTrack"]!.GetValue<int>());
        Assert.Equal(1, tracks[0]!["sourceNode"]!.GetValue<int>());
        Assert.Equal(2, tracks[0]!["sourceTarget"]!.GetValue<int>());
        Assert.Equal("Constant", tracks[0]!["state"]!.GetValue<string>());
        Assert.Equal(1.75f, tracks[0]!["staticValue"]![0]!.GetValue<float>());
        Assert.Equal(-7, tracks[0]!["sourcePolicy"]!["priority"]!.GetValue<int>());
        Assert.Equal(policy.Evidence, tracks[0]!["sourcePolicy"]!["evidence"]!.GetValue<string>());
        Assert.Equal(1, tracks[1]!["sourceTrack"]!.GetValue<int>());
        Assert.Equal(0, tracks[1]!["sourceNode"]!.GetValue<int>());
        Assert.Equal(0, tracks[1]!["sourceTarget"]!.GetValue<int>());
        Assert.Equal("Keyed", tracks[1]!["state"]!.GetValue<string>());
        Assert.Equal("Linear", tracks[1]!["interpolation"]!.GetValue<string>());
        Assert.Equal(87f, tracks[1]!["staticValue"]![0]!.GetValue<float>());
        Assert.Equal("Clamp", tracks[1]!["clock"]!["cycle"]!.GetValue<string>());
        AssertWeights(graph.LogicalAnimations[0].FindMorphChannel(graph.LogicalNodes[0]).GetMorphSampler(), 1,
            [0.5, 0.25, 1.25]);
        AssertWeights(graph.LogicalAnimations[0].FindMorphChannel(graph.LogicalNodes[1]).GetMorphSampler(), 1,
            [0.1, 0.2, 1.75]);
    }

    /// <summary>
    ///     A tiny repeating controller cannot allocate an unbounded clock expansion within another target's long
    ///     interval.
    /// </summary>
    [Fact]
    public async Task ClockExpansionRefusesBeforePublishing()
    {
        var first = new SceneCurve(1, [0, 100], [0, 1]);
        var second = new SceneCurve(1, [0, 0.001f], [0, 1]);
        var source = Document([
            new SceneAnimation("clock expansion", [], morphTargetTracks:
            [
                new SceneMorphTargetTrack(0, 0, first),
                new SceneMorphTargetTrack(0, 1, second,
                    new SceneAnimationClock(1, 0, 0, 0.001f, SceneAnimationCycle.Loop))
            ])
        ]);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "animation/morph-target-tracks/1/clock" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Equal(2, first.Times.Count);
        Assert.Equal(2, second.Times.Count);
    }

    /// <summary>
    ///     Unrepresentable spline knots, incompatible discontinuities and suppressed target geometry cannot publish
    ///     partial animation.
    /// </summary>
    [Theory]
    [InlineData("spline")]
    [InlineData("step-linear")]
    [InlineData("suppressed")]
    public async Task UnsupportedPackingRefusesBeforePublishing(string kind)
    {
        var first = kind == "spline"
            ? new SceneCurve(1, [], [], SceneInterpolation.BSpline,
                spline: new SceneBSplineCurve(0, 1, 0, 1, [0f, 2, -1]))
            : new SceneCurve(1, [0, 1, 2], [-1, 2, 0],
                kind == "step-linear" ? SceneInterpolation.Step : SceneInterpolation.Linear);
        SceneMorphTargetTrack[] tracks = kind == "step-linear"
            ?
            [
                new SceneMorphTargetTrack(0, 0, first),
                new SceneMorphTargetTrack(0, 1, new SceneCurve(1, [0, 2], [0, 1]))
            ]
            : [new SceneMorphTargetTrack(0, 0, first)];
        var source = Document([new SceneAnimation("unsupported", [], morphTargetTracks: tracks)],
            suppressed: kind == "suppressed");
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.NotEmpty(plan.Limitations);
        if (kind == "suppressed")
        {
            // An ordinary second placement keeps the writer on its publication path, rather than the empty-draw skip path.
            Assert.True(plan.Draw.HasDrawableGeometry);
            Assert.Null(plan.Draw.NodeMeshIndices[0]);
            Assert.NotNull(plan.Draw.NodeMeshIndices[1]);
            Assert.Contains(plan.Fidelity.Rows, row => row.ReasonCode == "draw.morph-target-suppressed");
        }

        var directory = Directory.CreateTempSubdirectory("multitool-morph-target-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Loads an actual GLB for the scalar-target suites through the admitted writer pipeline, then releases its
    ///     temporary directory.
    /// </summary>
    internal static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-morph-target-export-").FullName;
        try
        {
            var path = Path.Combine(directory, "morphs.glb");
            var result =
                await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Uses the normal preflight so planner assumptions match actual publication.</summary>
    internal static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Compares all serialized components using independent glTF equations, including cubic interval multipliers.</summary>
    internal static void AssertWeights(IAnimationSampler<float[]> sampler, float time, double[] expected,
        double tolerance = 0.00002)
    {
        var actual = Sample(sampler, time);
        Assert.Equal(expected.Length, actual.Length);
        for (var target = 0; target < actual.Length; target++)
        {
            Assert.True(Math.Abs(expected[target] - actual[target]) <= tolerance,
                $"At {time}, target {target}: expected {expected[target]}, serialized playback {actual[target]}.");
        }
    }

    /// <summary>Samples only accessor data read from the emitted file; no writer or source-curve evaluator is reused.</summary>
    private static double[] Sample(IAnimationSampler<float[]> sampler, float time)
    {
        if (sampler.InterpolationMode != AnimationInterpolationMode.CUBICSPLINE)
        {
            var keys = sampler.GetLinearKeys().ToArray();
            return Enumerable.Range(0, keys[0].Value.Length)
                .Select(target => Keyed(keys.Select(key => key.Key).ToArray(),
                    keys.Select(key => key.Value[target]).ToArray(),
                    time, sampler.InterpolationMode == AnimationInterpolationMode.STEP)).ToArray();
        }

        var cubic = sampler.GetCubicKeys().ToArray();
        if (time <= cubic[0].Key)
        {
            return cubic[0].Value.Value.Select(value => (double)value).ToArray();
        }

        for (var index = 1; index < cubic.Length; index++)
        {
            if (time > cubic[index].Key)
            {
                continue;
            }

            var left = cubic[index - 1];
            var right = cubic[index];
            var duration = (double)right.Key - left.Key;
            var u = (time - left.Key) / duration;
            return Enumerable.Range(0, left.Value.Value.Length).Select(target => Hermite(left.Value.Value[target],
                right.Value.Value[target], left.Value.TangentOut[target] * duration,
                right.Value.TangentIn[target] * duration, u)).ToArray();
        }

        return cubic[^1].Value.Value.Select(value => (double)value).ToArray();
    }

    /// <summary>Samples independent source STEP or LINEAR data with explicit endpoint holding.</summary>
    private static double Keyed(IReadOnlyList<float> times, IReadOnlyList<float> values, float time, bool step)
    {
        if (time <= times[0])
        {
            return values[0];
        }

        for (var index = 1; index < times.Count; index++)
        {
            if (time >= times[index])
            {
                continue;
            }

            if (step)
            {
                return values[index - 1];
            }

            var u = ((double)time - times[index - 1]) / (times[index] - times[index - 1]);
            return values[index - 1] * (1 - u) + values[index] * u;
        }

        return values[^1];
    }

    /// <summary>Evaluates a normalized cubic from independently supplied endpoint values and interval tangents.</summary>
    private static double Hermite(double left, double right, double outgoing, double incoming, double u)
    {
        return (2 * u * u * u - 3 * u * u + 1) * left + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * right + (u * u * u - u * u) * incoming;
    }

    /// <summary>Creates duplicate-named exact node instances and complete three-target domains with authored coordinates.</summary>
    internal static ModelDocument Document(SceneAnimation[] animations, bool instances = false, bool suppressed = false)
    {
        var transform = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        SceneNode[] nodes = instances
            ?
            [
                new SceneNode("same", transform, meshIndex: 0, morphWeights: [-0.75f, 0.25f, 1.25f]),
                new SceneNode("same", transform, meshIndex: 0), new SceneNode("same", transform, meshIndex: 1)
            ]
            : suppressed
                ?
                [
                    new SceneNode("same", transform, meshIndex: 0, morphWeights: [-0.75f, 0.25f, 1.25f])
                        { Role = SceneNodeRole.NoDraw },
                    new SceneNode("same", transform, meshIndex: 0)
                ]
                : [new SceneNode("same", transform, meshIndex: 0, morphWeights: [-0.75f, 0.25f, 1.25f])];
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], morphTargets:
            [
                new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.UnitZ, Vector3.Zero]),
                new SceneMorphTarget("same", [Vector3.Zero, Vector3.Zero, Vector3.UnitZ])
            ]);
        SceneMesh[] meshes = instances
            ? [new SceneMesh("same", [primitive], morphWeights: MeshDefaultWeights), new SceneMesh("same", [primitive])]
            : [new SceneMesh("same", [primitive], morphWeights: MeshDefaultWeights)];
        return new ModelDocument("synthetic", "independent morphs",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Length))],
            nodes, meshes, animations: animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
