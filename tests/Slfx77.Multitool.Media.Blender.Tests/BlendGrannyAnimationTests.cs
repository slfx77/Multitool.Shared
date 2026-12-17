// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Reads actual Granny packages and checks source retention, mixed numeric sampling and separately scoped
///     fidelity.
/// </summary>
public sealed class BlendGrannyAnimationTests
{
    /// <summary>Quadratic interiors between adjacent source floats carry a separate time bound even without duplicate knots.</summary>
    [Fact]
    public async Task AdjacentQuadraticInteriorHasSeparateTimeEvidence()
    {
        var second = MathF.BitIncrement(1);
        var third = MathF.BitIncrement(second);
        var curve = new SceneGrannyCurve(2, 3, [1, second, third],
            [0, 0, 0, 2, 2, 2, 0, 0, 0], third - 1);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, Document(curve, null));
        var rows = plan.Fidelity.Rows.Where(static row => row.ReasonCode == "animation-granny-interval-time").ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, static row => Assert.True(row.Bounds!.IsWithinLimit));
        Assert.All(rows, static row => Assert.Equal("seconds", row.Bounds!.Unit));
    }

    /// <summary>Translation and scale preserve complete raw controls and the declared policy for each supported degree.</summary>
    /// <param name="degree">The numeric source degree.</param>
    /// <param name="inclusive">Uses measured inclusive selection for degree zero.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    public async Task PackageRetainsSourceAndSamplesBothNumericTransforms(int degree, bool inclusive)
    {
        var selection = inclusive ? SceneGrannyKnotSelection.FirstAtOrAfter : SceneGrannyKnotSelection.FirstAfter;
        var curve = new SceneGrannyCurve(degree, 3, [.5f, 1, 1, 1.5f],
            [0, 1, 2, 2, 3, 4, 4, 5, 6, 8, 9, 10], degree == 2 ? 3 : 0, selection);
        var source = Document(curve, null);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(2, clip.GetProperty("durationSeconds").GetSingle());
        var channels = clip.GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(2, channels.Length);
        foreach (var channel in channels)
        {
            Compare(curve, package, channel, null,
            [
                0, .25f, .5f, MathF.BitIncrement(.5f), .75f, MathF.BitDecrement(1), 1, MathF.BitIncrement(1), 1.25f,
                1.5f, 1.75f, 2
            ]);
        }

        foreach (var metadata in clip.GetProperty("metadata").GetProperty("channels").EnumerateArray())
        {
            AssertSource(curve, metadata.GetProperty("grannyCurve"));
        }

        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.Outcome == ModelFidelityOutcome.Dropped);
        var rows = plan.Fidelity.Rows.Where(row => row.ReasonCode == "animation-granny-components").ToArray();
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.True(row.Bounds!.IsWithinLimit));
        var boundaries = plan.Fidelity.Rows.Where(row => row.ReasonCode == "animation-granny-boundary-time").ToArray();
        Assert.Equal(inclusive ? 2 : 0, boundaries.Length);
        foreach (var row in boundaries)
        {
            Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
            Assert.Equal("seconds", row.Bounds!.Unit);
            Assert.InRange(row.Bounds.ObservedError!.Value, double.Epsilon, .000001);
        }

        Assert.Empty(source.Animations[0].TransformTracks[0].Times);
        Assert.Empty(source.Animations[0].TransformTracks[0].Values);
    }

    /// <summary>
    ///     A positive or negative reached hull preserves source extrapolation and charges source storage before clock
    ///     error.
    /// </summary>
    /// <param name="phase">The nonzero signed source offset reached from the playback window.</param>
    [Theory]
    [InlineData(-3f)]
    [InlineData(2f)]
    public async Task ClockUsesReachedSourceRangeAndRetainsPriorError(float phase)
    {
        var curve = new SceneGrannyCurve(2, 3, [-2, 0, 0, 2],
            [10, 1, 0, 20, 2, 0, 30, 3, 0, 50, 5, 0], 4);
        var clock = new SceneAnimationClock(1, phase, -4, 5, SceneAnimationCycle.Clamp);
        var source = Document(curve, clock);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = package.Root.GetProperty("animations")[0];
        foreach (var channel in clip.GetProperty("channels").EnumerateArray())
        {
            Compare(curve, package, channel, clock, [0, .1875f, .4375f, .8125f, 1.0625f, 1.4375f, 1.75f, 2]);
        }

        var view = BlendAnimationCurves.Enumerate(source.Animations[0]).First();
        var lowered = BlendAnimationGrannyCurves.Source(view, TestContext.Current.CancellationToken);
        var retimed = BlendAnimationClockCurves.Lower(view, TestContext.Current.CancellationToken);
        Assert.Equal(phase, lowered.Times[0]);
        Assert.Equal(phase + 2, lowered.Times[^1]);
        Assert.True(lowered.MaximumAbsoluteComponentError > 0);
        Assert.True(retimed.Precision.Combined(0) >= lowered.MaximumAbsoluteComponentError / lowered.Magnitude);
        Assert.Contains(plan.Fidelity.Rows,
            row => row.ReasonCode == "animation-clock-curves" && row.Bounds!.IsWithinLimit);
        foreach (var metadata in clip.GetProperty("metadata").GetProperty("channels").EnumerateArray())
        {
            AssertSource(curve, metadata.GetProperty("grannyCurve"));
            Assert.Equal(phase, metadata.GetProperty("clock").GetProperty("phaseSeconds").GetSingle());
        }
    }

    /// <summary>Original terminal metadata determines inferred clip duration when no playback duration overrides it.</summary>
    [Fact]
    public async Task MissingDurationUsesRetainedKnotsAndTerminalDuration()
    {
        var curve = new SceneGrannyCurve(2, 3, [0, 1, 2], [0, 0, 0, 2, 4, 6, 4, 8, 12], 4);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document(curve, null, null));
        Assert.Equal(4, package.Root.GetProperty("animations")[0].GetProperty("durationSeconds").GetSingle());
    }

    /// <summary>Oversized source admission refuses the entire export before creating a package, rather than dropping a clip.</summary>
    [Fact]
    public async Task SourceBudgetRefusesWithoutCreatingOutput()
    {
        var count = SceneGrannyComponentConversion.MaximumKeys + 1;
        var curve = new SceneGrannyCurve(0, 3, Enumerable.Repeat(0f, count), Enumerable.Repeat(1f, count * 3));
        var document = Document(curve, null);
        using var tree = new BlendTestTree();
        var request = new BlenderPackageRequest(document, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "refused.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Cancellation stops numeric conversion without changing its source payload.</summary>
    [Fact]
    public void CanceledLoweringPreservesTheSource()
    {
        var curve = new SceneGrannyCurve(1, 3, [0, 1], [1, 2, 3, 4, 5, 6]);
        var channel = BlendAnimationCurves.Enumerate(Document(curve, null).Animations[0]).First();
        Assert.Throws<OperationCanceledException>(() =>
            BlendAnimationCurves.Lower(channel, new CancellationToken(true)));
        Assert.Equal(new float[] { 1, 2, 3, 4, 5, 6 }, curve.ControlPoints);
    }

    /// <summary>Builds two native numeric channels over an explicit nonidentity rest transform.</summary>
    /// <param name="curve">The unchanged shared source controls.</param>
    /// <param name="clock">Optional source clock applied to both channels.</param>
    /// <param name="duration">Explicit playback duration or null for inferred extent.</param>
    /// <returns>A renderable source document for package and native readback.</returns>
    internal static ModelDocument Document(SceneGrannyCurve curve, SceneAnimationClock? clock, float? duration = 2)
    {
        var tracks = new[] { SceneTransformProperty.Translation, SceneTransformProperty.Scale }.Select(property =>
            new SceneTransformTrack(0, property, [], [], SceneInterpolation.Granny,
                sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored,
                    "raw Granny controls"),
                clock: clock, grannyCurve: curve)).ToArray();
        return BlendTestDocuments.Single(
            animations: [new SceneAnimation("Granny", [], transformTracks: tracks, durationSeconds: duration)],
            nodes:
            [
                new SceneNode("actor", new SceneTrs(new Vector3(1, 2, 3), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Checks all retained numeric fields read independently from the package or saved action metadata.</summary>
    /// <param name="source">Unchanged original source payload.</param>
    /// <param name="metadata">The serialized retained Granny descriptor.</param>
    internal static void AssertSource(SceneGrannyCurve source, JsonElement metadata)
    {
        Assert.Equal(source.Degree, metadata.GetProperty("degree").GetInt32());
        Assert.Equal(source.ComponentCount, metadata.GetProperty("componentCount").GetInt32());
        Assert.Equal(source.CurveDurationSeconds, metadata.GetProperty("curveDurationSeconds").GetSingle());
        Assert.Equal(source.KnotSelection.ToString(), metadata.GetProperty("knotSelection").GetString());
        Assert.Equal(source.Times,
            metadata.GetProperty("times").EnumerateArray().Select(static value => value.GetSingle()));
        Assert.Equal(source.ControlPoints,
            metadata.GetProperty("controlPoints").EnumerateArray().Select(static value => value.GetSingle()));
    }

    /// <summary>Compares actual package bytes with direct immutable source sampling.</summary>
    private static void Compare(SceneGrannyCurve source, BlendTestPackage package, JsonElement channel,
        SceneAnimationClock? clock, float[] instants)
    {
        var times = package.Floats(channel.GetProperty("times").GetProperty("path").GetString()!);
        var values = package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!);
        var expected = new float[3];
        foreach (var instant in instants)
        {
            source.Sample(clock?.Map(instant) ?? instant, expected, TestContext.Current.CancellationToken);
            var actual = Sample(channel, times, values, instant);
            for (var component = 0; component < 3; component++)
            {
                Assert.InRange(Math.Abs(actual[component] - expected[component]), 0,
                    .00005 * Math.Max(1, Math.Abs(expected[component])));
            }
        }
    }

    /// <summary>Evaluates independent Hermite/linear/held package polynomials while retaining outgoing bridge policies.</summary>
    private static double[] Sample(JsonElement channel, float[] times, float[] values, float seconds)
    {
        var policy = channel.GetProperty("interpolation").GetString();
        var cubic = policy == "CubicSpline";
        var stride = cubic ? 9 : 3;
        var offset = cubic ? 3 : 0;
        var left = 0;
        while (left + 1 < times.Length && times[left + 1] <= seconds)
        {
            left++;
        }

        if (left + 1 < times.Length && channel.TryGetProperty("segmentInterpolations", out var segments) &&
            segments.ValueKind == JsonValueKind.Array)
        {
            policy = segments[left].GetString();
        }

        var result = new double[3];
        for (var component = 0; component < 3; component++)
        {
            var a = values[left * stride + offset + component];
            if (left + 1 == times.Length || seconds <= times[left] || policy == "Step")
            {
                result[component] = a;
                continue;
            }

            var b = values[(left + 1) * stride + offset + component];
            var delta = (double)times[left + 1] - times[left];
            var u = ((double)seconds - times[left]) / delta;
            result[component] = policy == "Linear"
                ? a * (1 - u) + b * u
                : (2 * u * u * u - 3 * u * u + 1) * a +
                  (u * u * u - 2 * u * u + u) * delta * values[left * stride + 6 + component] +
                  (-2 * u * u * u + 3 * u * u) * b +
                  (u * u * u - u * u) * delta * values[(left + 1) * stride + component];
        }

        return result;
    }
}
