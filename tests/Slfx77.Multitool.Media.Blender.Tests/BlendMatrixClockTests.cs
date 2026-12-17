// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks clocked matrix selectors and affine polynomials without reducing their original matrices to TRS.</summary>
public sealed class BlendMatrixClockTests
{
    private static readonly float[] SampleTimes = [0, .125f, .3125f, .5f, .75f, 1, 1.375f, 1.5f, 1.75f, 1.875f, 2];
    private static readonly float[] Boundaries = [0, .75f, 1.5f, 1.75f, 2];
    private static readonly int[] NativeClipOrder = [0, 1, 0];

    private static readonly float[] NativeSampleTimes =
        [0, .1875f, .4375f, .8125f, 1.0625f, 1.4375f, 1.75f, 2, .3125f, 1.25f];

    /// <summary>
    ///     All matrix policies preserve signed source domains, reversed time, repeated native knots and exact boundary
    ///     ownership.
    /// </summary>
    /// <param name="policy">The original matrix selection or interpolation policy.</param>
    /// <param name="cycle">The outer clock traversal mode, before the negative-rate controller.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, SceneAnimationCycle.Loop)]
    [InlineData(SceneMatrixInterpolation.PreviousKey, SceneAnimationCycle.Reverse)]
    [InlineData(SceneMatrixInterpolation.PreviousKey, SceneAnimationCycle.Clamp)]
    [InlineData(SceneMatrixInterpolation.NextKey, SceneAnimationCycle.Loop)]
    [InlineData(SceneMatrixInterpolation.NextKey, SceneAnimationCycle.Reverse)]
    [InlineData(SceneMatrixInterpolation.NextKey, SceneAnimationCycle.Clamp)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, SceneAnimationCycle.Loop)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, SceneAnimationCycle.Reverse)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, SceneAnimationCycle.Clamp)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, SceneAnimationCycle.Loop)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, SceneAnimationCycle.Reverse)]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd, SceneAnimationCycle.Clamp)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2, SceneAnimationCycle.Loop)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2, SceneAnimationCycle.Reverse)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2, SceneAnimationCycle.Clamp)]
    public async Task MatrixPoliciesPreserveComposedClockSampling(SceneMatrixInterpolation policy,
        SceneAnimationCycle cycle)
    {
        var outer = new SceneAnimationClock(1, 0, -.5f, 1.5f, cycle);
        var inner = new SceneAnimationClock(-1, .5f, -1, 1.5f, SceneAnimationCycle.Clamp);
        var track = Track(policy, 0, inner);
        var originalTimes = track.Times.ToArray();
        var originalMatrices = track.Matrices.ToArray();
        var clip = new SceneAnimation("same", [], matrixTracks: [track], durationSeconds: 2, clock: outer);
        var source = Document([clip]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var exported = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, exported.GetProperty("durationSeconds").GetSingle());
        var channel = Assert.Single(exported.GetProperty("channels").EnumerateArray());
        Assert.Equal("LocalMatrix", channel.GetProperty("property").GetString());
        Assert.Equal("matrix-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(0, channel.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(16, channel.GetProperty("width").GetInt32());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.InRange(times[0], 0, 2);
        Assert.InRange(times[^1], 0, 2);
        if (channel.TryGetProperty("segmentInterpolations", out var segments) &&
            segments.ValueKind == JsonValueKind.Array)
        {
            Assert.Equal(times.Length - 1, segments.GetArrayLength());
        }

        var sampler = new SceneMatrixCurve(track, TestContext.Current.CancellationToken);
        var tolerance = policy is SceneMatrixInterpolation.PreviousKey or SceneMatrixInterpolation.NextKey ? 0 : .00005;
        foreach (var time in SampleTimes.Concat(Boundaries.SelectMany(value => new[]
                     { Math.Max(0, MathF.BitDecrement(value)), value, Math.Min(2, MathF.BitIncrement(value)) })))
        {
            var expected = BlendMatrixAnimationTests.Components(sampler.Sample(inner.Map(outer.Map(time))));
            var actual = Sample(channel, times, values, time);
            for (var component = 0; component < 16; component++)
            {
                Assert.InRange(actual[component], expected[component] - tolerance, expected[component] + tolerance);
            }
        }

        AssertMetadata(clip, exported.GetProperty("metadata"));
        Assert.Equal(originalTimes, track.Times);
        Assert.Equal(originalMatrices, track.Matrices);
        Assert.Same(inner, track.Clock);
        Assert.Same(outer, clip.Clock);
    }

    /// <summary>A zero rate at either clock level holds the full singular shear matrix without decomposition or repair.</summary>
    /// <param name="outerHeld">Holds the outer map rather than the inner controller.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ZeroRateRetainsSingularAffineHold(bool outerHeld)
    {
        var singular = Singular();
        Assert.Equal(0, singular.GetDeterminant());
        var outer = new SceneAnimationClock(outerHeld ? 0 : 1, outerHeld ? .5f : 0, 0, 2, SceneAnimationCycle.Reverse);
        var inner = new SceneAnimationClock(outerHeld ? -1 : 0, outerHeld ? .5f : 0, -1, 1, SceneAnimationCycle.Clamp);
        var track = new SceneMatrixTrack(0, [-1, 0, 1],
            [Matrix4x4.Identity, singular, BlendMatrixAnimationTests.Asymmetric(2)],
            SceneMatrixInterpolation.LinearClamped, clock: inner);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("held", [], matrixTracks: [track], durationSeconds: 2, clock: outer)]));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        var expected = BlendMatrixAnimationTests.Components(singular);
        foreach (var time in SampleTimes)
        {
            Assert.Equal(expected.Select(value => (double)value), Sample(channel, times, values, time));
        }

        Assert.Equal(singular, track.Matrices[1]);
    }

    /// <summary>
    ///     Separates package retiming from native evaluation using exactly the saved-file fixture, clip order and
    ///     readback instants.
    /// </summary>
    [Fact]
    public async Task NativeFixtureSerializedCurvesMatchSourceAtReadbackTimes()
    {
        var source = NativeDocument();
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var exported = package.Root.GetProperty("animations").EnumerateArray()
            .ToDictionary(value => value.GetProperty("sourceIndex").GetInt32());
        var maximum = 0d;
        var worst = "No component deviations.";
        foreach (var clipIndex in NativeClipOrder)
        {
            var clip = source.Animations[clipIndex];
            var channels = exported[clipIndex].GetProperty("channels").EnumerateArray().ToArray();
            Assert.Equal(clip.MatrixTracks.Count, channels.Length);
            foreach (var channel in channels)
            {
                Assert.Equal("LocalMatrix", channel.GetProperty("property").GetString());
                var ordinal = channel.GetProperty("sourceTrack").GetInt32();
                var track = clip.MatrixTracks[ordinal];
                Assert.Equal(track.NodeIndex, channel.GetProperty("node").GetInt32());
                var sampler = new SceneMatrixCurve(track, TestContext.Current.CancellationToken);
                var times = Read(package, channel, "times");
                var values = Read(package, channel, "values");
                foreach (var time in NativeSampleTimes)
                {
                    var sourceTime = track.Clock!.Map(clip.Clock!.Map(time));
                    var expected = BlendMatrixAnimationTests.Components(sampler.Sample(sourceTime));
                    var actual = Sample(channel, times, values, time);
                    for (var component = 0; component < 16; component++)
                    {
                        var error = Math.Abs(actual[component] - expected[component]);
                        if (error <= maximum)
                        {
                            continue;
                        }

                        maximum = error;
                        worst =
                            $"clip={clipIndex}, node={track.NodeIndex}, sourceTrack={ordinal}, outputTime={time:R}, " +
                            $"sourceTime={sourceTime:R}, component={component}, expected={expected[component]:R}, emitted={actual[component]:R}, " +
                            $"sourcePolicy={track.Interpolation}, emittedPolicy={channel.GetProperty("interpolation").GetString()}";
                    }
                }
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Native-fixture serialized curve maximum={maximum:G9}; {worst}");
        Assert.True(maximum <= .00005,
            $"Serialized matrix curves exceed the source comparison tolerance: {maximum:G9}; {worst}");
    }

    /// <summary>A matrix clock without an authored duration plays over its own Loop period, the clocks' declared window.</summary>
    [Fact]
    public async Task MissingDurationPlaysOverTheMatrixClockWindow()
    {
        // The Loop stays inside the signed knots [-1, 1.5], so every reached source time selects an authored key.
        var clocked = Track(SceneMatrixInterpolation.NextKey, 0,
            new SceneAnimationClock(1, 0, -1, 1.5f, SceneAnimationCycle.Loop));
        var supported = new SceneMatrixTrack(0, [0, 2], [Matrix4x4.Identity, BlendMatrixAnimationTests.Asymmetric(1)],
            SceneMatrixInterpolation.LinearClamped);
        var source = Document([
            new SceneAnimation("same", [], matrixTracks: [clocked]),
            new SceneAnimation("same", [], matrixTracks: [supported], durationSeconds: 2)
        ]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        // A Loop over [-1, 1.5) at unit frequency repeats every 2.5 seconds.
        Assert.Equal(2.5f, clips[0].GetProperty("durationSeconds").GetSingle());
        Assert.Same(clocked, source.Animations[0].MatrixTracks[0]);
    }

    /// <summary>
    ///     A matrix clock window beyond Float32 time keeps the complete legacy matrix clip dropped while preserving later
    ///     clip identities.
    /// </summary>
    [Fact]
    public async Task UnrepresentableWindowKeepsLegacyWholeClipOmission()
    {
        var clocked = Track(SceneMatrixInterpolation.NextKey, 0, BlendClockAnimationTests.UnrepresentableClock());
        var supported = new SceneMatrixTrack(0, [0, 2], [Matrix4x4.Identity, BlendMatrixAnimationTests.Asymmetric(1)],
            SceneMatrixInterpolation.LinearClamped);
        var source = Document([
            new SceneAnimation("same", [], matrixTracks: [clocked]),
            new SceneAnimation("same", [], matrixTracks: [supported], durationSeconds: 2)
        ]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var dropped = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation());
        Assert.Contains(dropped, row => row.FeatureId == "clip" && row.Outcome == ModelFidelityOutcome.Dropped);
        Assert.All(dropped, row => Assert.Equal(ModelFidelityOutcome.Dropped, row.Outcome));
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(1, clip.GetProperty("sourceIndex").GetInt32());
        Assert.DoesNotContain(package.Names, name => name.Contains("animation_0000_", StringComparison.Ordinal));
        Assert.Same(clocked, source.Animations[0].MatrixTracks[0]);
    }

    /// <summary>Shares a bounded parent-and-child fixture with one automatic rest-only owner in the second clip.</summary>
    internal static ModelDocument NativeDocument()
    {
        var parent = new SceneMatrixTrack(1, [-1, -.25f, .75f, 1.5f],
            [
                BlendMatrixAnimationTests.Asymmetric(-1), BlendMatrixAnimationTests.Asymmetric(0), Singular(),
                BlendMatrixAnimationTests.Asymmetric(1)
            ],
            SceneMatrixInterpolation.QuadraticGranny2, 3,
            new SceneAnimationClock(-1, 1.5f, -1, 2, SceneAnimationCycle.Clamp),
            new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored, "native parent matrix clock"));
        var child = new SceneMatrixTrack(2, [-1, .25f, 1.5f],
            [
                BlendMatrixAnimationTests.Asymmetric(.25f), BlendMatrixAnimationTests.Asymmetric(-.5f),
                BlendMatrixAnimationTests.Asymmetric(.75f)
            ],
            SceneMatrixInterpolation.LinearExtrapolatedEnd,
            clock: new SceneAnimationClock(.5f, -.25f, -1, 2, SceneAnimationCycle.Clamp),
            sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored,
                "native child matrix clock"));
        var alternate = Track(SceneMatrixInterpolation.NextKey, 1,
            new SceneAnimationClock(-1, .5f, -1, 2, SceneAnimationCycle.Clamp));
        SceneAnimation[] clips =
        [
            new("same", [], matrixTracks: [parent, child], durationSeconds: 2,
                clock: new SceneAnimationClock(1, .25f, 0, 2, SceneAnimationCycle.Reverse)),
            new("same", [], matrixTracks: [alternate], durationSeconds: 2,
                clock: new SceneAnimationClock(1, .125f, -.5f, 1.5f, SceneAnimationCycle.Loop))
        ];
        return new ModelDocument("fixture", "matrix controller clocks", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same", BlendMatrixAnimationTests.Asymmetric(.125f), [1]),
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .4f),
                        new Vector3(1, 2, .5f)), [2]),
                new SceneNode("same", BlendMatrixAnimationTests.Asymmetric(-.25f), meshIndex: 0)
            ],
            [new SceneMesh("same", [new ScenePrimitive("same", BlendTestDocuments.Triangle(), [0, 1, 2])])],
            animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Checks original selectors, signed/repeated times and clock descriptors by their stored source-track ordinals.</summary>
    internal static void AssertMetadata(SceneAnimation source, JsonElement metadata)
    {
        Assert.Equal(source.DurationSeconds, metadata.GetProperty("authoredDurationSeconds").GetSingle());
        BlendClockAnimationTests.AssertClock(source.Clock!, metadata.GetProperty("clock"));
        var declarations = metadata.GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(source.MatrixTracks.Count, declarations.Length);
        foreach (var declaration in declarations)
        {
            Assert.Equal("matrix-tracks", declaration.GetProperty("sourceDomain").GetString());
            var track = source.MatrixTracks[declaration.GetProperty("sourceTrack").GetInt32()];
            Assert.Equal(track.NodeIndex, declaration.GetProperty("node").GetInt32());
            Assert.Equal(track.Interpolation.ToString(), declaration.GetProperty("interpolation").GetString());
            Assert.Equal(track.Times,
                declaration.GetProperty("sourceTimes").EnumerateArray().Select(value => value.GetSingle()));
            Assert.Equal(track.CurveDurationSeconds, declaration.GetProperty("curveDurationSeconds").GetSingle());
            Assert.Equal(track.SourcePolicy!.Evidence,
                declaration.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
            BlendClockAnimationTests.AssertClock(track.Clock!, declaration.GetProperty("clock"));
        }
    }

    /// <summary>Uses signed source knots, retaining repeated boundaries only for policies that explicitly allow them.</summary>
    private static SceneMatrixTrack Track(SceneMatrixInterpolation policy, int node, SceneAnimationClock clock)
    {
        float[] times = policy is SceneMatrixInterpolation.PreviousKey or SceneMatrixInterpolation.LinearClamped
            ? [-1, -.25f, .75f, 1.5f]
            : [-1, -.25f, .75f, .75f, 1.5f];
        var matrices = times
            .Select((_, index) => index == 2 ? Singular() : BlendMatrixAnimationTests.Asymmetric(index - 1)).ToArray();
        return new SceneMatrixTrack(node, times, matrices, policy,
            policy == SceneMatrixInterpolation.QuadraticGranny2 ? 3 : 0, clock,
            new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored, "original matrix clock knots"));
    }

    /// <summary>Retains shear and translation while deliberately losing one affine rank.</summary>
    private static Matrix4x4 Singular()
    {
        return new Matrix4x4(0, 0, 0, 0, .375f, 1.5f, .25f, 0, .125f, -.25f, .75f, 0, 2, -.5f, 1, 1);
    }

    /// <summary>Provides a rest transform that a full source matrix must replace completely.</summary>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        return BlendTestDocuments.Single(animations: clips,
            nodes:
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .4f),
                        new Vector3(1, 2, .5f)),
                    meshIndex: 0)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Reads the actual numeric archive stream through its manifest identity.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>
    ///     Independently evaluates mixed-policy numeric matrix curves, including their local linear discontinuity
    ///     bridges.
    /// </summary>
    private static double[] Sample(JsonElement channel, float[] times, float[] values, float time)
    {
        var policy = channel.GetProperty("interpolation").GetString();
        var cubic = policy == "CubicSpline";
        var stride = cubic ? 48 : 16;
        var offset = cubic ? 16 : 0;
        var left = 0;
        while (left + 1 < times.Length && times[left + 1] <= time)
        {
            left++;
        }

        if (left + 1 < times.Length && channel.TryGetProperty("segmentInterpolations", out var segments) &&
            segments.ValueKind == JsonValueKind.Array)
        {
            policy = segments[left].GetString();
        }

        var result = new double[16];
        for (var component = 0; component < 16; component++)
        {
            var a = values[left * stride + offset + component];
            if (left + 1 == times.Length || time <= times[left] || policy == "Step")
            {
                result[component] = a;
                continue;
            }

            var b = values[(left + 1) * stride + offset + component];
            var duration = (double)times[left + 1] - times[left];
            var u = (time - times[left]) / duration;
            result[component] = policy == "Linear"
                ? a * (1 - u) + b * u
                : (2 * u * u * u - 3 * u * u + 1) * a +
                  (u * u * u - 2 * u * u + u) * duration * values[left * stride + 32 + component] +
                  (-2 * u * u * u + 3 * u * u) * b +
                  (u * u * u - u * u) * duration * values[(left + 1) * stride + component];
        }

        return result;
    }
}
