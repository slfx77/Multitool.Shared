// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded native clock playback against original source maps and retains complete controller descriptors.</summary>
public sealed class BlendClockAnimationTests
{
    private static readonly float[] SampleTimes = [0, .125f, .3125f, .5f, .78125f, 1, 1.328125f, 1.75f, 2];
    private static readonly float[] Boundaries = [0, .5f, 1, 1.5f, 2];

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
        var source = Document([new("clock", [], transformTracks: [track], durationSeconds: 2, clock: outer)]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, clip.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        var output = ReadCurve(package, channel);
        var original = new SceneCurve(3, track.Times, track.Values, track.Interpolation);
        foreach (var time in SampleTimes.Concat(Boundaries.SelectMany(value =>
            new[] { Math.Max(0, MathF.BitDecrement(value)), value, Math.Min(2, MathF.BitIncrement(value)) })))
            AssertSample(original, output, inner.Map(outer.Map(time)), time, 0);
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
            SceneInterpolation.BSpline => BlendBSplineAnimationTests.Track(SceneTransformProperty.Rotation, BlendBSplineAnimationTests.RotationSpline(false)),
            SceneInterpolation.GamebryoCounterWarpedNlerp => BlendGamebryoAnimationTests.Track(),
            _ => BlendQuaternionPolynomialTests.SafeTrack(policy)
        };
        var track = WithClock(original, controller);
        var valuesBefore = track.Values.ToArray();
        var source = Document([new("clock", [], transformTracks: [track], durationSeconds: 2)]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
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
            Assert.InRange(BlendQuaternionPolynomialTests.AngleDegrees(expected, new(actual[0], actual[1], actual[2], actual[3])), 0, .1);
            if (policy is SceneInterpolation.CubicSpline or SceneInterpolation.Hermite)
                AssertSample(BlendQuaternionPolynomialTests.RawCurve(track), output, controller.Map(time), time, .00001f);
        }
        var declaration = clip.GetProperty("metadata").GetProperty("channels")[0];
        Assert.Equal(policy.ToString(), declaration.GetProperty("interpolation").GetString());
        AssertClock(controller, declaration.GetProperty("clock"));
        Assert.Equal(valuesBefore, track.Values);
        Assert.Equal(original.Times, track.Times);
        Assert.Same(original.Spline, track.Spline);
        Assert.Same(controller, track.Clock);
    }

    /// <summary>Hermite translation, independent Euler axes and scalar spline morphs keep distinct controller clocks and source domains.</summary>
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
        var weight = new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: new SceneBSplineCurve(2, 1, 0, 2, [0f, .25f, 1]));
        var clip = new SceneAnimation("mixed", [], transformTracks: [translation], durationSeconds: 2, clock: outer,
            eulerRotationTracks: [new(1, SceneEulerOrder.Xyz, angle, held, held, scalarClock)],
            morphTargetTracks: [new(0, 0, weight, scalarClock)]);
        var primitive = new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets: [new("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        var source = BlendTestDocuments.Single(primitive, animations: [clip],
            nodes: [new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
                new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))],
            units: new(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var channels = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(5, channels.Length);
        var sourceTranslation = new SceneCurve(3, translation.Times, translation.Values, translation.Interpolation);
        foreach (var channel in channels)
        {
            var property = channel.GetProperty("property").GetString();
            if (property == "EulerRotation" && channel.GetProperty("componentOffset").GetInt32() != 0) continue;
            var original = property == "Translation" ? sourceTranslation : property == "EulerRotation" ? angle : weight;
            var clock = property == "Translation" ? translationClock : scalarClock;
            var output = ReadCurve(package, channel);
            foreach (var time in SampleTimes) AssertSample(original, output, clock.Map(outer.Map(time)), time, .00001f);
        }
        Assert.Equal(1, package.Root.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("morphs").GetArrayLength());
        Assert.Same(translationClock, translation.Clock);
        Assert.Same(scalarClock, clip.MorphTargetTracks[0].Clock);
        Assert.Same(weight.Spline, clip.MorphTargetTracks[0].Weight.Spline);
    }

    /// <summary>Missing playback windows and unresolved matrix controller clocks refuse the complete export before publication.</summary>
    /// <param name="matrix">Uses an explicitly clocked matrix instead of a missing clip duration.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnqualifiedClockWindowDropsCompleteLegacyClip(bool matrix)
    {
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var clip = matrix ? new SceneAnimation("clock", [], durationSeconds: 2,
            matrixTracks: [new(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)], SceneMatrixInterpolation.LinearClamped, clock: clock)]) :
            new SceneAnimation("clock", [], transformTracks: [new(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0], clock: clock)]);
        var source = Document([clip]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(0));
        Assert.Contains(rows, row => row.FeatureId == "clip" && row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.All(rows, row => Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Empty(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Same(clock, matrix ? clip.MatrixTracks[0].Clock : clip.TransformTracks[0].Clock);
    }

    /// <summary>Shares the parented native fixture, including reversed clocks and distinct partial channels for clip restoration.</summary>
    internal static ModelDocument NativeDocument() => new("fixture", "native clocks", [new("same", [0])],
        [new("same", new SceneTrs(new(2, -.5f, 1), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f), new(1.25f, .75f, 1)), children: [1]),
            new("same", new SceneTrs(new(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f), new(.5f, 2, 1.25f)), meshIndex: 0)],
        [new("same", [new("same", BlendTestDocuments.Triangle(), [0, 1, 2])])], animations:
        [
            new("same", [], durationSeconds: 2.125f, clock: new(1, .25f, 0, 1.5f, SceneAnimationCycle.Reverse), transformTracks:
            [
                WithClock(BlendQuaternionPolynomialTests.SafeTrack(SceneInterpolation.Hermite, 1), new(-.5f, 1.5f, 0, 2, SceneAnimationCycle.Clamp)),
                new(1, SceneTransformProperty.Translation, [], [], state: SceneAnimationChannelState.Constant, staticValue: [-.5f, 1, .25f])
            ]),
            new("same", [], durationSeconds: 2.125f, clock: new(-1, 1.75f, 0, 2, SceneAnimationCycle.Clamp), transformTracks:
            [
                WithClock(BlendGamebryoAnimationTests.Track(1, reverse: true), new(1, 0, 0, 2, SceneAnimationCycle.Clamp)),
                new(1, SceneTransformProperty.Scale, [], [], state: SceneAnimationChannelState.Constant, staticValue: [1.25f, .75f, 1.5f])
            ])
        ], units: new(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);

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
    private static SceneTransformTrack WithClock(SceneTransformTrack source, SceneAnimationClock clock) => new(source.NodeIndex,
        source.Property, source.Times, source.Values, source.Interpolation, clock, spline: source.Spline, sourcePolicy: source.SourcePolicy);

    /// <summary>Builds an unambiguous local orientation reference with one mesh owner.</summary>
    private static ModelDocument Document(SceneAnimation[] clips) => BlendTestDocuments.Single(animations: clips,
        nodes: [new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
        units: new(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);

    /// <summary>Reconstructs emitted component interpolation directly from the independent archive streams.</summary>
    private static SceneCurve ReadCurve(BlendTestPackage package, JsonElement channel) => new(channel.GetProperty("width").GetInt32(),
        package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!),
        package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!),
        Enum.Parse<SceneInterpolation>(channel.GetProperty("interpolation").GetString()!));

    /// <summary>Checks emitted numeric components against sampling the unchanged source after its exact nested clocks.</summary>
    private static void AssertSample(SceneCurve source, SceneCurve output, float sourceTime, float outputTime, float tolerance)
    {
        var expected = new float[source.ComponentCount];
        var actual = new float[source.ComponentCount];
        source.Sample(sourceTime, expected, TestContext.Current.CancellationToken);
        output.Sample(outputTime, actual, TestContext.Current.CancellationToken);
        for (var component = 0; component < expected.Length; component++)
            Assert.InRange(actual[component], expected[component] - tolerance, expected[component] + tolerance);
    }
}
