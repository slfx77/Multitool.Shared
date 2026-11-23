// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Animations;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks clip and track clock lowering against Shared's own clock and pose evaluation, through published GLB
///     files.
/// </summary>
/// <remarks>
///     The oracle is independent of the lowering: <see cref="ScenePoseEvaluator" /> samples the source through
///     <see cref="SceneAnimationClock.Map" />, and SharpGLTF's own curve samplers read the written GLB back. Three
///     controls
///     show the comparison discriminates: a lowering with the phase dropped, one that plays Reverse as Loop, and one that
///     ignores the track clock under a clip clock must all fail it.
/// </remarks>
public sealed class ModelGltfClockLoweringTests
{
    private static readonly float[] Times = [0, 0.4f, 1.1f, 1.5f, 2];

    /// <summary>
    ///     Every clock shape the enumeration must reproduce: all cycles, signed and zero frequencies, phases and
    ///     intervals.
    /// </summary>
    public static TheoryData<float, float, float, float, SceneAnimationCycle> Clocks()
    {
        var data = new TheoryData<float, float, float, float, SceneAnimationCycle>();
        foreach (var cycle in Enum.GetValues<SceneAnimationCycle>())
        foreach (var frequency in new[] { 1f, 0.5f, 2f, -1f, -0.75f, 0f })
        foreach (var phase in new[] { 0f, 0.3f, -1.7f })
        foreach (var (start, stop) in new[] { (0f, 2f), (-1f, 1.5f), (0.5f, 0.5f) })
        {
            data.Add(frequency, phase, start, stop, cycle);
        }

        return data;
    }

    /// <summary>
    ///     The affine pieces cover the window contiguously and reproduce <see cref="SceneAnimationClock.Map" /> away from
    ///     wraps.
    /// </summary>
    [Theory]
    [MemberData(nameof(Clocks))]
    public void PiecesReproduceTheClockMap(float frequency, float phase, float start, float stop,
        SceneAnimationCycle cycle)
    {
        var clock = new SceneAnimationClock(frequency, phase, start, stop, cycle);
        var pieces = ModelGltfClockMap.Enumerate(null, clock, 7.25, 1_000_000, TestContext.Current.CancellationToken);
        AssertCovers(pieces, 7.25);
        CompareWithMap(pieces, 7.25, seconds => clock.Map(seconds));
    }

    /// <summary>
    ///     A track clock composed after a clip clock reproduces the nested maps, including a clip clock that runs
    ///     backwards.
    /// </summary>
    /// <param name="index">The composed pair to check.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ComposedPiecesReproduceNestedMaps(int index)
    {
        (SceneAnimationClock Clip, SceneAnimationClock Track)[] pairs =
        [
            (new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Loop),
                new SceneAnimationClock(2, 0, 0.5f, 1.5f, SceneAnimationCycle.Reverse)),
            (new SceneAnimationClock(-1.5f, 0.25f, -1, 1, SceneAnimationCycle.Reverse),
                new SceneAnimationClock(1, 0.3f, 0.2f, 1.2f, SceneAnimationCycle.Clamp)),
            (new SceneAnimationClock(1, 0.5f, 0, 3, SceneAnimationCycle.Clamp),
                new SceneAnimationClock(-2, 0, 0, 1, SceneAnimationCycle.Loop)),
            (new SceneAnimationClock(0.5f, 0, 0, 1, SceneAnimationCycle.Loop),
                new SceneAnimationClock(0, 0.7f, 0, 1, SceneAnimationCycle.Loop))
        ];
        var (clip, track) = pairs[index];
        var pieces = ModelGltfClockMap.Enumerate(clip, track, 6.5, 1_000_000, TestContext.Current.CancellationToken);
        AssertCovers(pieces, 6.5);
        CompareWithMap(pieces, 6.5, seconds => track.Map(clip.Map(seconds)));
    }

    /// <summary>Published GLB playback equals the source pose over the output window for every clock and interpolation.</summary>
    /// <param name="fixture">The clock arrangement.</param>
    [Theory]
    [InlineData("clip clamp identity")]
    [InlineData("clip clamp cut")]
    [InlineData("clip loop phase")]
    [InlineData("clip loop fast")]
    [InlineData("clip loop backwards")]
    [InlineData("clip reverse")]
    [InlineData("clip reverse signed")]
    [InlineData("clip hold zero length")]
    [InlineData("clip hold zero frequency")]
    [InlineData("tracks commensurate")]
    [InlineData("tracks incommensurate")]
    [InlineData("composed")]
    public async Task PublishedPlaybackMatchesSourcePose(string fixture)
    {
        var source = Fixture(fixture);
        var clip = source.Animations[0];
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        AssertRows(fixture, plan);
        var directory = Directory.CreateTempSubdirectory("multitool-clock-lowering-").FullName;
        try
        {
            var path = Path.Combine(directory, "clock.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var metadata =
                Assert.Single(
                    JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!
                        .AsArray())!;
            var window = metadata["outputWindowSeconds"]!.GetValue<double>();
            AssertMetadata(clip, metadata);
            var repeats = clip.Clock is { } clock
                ? ModelGltfClockMap.Repeats(clock)
                : clip.TransformTracks.Any(track =>
                    track.Clock is { } trackClock && ModelGltfClockMap.Repeats(trackClock));
            var errors = Compare(source, graph, window, repeats);
            Assert.True(errors.Translation <= 2e-4, "translation " + errors.Worst);
            Assert.True(errors.Scale <= 2e-4, "scale " + errors.Worst);
            Assert.True(errors.Morph <= 2e-4, "morph " + errors.Worst);
            Assert.True(errors.SlerpDegrees <= 0.005, "slerp rotation " + errors.Worst);
            Assert.True(errors.GamebryoDegrees <= 0.1001, "Gamebryo rotation " + errors.Worst);
            Assert.True(errors.Samples > 256, "The comparison must sample the window densely.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Same(clip, source.Animations[0]);
    }

    /// <summary>The comparison discriminates: each deliberately wrong lowering must exceed the tolerances by far.</summary>
    /// <param name="control">The wrong lowering substituted for the right one.</param>
    [Theory]
    [InlineData("phase dropped")]
    [InlineData("reverse as loop")]
    [InlineData("track clock ignored")]
    public async Task WrongLoweringsFailTheSameComparison(string control)
    {
        var source = Fixture(control switch
        {
            "phase dropped" => "clip loop phase",
            "reverse as loop" => "clip reverse",
            _ => "composed"
        });
        var clip = source.Animations[0];
        var wrong = control switch
        {
            "phase dropped" => WithClip(source, new SceneAnimation(clip.Name, clip.MorphTracks,
                transformTracks: clip.TransformTracks,
                clock: new SceneAnimationClock(clip.Clock!.Frequency, 0, clip.Clock.StartSeconds,
                    clip.Clock.StopSeconds, clip.Clock.Cycle))),
            "reverse as loop" => WithClip(source, new SceneAnimation(clip.Name, clip.MorphTracks,
                transformTracks: clip.TransformTracks,
                clock: new SceneAnimationClock(clip.Clock!.Frequency, clip.Clock.PhaseSeconds, clip.Clock.StartSeconds,
                    clip.Clock.StopSeconds, SceneAnimationCycle.Loop))),
            _ => WithClip(source, new SceneAnimation(clip.Name,
                clip.MorphTracks.Select(ModelGltfClockLowering.WithoutClock),
                transformTracks: clip.TransformTracks.Select(ModelGltfClockLowering.WithoutClock), clock: clip.Clock))
        };
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, wrong);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-clock-control-").FullName;
        try
        {
            var path = Path.Combine(directory, "control.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            // Compare over the source's own window: a Reverse played as Loop agrees with the source for the first half.
            var window = ModelGltfClockLowering.Window(clip, TestContext.Current.CancellationToken).Seconds;
            var errors = Compare(source, graph, window, true);
            Assert.True(errors.Translation > 0.05 || errors.SlerpDegrees > 1,
                $"The control must fail the comparison: translation {errors.Translation}, rotation {errors.SlerpDegrees} degrees.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>A clocked clip with a competing authored duration refuses instead of choosing an interval.</summary>
    [Fact]
    public async Task ClockAndAuthoredDurationRefuse()
    {
        var clip = new SceneAnimation("both", [], transformTracks: [Linear(0)], durationSeconds: 2,
            clock: new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Loop));
        var plan = await Plan(new ModelGlbWriter(), Document(clip));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.clock-duration-unsupported");
        Assert.Equal("animation/clock", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
    }

    /// <summary>A B-spline with a negative start converts under a clock, while the same curve without one keeps refusing.</summary>
    /// <param name="clocked">Whether a clip clock moves the signed domain into output time.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignedSplineNeedsAClock(bool clocked)
    {
        var spline = new SceneBSplineCurve(2, 3, -1, 1, [0, 0, 0, 1, 2, 0, 0.5f, -1, 1, 2, 1, 0, 0, 0, 3]);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            spline: spline);
        var clip = new SceneAnimation("spline", [], transformTracks: [track],
            clock: clocked ? new SceneAnimationClock(1, -1, -1, 1, SceneAnimationCycle.Clamp) : null);
        var source = Document(clip);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        if (!clocked)
        {
            Assert.False(plan.IsSupported);
            var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/transform-tracks/0/spline");
            Assert.Equal("animation.bspline-unrepresentable", row.ReasonCode);
            return;
        }

        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-clock-spline-").FullName;
        try
        {
            var path = Path.Combine(directory, "spline.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var curve = VectorCurve(Assert.Single(graph.LogicalAnimations).FindTranslationChannel(graph.LogicalNodes[0])
                .GetTranslationSampler());
            var evaluator = new ScenePoseEvaluator(Legacy(source), TestContext.Current.CancellationToken);
            var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
            for (var index = 0; index <= 512; index++)
            {
                var time = (float)(2.5 * index / 512);
                evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
                Assert.InRange(Vector3.Distance(pose.LocalMatrices.Span[0].Translation, curve(time)), 0, 5e-4f);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>A window that needs more pieces than the derived-key budget refuses with the budget reason.</summary>
    [Fact]
    public async Task OversizedWindowRefusesWithTheBudgetReason()
    {
        var clip = new SceneAnimation("budget", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 100_000], [0, 0, 0, 1, 1, 1]),
            new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 0.001f], [1, 1, 1, 2, 2, 2],
                clock: new SceneAnimationClock(1, 0, 0, 0.001f, SceneAnimationCycle.Loop))
        ]);
        var plan = await Plan(new ModelGlbWriter(), Document(clip));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.clock-budget-exceeded");
        Assert.Equal("animation/transform-tracks/1/clock", row.FeatureId);
    }

    /// <summary>Keys that a very fast clock maps within one Float32 step of each other refuse rather than lose a value.</summary>
    [Fact]
    public async Task CollapsedKeysRefuseAsUnrepresentable()
    {
        var clip = new SceneAnimation("collapse", [], transformTracks:
            [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0])],
            clock: new SceneAnimationClock(1e6f, -1e9f, 0, 2, SceneAnimationCycle.Clamp));
        var plan = await Plan(new ModelGlbWriter(), Document(clip));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.clock-unrepresentable");
        Assert.Equal("animation/clock", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
    }

    /// <summary>Several failed channels retain one outer-clock row and every refusal explanation.</summary>
    [Fact]
    public async Task SeveralCollapsedChannelsShareOneOuterClockFailure()
    {
        var clip = new SceneAnimation("multiple collapsed channels", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1, 2], [0, 0, 0, 1, 0, 0, 2, 0, 0]),
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1, 2], [0, 0, 0, 0, 1, 0, 0, 2, 0])
        ], clock: new SceneAnimationClock(1e6f, -1e9f, 0, 2, SceneAnimationCycle.Clamp));
        var plan = await Plan(new ModelGlbWriter(), Document(clip));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/clock");
        Assert.Equal("animation.clock-unrepresentable", row.ReasonCode);
        Assert.NotEmpty(plan.Limitations);
    }

    /// <summary>Asserts contiguous coverage of [0, window].</summary>
    private static void AssertCovers(List<ModelGltfClockPiece> pieces, double window)
    {
        Assert.NotEmpty(pieces);
        Assert.Equal(0, pieces[0].OutputStart);
        Assert.Equal(window, pieces[^1].OutputStop);
        for (var index = 0; index < pieces.Count; index++)
        {
            Assert.True(pieces[index].OutputStop > pieces[index].OutputStart);
            if (index > 0)
            {
                Assert.Equal(pieces[index - 1].OutputStop, pieces[index].OutputStart);
            }
        }
    }

    /// <summary>
    ///     Compares each piece's affine position with the reference map, away from boundaries where a wrap may round
    ///     either way.
    /// </summary>
    private static void CompareWithMap(List<ModelGltfClockPiece> pieces, double window, Func<float, float> map)
    {
        var compared = 0;
        foreach (var piece in pieces)
        {
            for (var sample = 1; sample < 16; sample++)
            {
                var time = piece.OutputStart + (piece.OutputStop - piece.OutputStart) * sample / 16;
                if (time - piece.OutputStart < 1e-4 || piece.OutputStop - time < 1e-4 || time > window)
                {
                    continue;
                }

                var expected = map((float)time);
                var actual = piece.SourceStart + piece.Slope * (time - piece.OutputStart);
                Assert.InRange(Math.Abs(actual - expected), 0, 2e-5 * Math.Max(1, Math.Abs(expected)));
                compared++;
            }
        }

        Assert.True(compared > 0);
    }

    /// <summary>
    ///     Checks the fixture's fidelity rows: Exact for the identity, Converted within the ulp bound otherwise, and
    ///     cycle metadata.
    /// </summary>
    private static void AssertRows(string fixture, ModelGlbPlan plan)
    {
        var clockRows = plan.Fidelity.Rows.Where(row => row.FeatureId.EndsWith("/clock", StringComparison.Ordinal) ||
                                                        row.FeatureId == "animation/clock").ToArray();
        Assert.NotEmpty(clockRows);
        foreach (var row in clockRows)
        {
            if (fixture == "clip clamp identity")
            {
                Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
                Assert.Equal("animation.clock-identity", row.ReasonCode);
                continue;
            }

            Assert.Contains(row.Outcome,
                new ModelFidelityOutcome?[] { ModelFidelityOutcome.Exact, ModelFidelityOutcome.Converted });
            if (row.Outcome == ModelFidelityOutcome.Converted)
            {
                Assert.Equal("animation.clock-retimed", row.ReasonCode);
                Assert.NotNull(row.Bounds);
                Assert.Equal("ulp", row.Bounds.Unit);
                Assert.Equal(2, row.Bounds.MaximumError);
                Assert.True(row.Bounds.IsWithinLimit);
            }
        }

        var cycle = plan.Fidelity.Rows.SingleOrDefault(row => row.FeatureId == "animation/cycle");
        var repeating = fixture is "clip loop phase" or "clip loop fast" or "clip loop backwards" or "clip reverse"
            or "clip reverse signed" or "tracks commensurate" or "tracks incommensurate" or "composed";
        Assert.Equal(repeating, cycle is not null);
        if (cycle is null)
        {
            return;
        }

        Assert.Equal(ModelFidelityOutcome.Metadata, cycle.Outcome);
        Assert.Equal("animation.cycle-metadata", cycle.ReasonCode);
        Assert.Equal(fixture == "tracks incommensurate",
            cycle.Description.Contains("no common multiple", StringComparison.Ordinal));
    }

    /// <summary>Checks that the root carrier keeps every clock field exactly.</summary>
    private static void AssertMetadata(SceneAnimation clip, JsonNode metadata)
    {
        if (clip.Clock is { } clock)
        {
            AssertClock(clock, metadata["clock"]!);
        }
        else
        {
            Assert.Null(metadata["clock"]);
        }

        var rows = metadata["transformTracks"]?.AsArray() ?? new JsonArray();
        for (var index = 0; index < clip.TransformTracks.Count; index++)
        {
            if (clip.TransformTracks[index].Clock is not { } trackClock)
            {
                continue;
            }

            var row = Assert.Single(rows, row => row!["sourceTrack"]!.GetValue<int>() == index)!;
            AssertClock(trackClock, row["clock"]!);
        }
    }

    /// <summary>Compares one clock descriptor with its source.</summary>
    private static void AssertClock(SceneAnimationClock clock, JsonNode node)
    {
        Assert.Equal(clock.Frequency, node["frequency"]!.GetValue<float>());
        Assert.Equal(clock.PhaseSeconds, node["phaseSeconds"]!.GetValue<float>());
        Assert.Equal(clock.StartSeconds, node["startSeconds"]!.GetValue<float>());
        Assert.Equal(clock.StopSeconds, node["stopSeconds"]!.GetValue<float>());
        Assert.Equal(clock.Cycle.ToString(), node["cycle"]!.GetValue<string>());
    }

    /// <summary>Samples the source pose and the published channels together and returns the largest differences.</summary>
    /// <remarks>
    ///     Samples next to a source discontinuity (a Loop wrap or a STEP change) are skipped: there the emitted key
    ///     times may round to either side, which the ulp bound on the fidelity row covers. The sample itself is compared
    ///     with both neighbours, so an isolated source instant also counts: a STEP channel played backwards shows the
    ///     turnaround key's value only at the turnaround instant, a difference the stage documents.
    /// </remarks>
    private static (double Translation, double Scale, double Morph, double SlerpDegrees, double GamebryoDegrees, int
        Samples, string Worst) Compare(
            ModelDocument source, ModelRoot graph, double window, bool repeats)
    {
        var token = TestContext.Current.CancellationToken;
        var animation = Assert.Single(graph.LogicalAnimations);
        var evaluator = new ScenePoseEvaluator(Legacy(source), token);
        var pose = evaluator.CreateWorkspace(0, token);
        var before = evaluator.CreateWorkspace(0, token);
        var after = evaluator.CreateWorkspace(0, token);
        var translations = new Dictionary<int, Func<float, Vector3>>();
        var scales = new Dictionary<int, Func<float, Vector3>>();
        var rotations = new Dictionary<int, ICurveSampler<Quaternion>>();
        Func<float, float[]>? morph = null;
        for (var node = 0; node < graph.LogicalNodes.Count; node++)
        {
            if (animation.FindTranslationChannel(graph.LogicalNodes[node]) is { } t)
            {
                translations[node] = VectorCurve(t.GetTranslationSampler());
            }

            if (animation.FindScaleChannel(graph.LogicalNodes[node]) is { } s)
            {
                scales[node] = VectorCurve(s.GetScaleSampler());
            }

            if (animation.FindRotationChannel(graph.LogicalNodes[node]) is { } r)
            {
                Assert.NotEqual(AnimationInterpolationMode.CUBICSPLINE, r.GetRotationSampler().InterpolationMode);
                rotations[node] = r.GetRotationSampler().CreateCurveSampler();
            }

            if (animation.FindMorphChannel(graph.LogicalNodes[node]) is { } m)
            {
                morph = WeightCurve(m.GetMorphSampler());
            }
        }

        double translation = 0, scale = 0, weights = 0, slerp = 0, gamebryo = 0;
        var samples = 0;
        var worst = new Dictionary<string, string>();

        // <summary>Replaces a channel's retained maximum and invariant diagnostic only when this observed error exceeds the prior maximum.</summary>
        // <param name="channel">The diagnostic channel key.</param>
        // <param name="maximum">The channel's running maximum, updated by reference.</param>
        // <param name="error">The current measured discrepancy.</param>
        // <param name="node">The source node index used in the diagnostic.</param>
        // <param name="time">The sampled time in seconds.</param>
        // <param name="expected">The source-evaluated value to format.</param>
        // <param name="actual">The exported value to format.</param>
        void Note(string channel, ref double maximum, double error, int node, float time, object expected,
            object actual)
        {
            if (error <= maximum)
            {
                return;
            }

            maximum = error;
            worst[channel] = FormattableString.Invariant(
                $"{channel} node {node} at {time:R} s: expected {expected}, actual {actual}, error {error:R}");
        }

        var end = repeats ? window : window + 1;
        if (end == 0)
        {
            end = 1;
        }

        const double delta = 2e-5;
        for (var index = 0; index <= 2048; index++)
        {
            var time = (float)(end * (index + 0.318) / 2048.636);
            if (time < delta || time > end)
            {
                continue;
            }

            evaluator.EvaluateClip(pose, 0, time, token);
            evaluator.EvaluateClip(before, 0, (float)(time - delta), token);
            evaluator.EvaluateClip(after, 0, (float)(time + delta), token);
            if (Jumps(before, pose) || Jumps(pose, after))
            {
                continue;
            }

            samples++;
            for (var node = 0; node < 3; node++)
            {
                Matrix4x4.Decompose(pose.LocalMatrices.Span[node], out var expectedScale, out var expectedRotation,
                    out var expectedTranslation);
                if (translations.TryGetValue(node, out var t))
                {
                    var actual = t(time);
                    Note("translation", ref translation, Vector3.Distance(expectedTranslation, actual), node, time,
                        expectedTranslation, actual);
                }

                if (scales.TryGetValue(node, out var s))
                {
                    var actual = s(time);
                    Note("scale", ref scale, Vector3.Distance(expectedScale, actual), node, time, expectedScale,
                        actual);
                }

                if (rotations.TryGetValue(node, out var r))
                {
                    var actual = r.GetPoint(time);
                    var angle = Angle(expectedRotation, actual);
                    if (node == 1)
                    {
                        Note("gamebryo", ref gamebryo, angle, node, time, expectedRotation, actual);
                    }
                    else
                    {
                        Note("slerp", ref slerp, angle, node, time, expectedRotation, actual);
                    }
                }
            }

            if (morph is not null)
            {
                var actual = morph(time);
                var expected = pose.GetMorphWeights(0).Span;
                for (var target = 0; target < expected.Length; target++)
                {
                    Note("morph", ref weights, Math.Abs(expected[target] - actual[target]), 0, time, expected[target],
                        actual[target]);
                }
            }
        }

        return (translation, scale, weights, slerp, gamebryo, samples, string.Join(" | ", worst.Values));
    }

    /// <summary>
    ///     Samples a vector channel as a glTF player does. SharpGLTF's own CUBICSPLINE curve sampler does not
    ///     scale tangents by the key interval, so cubic channels are evaluated here from the stored keys, as
    ///     ModelGlbSourceCurveTests does; LINEAR and STEP use SharpGLTF's sampler.
    /// </summary>
    private static Func<float, Vector3> VectorCurve(IAnimationSampler<Vector3> sampler)
    {
        if (sampler.InterpolationMode != AnimationInterpolationMode.CUBICSPLINE)
        {
            return sampler.CreateCurveSampler().GetPoint;
        }

        var keys = sampler.GetCubicKeys().ToArray();
        return time => new Vector3((float)Cubic(keys, time, value => value.X),
            (float)Cubic(keys, time, value => value.Y),
            (float)Cubic(keys, time, value => value.Z));
    }

    /// <summary>Samples a morph-weight channel as a glTF player does, with the same cubic handling.</summary>
    private static Func<float, float[]> WeightCurve(IAnimationSampler<float[]> sampler)
    {
        if (sampler.InterpolationMode != AnimationInterpolationMode.CUBICSPLINE)
        {
            return sampler.CreateCurveSampler().GetPoint;
        }

        var keys = sampler.GetCubicKeys().ToArray();
        return time => Enumerable.Range(0, keys[0].Value.Value.Length)
            .Select(target => (float)Cubic(keys, time, value => value[target])).ToArray();
    }

    /// <summary>The glTF CUBICSPLINE formula: per-second tangents scaled by the key interval, holds outside the keys.</summary>
    private static double Cubic<T>(IReadOnlyList<(float Key, (T TangentIn, T Value, T TangentOut) Value)> keys,
        float time, Func<T, double> component)
    {
        if (time <= keys[0].Key)
        {
            return component(keys[0].Value.Value);
        }

        for (var index = 1; index < keys.Count; index++)
        {
            if (time > keys[index].Key)
            {
                continue;
            }

            var previous = keys[index - 1];
            var next = keys[index];
            var duration = (double)next.Key - previous.Key;
            var u = ((double)time - previous.Key) / duration;
            var u2 = u * u;
            var u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * component(previous.Value.Value) +
                   (u3 - 2 * u2 + u) * duration * component(previous.Value.TangentOut) +
                   (-2 * u3 + 3 * u2) * component(next.Value.Value) +
                   (u3 - u2) * duration * component(next.Value.TangentIn);
        }

        return component(keys[^1].Value.Value);
    }

    /// <summary>Whether the source pose changes discontinuously between two nearby samples.</summary>
    private static bool Jumps(ScenePoseWorkspace before, ScenePoseWorkspace after)
    {
        for (var node = 0; node < 3; node++)
        {
            Matrix4x4.Decompose(before.LocalMatrices.Span[node], out var s0, out var r0, out var t0);
            Matrix4x4.Decompose(after.LocalMatrices.Span[node], out var s1, out var r1, out var t1);
            if (Vector3.Distance(t0, t1) > 0.01 || Vector3.Distance(s0, s1) > 0.01 || Angle(r0, r1) > 0.5)
            {
                return true;
            }
        }

        var w0 = before.GetMorphWeights(0).Span;
        var w1 = after.GetMorphWeights(0).Span;
        for (var target = 0; target < w0.Length; target++)
        {
            if (Math.Abs(w0[target] - w1[target]) > 0.01)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The sign-insensitive angle between two rotations, in degrees.</summary>
    /// <remarks>
    ///     Computed as 2 atan2(|v|, |w|) of the relative rotation in double. The common 2 acos(|dot|) turns a
    ///     Float32 dot product's rounding into about 0.05 degrees near identity, which would mask a real error.
    /// </remarks>
    private static double Angle(Quaternion expected, Quaternion actual)
    {
        double ax = expected.X, ay = expected.Y, az = expected.Z, aw = expected.W;
        double bx = actual.X, by = actual.Y, bz = actual.Z, bw = actual.W;
        // conj(a) * b
        var w = aw * bw + ax * bx + ay * by + az * bz;
        var x = aw * bx - ax * bw - ay * bz + az * by;
        var y = aw * by - ay * bw - az * bx + ax * bz;
        var z = aw * bz - az * bw - ax * by + ay * bx;
        return 2 * Math.Atan2(Math.Sqrt(x * x + y * y + z * z), Math.Abs(w)) * 180 / Math.PI;
    }

    /// <summary>Builds one fixture's single-clip document.</summary>
    private static ModelDocument Fixture(string fixture)
    {
        var shift = fixture == "clip reverse signed" ? -1f : 0f;
        var clipClock = fixture switch
        {
            "clip clamp identity" => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp),
            "clip clamp cut" => new SceneAnimationClock(1, 0.5f, 0.5f, 1.5f, SceneAnimationCycle.Clamp),
            "clip loop phase" => new SceneAnimationClock(1, 0.7f, 0, 2, SceneAnimationCycle.Loop),
            "clip loop fast" => new SceneAnimationClock(2.5f, 0, 0, 2, SceneAnimationCycle.Loop),
            "clip loop backwards" => new SceneAnimationClock(-1, 0.3f, 0, 2, SceneAnimationCycle.Loop),
            "clip reverse" => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Reverse),
            "clip reverse signed" => new SceneAnimationClock(-1.5f, 0.25f, -1, 1, SceneAnimationCycle.Reverse),
            "clip hold zero length" => new SceneAnimationClock(1, 0, 1.1f, 1.1f, SceneAnimationCycle.Clamp),
            "clip hold zero frequency" => new SceneAnimationClock(0, 1.25f, 0, 2, SceneAnimationCycle.Loop),
            "composed" => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Loop),
            _ => null
        };

        // <summary>Selects the literal per-track clock for the captured commensurate, incommensurate or composed fixture.</summary>
        // <param name="index">The fixture track index selecting its authored frequency, phase, bounds and cycle.</param>
        // <returns>The specified track clock, or null when that fixture/index has no track override.</returns>
        SceneAnimationClock? Track(int index)
        {
            return fixture switch
            {
                "tracks commensurate" => index switch
                {
                    0 => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Loop),
                    1 => new SceneAnimationClock(2, 0, 0, 2, SceneAnimationCycle.Loop),
                    2 => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp),
                    3 => new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Reverse),
                    _ => null
                },
                "tracks incommensurate" => index switch
                {
                    0 => new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Loop),
                    1 => new SceneAnimationClock(1, 0, 0, 1.236068f, SceneAnimationCycle.Loop),
                    _ => null
                },
                "composed" => index switch
                {
                    0 => new SceneAnimationClock(2, 0, 0.5f, 1.5f, SceneAnimationCycle.Reverse),
                    1 => new SceneAnimationClock(1, 0.3f, 0.2f, 1.2f, SceneAnimationCycle.Clamp),
                    _ => null
                },
                _ => null
            };
        }

        var times = Times.Select(time => time + shift).ToArray();
        var tracks = new List<SceneTransformTrack>
        {
            new(0, SceneTransformProperty.Translation, times,
                [0, 0, 0, 1, 0.5f, 0, 0.2f, 1.5f, -1, 2, 1, 0.5f, 0, 0, 1], clock: Track(0)),
            new(0, SceneTransformProperty.Rotation, times, Rotations(false), clock: Track(1)),
            new(0, SceneTransformProperty.Scale, times, [1, 1, 1, 2, 1, 1, 1, 3, 1, 0.5f, 0.5f, 0.5f, 1, 2, 3],
                SceneInterpolation.Step, Track(2)),
            new(1, SceneTransformProperty.Translation, times, Cubic(), SceneInterpolation.CubicSpline, Track(3)),
            new(1, SceneTransformProperty.Rotation, times, Rotations(true),
                SceneInterpolation.GamebryoCounterWarpedNlerp, Track(4)),
            new(2, SceneTransformProperty.Translation, times, Cubic(), SceneInterpolation.Hermite, Track(5))
        };
        var morph = new SceneMorphTrack(0, 1, times, [0, 0.8f, 0.3f, 1, 0], clock: Track(6));
        return Document(new SceneAnimation(fixture, [morph], transformTracks: tracks, clock: clipClock));
    }

    /// <summary>Unit rotation keys about changing axes; the Gamebryo set also flips an authored sign.</summary>
    private static float[] Rotations(bool gamebryo)
    {
        Quaternion[] keys =
        [
            Quaternion.Identity,
            Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.7f),
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 1, 0)), 1.75f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.05f),
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0, 1, 1)), 2.9f)
        ];
        if (gamebryo)
        {
            keys[3] = -keys[3];
        }

        return keys.SelectMany(key => new[] { key.X, key.Y, key.Z, key.W }).ToArray();
    }

    /// <summary>Incoming, value and outgoing vectors per key, with different incoming and outgoing tangents.</summary>
    private static float[] Cubic()
    {
        return
        [
            0, 0, 0, 0, 0, 0, 1, 0, 0,
            1, 0.5f, 0, 1, 0.5f, 0, 0, 1, 0,
            0, -1, 0, 0.2f, 1.5f, -1, 0.5f, 0, 1,
            1, 1, 1, 2, 1, 0.5f, -1, 0, 0,
            0, 0, 2, 0, 0, 1, 0, 0, 0
        ];
    }

    /// <summary>A plain LINEAR translation on one node.</summary>
    private static SceneTransformTrack Linear(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Translation, Times,
            [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 1]);
    }

    /// <summary>
    ///     The same document without declared units and basis, which the pose evaluator's legacy validation
    ///     requires. The fixture declares one-unit meters and glTF's own Y-up, -Z-forward basis, so the writer's
    ///     coordinate conversion is the identity and the two documents describe the same scene.
    /// </summary>
    private static ModelDocument Legacy(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials,
            source.Images,
            source.Samplers, source.Animations, source.DefaultSceneIndex);
    }

    /// <summary>Replaces the only clip of a fixture document.</summary>
    private static ModelDocument WithClip(ModelDocument source, SceneAnimation clip)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials,
            source.Images,
            source.Samplers, [clip], units: source.Units, sourceBasis: source.SourceBasis);
    }

    /// <summary>Three sibling nodes under one scene; the first draws a one-target morph mesh.</summary>
    private static ModelDocument Document(SceneAnimation clip)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var trs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        return new ModelDocument("synthetic", "clock lowering", [new SceneDefinition("scene", [0, 1, 2])],
            [new SceneNode("zero", trs, meshIndex: 0), new SceneNode("one", trs), new SceneNode("two", trs)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", vertices, [0, 1, 2],
                        morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])])
                ], morphWeights: [0])
            ],
            [], [], [], [clip], units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Plans a GLB write with the default options.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }
}
