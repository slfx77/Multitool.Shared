// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded native clock playback against original source maps and retains complete controller descriptors.</summary>
public sealed class BlendClockAnimationTests
{
    private static readonly float[] SampleTimes = [0, .125f, .3125f, .5f, .78125f, 1, 1.328125f, 1.75f, 2];
    private static readonly float[] Boundaries = [0, .5f, 1, 1.5f, 2];

    /// <summary>The native package retains large clock steps even when their value error fits the ordinary channel bound.</summary>
    [Fact]
    public async Task ShallowRampRetainsPerceptibleClockSteps()
    {
        const float slope = 1f / 16777216;
        var outer = new SceneAnimationClock(1, 16777216, 16777216, 16777220, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(1, -16777216, 0, 4, SceneAnimationCycle.Clamp);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 4],
            [0, 0, 0, 4 * slope, 0, 0], clock: inner);
        var source = Document([
            new SceneAnimation("shallow clock", [], transformTracks: [track], durationSeconds: 4, clock: outer)
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        var output = ReadCurve(package, Assert.Single(clip.GetProperty("channels").EnumerateArray()));
        var original = new SceneCurve(3, track.Times, track.Values);
        foreach (var time in Boundaries)
        {
            AssertSample(original, output, inner.Map(outer.Map(time)), time, 0);
        }

        Assert.True(output.Times.Count > 2);
    }

    /// <summary>Descending native STEP channels preserve exact wrap, turnaround and terminal samples for every cycle policy.</summary>
    /// <param name="cycle">The authored inner controller cycle.</param>
    [Theory]
    [InlineData(SceneAnimationCycle.Loop)]
    [InlineData(SceneAnimationCycle.Reverse)]
    [InlineData(SceneAnimationCycle.Clamp)]
    public async Task StepBoundariesRetainNestedClockSemantics(SceneAnimationCycle cycle)
    {
        var outer = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var inner = new SceneAnimationClock(-1, 1, 0, 1, cycle);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, .5f, 1],
            [0, 0, 0, 3, 0, 0, 7, 0, 0], SceneInterpolation.Step, inner);
        var before = track.Values.ToArray();
        var source = Document([
            new SceneAnimation("clock", [], transformTracks: [track], durationSeconds: 2, clock: outer)
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, clip.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        var output = ReadCurve(package, channel);
        var original = new SceneCurve(3, track.Times, track.Values, track.Interpolation);
        foreach (var time in SampleTimes.Concat(Boundaries.SelectMany(value =>
                     new[] { Math.Max(0, MathF.BitDecrement(value)), value, Math.Min(2, MathF.BitIncrement(value)) })))
        {
            AssertSample(original, output, inner.Map(outer.Map(time)), time, 0);
        }

        var metadata = clip.GetProperty("metadata");
        AssertClock(outer, metadata.GetProperty("clock"));
        AssertClock(inner, metadata.GetProperty("channels")[0].GetProperty("clock"));
        Assert.Equal(before, track.Values);
        Assert.Same(inner, track.Clock);
        Assert.Same(outer, source.Animations[0].Clock);
    }

    /// <summary>Source and lowered quaternion policies preserve normalized orientations after negative-rate clock retiming.</summary>
    /// <param name="policy">The source quaternion curve requiring its own conversion before retiming.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline)]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.BSpline)]
    [InlineData(SceneInterpolation.GamebryoCounterWarpedNlerp)]
    public async Task RawQuaternionClocksRetainOriginalCurves(SceneInterpolation policy)
    {
        var controller = new SceneAnimationClock(-.5f, 1.5f, 0, 2, SceneAnimationCycle.Clamp);
        var original = policy switch
        {
            SceneInterpolation.BSpline => BlendBSplineAnimationTests.Track(SceneTransformProperty.Rotation,
                BlendBSplineAnimationTests.RotationSpline(false)),
            SceneInterpolation.GamebryoCounterWarpedNlerp => BlendGamebryoAnimationTests.Track(),
            _ => BlendQuaternionPolynomialTests.SafeTrack(policy)
        };
        var track = WithClock(original, controller);
        var valuesBefore = track.Values.ToArray();
        var source = Document([new SceneAnimation("clock", [], transformTracks: [track], durationSeconds: 2)]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
        var output = ReadCurve(package, channel);
        Assert.Equal(0, output.Times[0]);
        Assert.Equal(2, output.Times[^1]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var time in SampleTimes)
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            Assert.True(Matrix4x4.Decompose(pose.LocalMatrices.Span[0], out _, out var expected, out _));
            var actual = new float[4];
            output.Sample(time, actual, TestContext.Current.CancellationToken);
            Assert.InRange(
                BlendQuaternionPolynomialTests.AngleDegrees(expected,
                    new Quaternion(actual[0], actual[1], actual[2], actual[3])), 0, .1);
            if (policy is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite)
            {
                AssertSample(BlendQuaternionPolynomialTests.RawCurve(track), output, controller.Map(time), time,
                    .00001f);
            }
        }

        var declaration = clip.GetProperty("metadata").GetProperty("channels")[0];
        Assert.Equal(policy.ToString(), declaration.GetProperty("interpolation").GetString());
        AssertClock(controller, declaration.GetProperty("clock"));
        Assert.Equal(valuesBefore, track.Values);
        Assert.Equal(original.Times, track.Times);
        Assert.Same(original.Spline, track.Spline);
        Assert.Same(controller, track.Clock);
    }

    /// <summary>
    ///     Hermite translation, independent Euler axes and scalar spline morphs keep distinct controller clocks and
    ///     source domains.
    /// </summary>
    [Fact]
    public async Task MixedNumericDomainsKeepIndependentClocks()
    {
        var outer = new SceneAnimationClock(1, .25f, 0, 2, SceneAnimationCycle.Reverse);
        var translationClock = new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp);
        var scalarClock = new SceneAnimationClock(.5f, .125f, 0, 2, SceneAnimationCycle.Clamp);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2],
            [0, 0, 0, 0, 0, 0, .5f, 0, 0, -.25f, 0, 0, 1, 2, 3, 0, 0, 0], SceneInterpolation.Hermite, translationClock);
        var angle = new SceneCurve(1, [0, .5f, 2], [0, .25f, .75f]);
        var held = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [0]);
        var weight = new SceneCurve(1, [], [], SceneInterpolation.BSpline,
            spline: new SceneBSplineCurve(2, 1, 0, 2, [0f, .25f, 1]));
        var clip = new SceneAnimation("mixed", [], transformTracks: [translation], durationSeconds: 2, clock: outer,
            eulerRotationTracks: [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, angle, held, held, scalarClock)],
            morphTargetTracks: [new SceneMorphTargetTrack(0, 0, weight, scalarClock)]);
        var primitive = new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets: [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        var source = BlendTestDocuments.Single(primitive, animations: [clip],
            nodes:
            [
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channels = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(5, channels.Length);
        var sourceTranslation = new SceneCurve(3, translation.Times, translation.Values, translation.Interpolation);
        foreach (var channel in channels)
        {
            var property = channel.GetProperty("property").GetString();
            if (property == "EulerRotation" && channel.GetProperty("componentOffset").GetInt32() != 0)
            {
                continue;
            }

            var original = property == "Translation" ? sourceTranslation : property == "EulerRotation" ? angle : weight;
            var clock = property == "Translation" ? translationClock : scalarClock;
            var output = ReadCurve(package, channel);
            foreach (var time in SampleTimes)
            {
                AssertSample(original, output, clock.Map(outer.Map(time)), time, .00001f);
            }
        }

        Assert.Equal(1,
            package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("morphs").GetArrayLength());
        Assert.Same(translationClock, translation.Clock);
        Assert.Same(scalarClock, clip.MorphTargetTracks[0].Clock);
        Assert.Same(weight.Spline, clip.MorphTargetTracks[0].Weight.Spline);
    }

    /// <summary>
    ///     A clocked clip without an authored duration plays over its clocks' own declared window, the GLB writer's
    ///     window.
    /// </summary>
    /// <param name="matrix">Uses a matrix rather than a transform channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingDurationPlaysOverTheClocksOwnWindow(bool matrix)
    {
        // A half-speed Clamp clock over [0, 1] reaches its far endpoint after exactly two seconds: the window.
        var clock = new SceneAnimationClock(.5f, 0, 0, 1, SceneAnimationCycle.Clamp);
        var clip = ClockedClip(matrix, clock, null);
        var source = Document([clip]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            row => row.Outcome == ModelFidelityOutcome.Dropped);
        var window = BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "playback-window");
        BlendFidelityRows.Expect(window, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationClockWindow);
        Assert.Contains("not an inferred playback period", window.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var exported = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, exported.GetProperty("durationSeconds").GetSingle());
        Assert.False(exported.GetProperty("metadata").TryGetProperty("authoredDurationSeconds", out _));
        if (!matrix)
        {
            var output = ReadCurve(package, Assert.Single(exported.GetProperty("channels").EnumerateArray()));
            Assert.Equal(2, output.Times[^1]);
            var original = new SceneCurve(3, clip.TransformTracks[0].Times, clip.TransformTracks[0].Values);
            foreach (var time in SampleTimes)
            {
                AssertSample(original, output, clock.Map(time), time, .00001f);
            }
        }

        Assert.Null(source.Animations[0].DurationSeconds);
        Assert.Same(clock, matrix ? clip.MatrixTracks[0].Clock : clip.TransformTracks[0].Clock);
    }

    /// <summary>
    ///     Controls: an authored duration still wins without a window row, and a window beyond Float32 time drops the
    ///     complete legacy clip with the GLB writer's own reason.
    /// </summary>
    /// <param name="matrix">Uses a matrix rather than a transform channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AuthoredDurationWinsAndUnrepresentableWindowDrops(bool matrix)
    {
        var clock = new SceneAnimationClock(.5f, 0, 0, 1, SceneAnimationCycle.Clamp);
        var authored = Document([ClockedClip(matrix, clock, 3)]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, authored);
        Assert.DoesNotContain(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            row => row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.Empty(BlendFidelityRows.Matching(plan, BlendFidelityRows.Animation(), "playback-window"));
        using (var package = await BlendTestPackage.WriteAsync(tree, authored, name: "authored.zip"))
        {
            Assert.Equal(3,
                Assert.Single(package.Root.GetProperty("animations").EnumerateArray()).GetProperty("durationSeconds")
                    .GetSingle());
        }

        var slow = UnrepresentableClock();
        var refused = ClockedClip(matrix, slow, null);
        var source = Document([refused]);
        plan = await BlendTestWriter.PlanAsync(tree, source);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation());
        var clip = Assert.Single(rows, row => row.FeatureId == "clip");
        Assert.Contains(SceneClockConversion.UnrepresentableWindowMessage, clip.Description, StringComparison.Ordinal);
        Assert.All(rows, row => Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome));
        using var dropped = await BlendTestPackage.WriteAsync(tree, source, name: "dropped.zip");
        Assert.False(dropped.Root.TryGetProperty("animations", out _));
        Assert.Same(slow, matrix ? refused.MatrixTracks[0].Clock : refused.TransformTracks[0].Clock);
    }

    /// <summary>
    ///     Track clocks with no common multiple within 64 repetitions are admitted over the longest extent, as the GLB
    ///     writer admits them, and the window row says that repeating the action restarts every track together.
    /// </summary>
    [Fact]
    public async Task IncommensurateTrackClocksShareTheGlbWindow()
    {
        var one = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var irrational = new SceneAnimationClock(1, 0, 0, .70710677f, SceneAnimationCycle.Loop);
        var first = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0],
            clock: one);
        var second = new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, .5f], [1, 1, 1, 2, 2, 2],
            clock: irrational);
        var source = Document([new SceneAnimation("incommensurate", [], transformTracks: [first, second])]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            row => row.Outcome == ModelFidelityOutcome.Dropped);
        var window = BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "playback-window");
        Assert.Contains("no common multiple within 64 repetitions", window.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var exported = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(1, exported.GetProperty("durationSeconds").GetSingle());
        var channels = exported.GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(2, channels.Length);
        var original = new SceneCurve(3, second.Times, second.Values);
        var scale = ReadCurve(package,
            Assert.Single(channels, channel => channel.GetProperty("property").GetString() == "Scale"));
        // Sample away from the inner Loop wrap at 0.70710677 s: two keys one Float32 step apart there.
        foreach (var time in new[] { 0f, .125f, .5f, .75f, .875f })
        {
            AssertSample(original, scale, irrational.Map(time), time, .00001f);
        }
    }

    /// <summary>
    ///     An inexact controller clock within the imperceptible time tier is packaged as smooth affine spans, not held
    ///     runs narrower than Blender's key search, and its time and induced value error are reported.
    /// </summary>
    /// <param name="phase">The Loop phase: 0 is exact (Part A); 0.1 rounds the clock's output.</param>
    /// <remarks>
    ///     A LINEAR translation rises by one unit between 0.5 and 0.501 s of source time (1000 per second) under
    ///     <c>Loop(1, phase, 0, 1)</c>. With phase 0.1 one Float32 spacing of source time near 0.5 s, 2^-24 s, moves it by
    ///     6e-5, sixty times the 1e-6 allowance, and without the tier the ramp would be about 33,600 held runs one or two
    ///     output Float32 steps wide (the Part B port's count): within the key budget, but each interval about 1e-6 frame,
    ///     far below Blender's 1e-4-frame key search. With the tier the only interval below that search is the one-step Loop
    ///     wrap bridge; the retiming row reports the induced value error above the allowance within its tier bound, and a
    ///     time row reports the certified time error of 2^-24 s within 2^-11 s. Control: phase 0 is exact, so there is no
    ///     time row and the retiming row is Converted.
    /// </remarks>
    [Theory]
    [InlineData(0f)]
    [InlineData(.1f)]
    public async Task ImperceptibleClockTimeReplacesSubFrameHeldRuns(float phase)
    {
        var clock = new SceneAnimationClock(1, phase, 0, 1, SceneAnimationCycle.Loop);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, .5f, .501f, 1],
            [0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0], clock: clock);
        var clip = new SceneAnimation("ramp", [], transformTracks: [translation], durationSeconds: 1);
        var source = Document([clip]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        const string feature = "animation/transform-tracks/0/0/clock-retiming";
        var retiming = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == feature);
        var time = plan.Fidelity.Rows.SingleOrDefault(row => row.FeatureId == feature + "/time");

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        var times = package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!);
        var narrow = Enumerable.Range(0, times.Length - 1)
            .Where(index => ((double)times[index + 1] - times[index]) * 32 < 1e-4).ToArray();
        var emittedValues = package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!);
        var narrowEvidence = string.Join(Environment.NewLine, narrow.Select(index =>
            FormattableString.Invariant(
                $"keys {index}/{index + 1}: time {times[index]:R} -> {times[index + 1]:R}; X {emittedValues[index * 3]:R} -> {emittedValues[(index + 1) * 3]:R}; adjacent {MathF.BitIncrement(times[index]).Equals(times[index + 1])}")));
        Assert.True(narrow.Length <= 2,
            $"Expected at most two narrow intervals; found {narrow.Length} among {times.Length} keys.{Environment.NewLine}{narrowEvidence}");
        Assert.All(narrow, index => Assert.Equal(MathF.BitIncrement(times[index]), times[index + 1]));
        if (phase <= 0)
        {
            Assert.Null(time);
            BlendFidelityRows.Expect(retiming, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationClockCurves);
            return;
        }

        Assert.NotNull(time);
        BlendFidelityRows.Expect(time, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationClockTime);
        var timeBounds = Assert.IsType<ModelFidelityBounds>(time.Bounds);
        Assert.Equal("seconds", timeBounds.Unit);
        Assert.Equal(SceneClockPrecision.ImperceptibleTimeSeconds, timeBounds.MaximumError);
        Assert.InRange(Assert.IsType<double>(timeBounds.ObservedError), Math.ScaleB(1, -25),
            Math.ScaleB(1, -24) * (1 + 1e-6));
        BlendFidelityRows.Expect(retiming, ModelFidelityOutcome.Approximated, BlendReasonCodes.AnimationClockCurves);
        var bounds = Assert.IsType<ModelFidelityBounds>(retiming.Bounds);
        Assert.Equal("ratio", bounds.Unit);
        Assert.True(bounds.IsWithinLimit);
        // The ramp moves 1 / (0.501f - 0.5f), about 1000.013 per second.
        var observed = Assert.IsType<double>(bounds.ObservedError);
        Assert.InRange(observed, .000001, 1000.1 * Math.ScaleB(1, -24));
        Assert.InRange(bounds.MaximumError, 1000 * SceneClockPrecision.ImperceptibleTimeSeconds,
            1000.1 * SceneClockPrecision.ImperceptibleTimeSeconds);
        var original = new SceneCurve(3, translation.Times, translation.Values);
        var output = ReadCurve(package, channel);
        // Key placement moves a key by at most two output Float32 steps along the 1000-per-second ramp.
        var tolerance = (float)(observed + 1000.1 * 2 * Math.ScaleB(1, -24) + .000001);
        foreach (var instant in new[] { 0f, .25f, .4f, .40025f, .4005f, .40075f, .401f, .6f, .875f })
        {
            AssertSample(original, output, clock.Map(instant), instant, tolerance);
        }
    }

    /// <summary>A controller clock whose window exceeds the Float32 range: 1e-40 source seconds per output second.</summary>
    internal static SceneAnimationClock UnrepresentableClock()
    {
        return new SceneAnimationClock(1e-40f, 0, 0, 1, SceneAnimationCycle.Clamp);
    }

    /// <summary>Builds one clocked translation or affine matrix clip with an optional authored duration.</summary>
    private static SceneAnimation ClockedClip(bool matrix, SceneAnimationClock clock, float? duration)
    {
        return matrix
            ? new SceneAnimation("clock", [], durationSeconds: duration,
                matrixTracks:
                [
                    new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)],
                        SceneMatrixInterpolation.LinearClamped, clock: clock)
                ])
            : new SceneAnimation("clock", [], durationSeconds: duration,
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0],
                        clock: clock)
                ]);
    }

    /// <summary>
    ///     Shares the parented native fixture, including reversed clocks and distinct partial channels for clip
    ///     restoration.
    /// </summary>
    internal static ModelDocument NativeDocument()
    {
        return new ModelDocument("fixture", "native clocks", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(2, -.5f, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f),
                        new Vector3(1.25f, .75f, 1)), [1]),
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f),
                        new Vector3(.5f, 2, 1.25f)),
                    meshIndex: 0)
            ],
            [new SceneMesh("same", [new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2])])], animations:
            [
                new SceneAnimation("same", [], durationSeconds: 2.125f,
                    clock: new SceneAnimationClock(1, .25f, 0, 1.5f, SceneAnimationCycle.Reverse),
                    transformTracks:
                    [
                        WithClock(BlendQuaternionPolynomialTests.SafeTrack(SceneInterpolation.Hermite, 1),
                            new SceneAnimationClock(-.5f, 1.5f, 0, 2, SceneAnimationCycle.Clamp)),
                        new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                            state: SceneAnimationChannelState.Constant,
                            staticValue: [-.5f, 1, .25f])
                    ]),
                new SceneAnimation("same", [], durationSeconds: 2.125f,
                    clock: new SceneAnimationClock(-1, 1.75f, 0, 2, SceneAnimationCycle.Clamp),
                    transformTracks:
                    [
                        WithClock(BlendGamebryoAnimationTests.Track(1, true),
                            new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp)),
                        new SceneTransformTrack(1, SceneTransformProperty.Scale, [], [],
                            state: SceneAnimationChannelState.Constant,
                            staticValue: [1.25f, .75f, 1.5f])
                    ])
            ], units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Checks every original clock field without identifying controllers by their display labels.</summary>
    internal static void AssertClock(SceneAnimationClock expected, JsonElement actual)
    {
        Assert.Equal(expected.Frequency, actual.GetProperty("frequency").GetSingle());
        Assert.Equal(expected.PhaseSeconds, actual.GetProperty("phaseSeconds").GetSingle());
        Assert.Equal(expected.StartSeconds, actual.GetProperty("startSeconds").GetSingle());
        Assert.Equal(expected.StopSeconds, actual.GetProperty("stopSeconds").GetSingle());
        Assert.Equal(expected.Cycle.ToString(), actual.GetProperty("cycle").GetString());
    }

    /// <summary>Copies a declaration only to attach its explicitly authored source controller.</summary>
    private static SceneTransformTrack WithClock(SceneTransformTrack source, SceneAnimationClock clock)
    {
        return new SceneTransformTrack(source.NodeIndex,
            source.Property, source.Times, source.Values, source.Interpolation, clock, spline: source.Spline,
            sourcePolicy: source.SourcePolicy);
    }

    /// <summary>Builds an unambiguous local orientation reference with one mesh owner.</summary>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        return BlendTestDocuments.Single(animations: clips,
            nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Reconstructs emitted component interpolation directly from the independent archive streams.</summary>
    private static SceneCurve ReadCurve(BlendTestPackage package, JsonElement channel)
    {
        return new SceneCurve(channel.GetProperty("width").GetInt32(),
            package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!),
            package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!),
            Enum.Parse<SceneInterpolation>(channel.GetProperty("interpolation").GetString()!));
    }

    /// <summary>Checks emitted numeric components against sampling the unchanged source after its exact nested clocks.</summary>
    private static void AssertSample(SceneCurve source, SceneCurve output, float sourceTime, float outputTime,
        float tolerance)
    {
        var expected = new float[source.ComponentCount];
        var actual = new float[source.ComponentCount];
        source.Sample(sourceTime, expected, TestContext.Current.CancellationToken);
        output.Sample(outputTime, actual, TestContext.Current.CancellationToken);
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.InRange(actual[component], expected[component] - tolerance, expected[component] + tolerance);
        }
    }
}
