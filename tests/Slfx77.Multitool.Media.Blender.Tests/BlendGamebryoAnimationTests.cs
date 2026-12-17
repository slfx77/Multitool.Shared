// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks certified Gamebryo counter-warp conversion without changing the reader's authored sign chain.</summary>
public sealed class BlendGamebryoAnimationTests
{
    private static readonly float[] HeldSampleTimes = [0, .375f, .8125f, 2];

    /// <summary>Negative-dot unit keys retain their source signs, nonuniform intervals and counter-warped orientation.</summary>
    [Fact]
    public async Task CounterWarpedRotationRetainsSourceAndNativePolynomial()
    {
        var track = Track();
        var originalTimes = track.Times.ToArray();
        var originalValues = track.Values.ToArray();
        var source = Document([new SceneAnimation("same", [], transformTracks: [track])]);
        var token = TestContext.Current.CancellationToken;
        var analysis = SceneGamebryoComponentConversion.Analyze(track, token);
        Assert.InRange(analysis.MinimumNorm, .125, 1);
        Assert.InRange(analysis.MaximumNorm, 1, 8);
        Assert.True(analysis.MaximumComponentError > 0,
            "The coefficient certificate must account for stored derivative conversion.");
        Assert.InRange(analysis.MaximumAngularErrorDegrees, double.Epsilon, .1);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var certificate = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation-gamebryo-quaternion");
        Assert.Equal("animation/transform-tracks/0/rotation", certificate.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, certificate.Outcome);
        Assert.NotNull(certificate.Bounds);
        Assert.True(certificate.Bounds.IsWithinLimit);
        Assert.Equal("degrees", certificate.Bounds.Unit);
        Assert.Contains("excludes", certificate.Description, StringComparison.Ordinal);
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(0, clip.GetProperty("sourceIndex").GetInt32());
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        Assert.Equal("transform-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(0, channel.GetProperty("sourceTrack").GetInt32());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        var lowered = SceneGamebryoComponentConversion.Lower(track, token);
        Assert.Equal(analysis.KeyCount, times.Length);
        Assert.Equal(lowered.Times, times);
        Assert.Equal(lowered.Values, values);
        Assert.Equal(SceneInterpolation.CubicSpline, lowered.Interpolation);
        var emitted = new SceneCurve(4, times, values, lowered.Interpolation);
        for (var key = 0; key < track.Times.Count; key++)
        {
            var raw = new float[4];
            emitted.Sample(track.Times[key], raw, token);
            for (var component = 0; component < 4; component++)
            {
                Assert.InRange(raw[component], originalValues[key * 4 + component] - .000001f,
                    originalValues[key * 4 + component] + .000001f);
            }
        }

        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var samples = Enumerable.Range(0, track.Times.Count - 1).SelectMany(segment => Enumerable.Range(0, 33)
                .Select(index =>
                    track.Times[segment] + (track.Times[segment + 1] - track.Times[segment]) * index / 32f))
            .Concat(track.Times.SelectMany(time => new[] { MathF.BitDecrement(time), time, MathF.BitIncrement(time) }));
        // This source grid checks the exported representation; continuous admission is established by the certificate.
        foreach (var time in samples)
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            Assert.True(Matrix4x4.Decompose(pose.LocalMatrices.Span[0], out _, out var expected, out _));
            var raw = new float[4];
            emitted.Sample(time, raw, token);
            Assert.InRange(
                BlendQuaternionPolynomialTests.AngleDegrees(expected, new Quaternion(raw[0], raw[1], raw[2], raw[3])),
                0, .1);
        }

        AssertDescriptor(track, Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray()));
        Assert.Equal(originalTimes, track.Times);
        Assert.Equal(originalValues, track.Values);
        Assert.Null(track.Clock);
        Assert.Equal(SceneInterpolation.GamebryoCounterWarpedNlerp, track.Interpolation);
        Assert.True(Quaternion.Dot(new Quaternion(0, 0, 0, 1), new Quaternion(.5f, .5f, .5f, -.5f)) < 0);
    }

    /// <summary>A single Gamebryo key becomes a held raw component channel without replacing its negative sign.</summary>
    [Fact]
    public async Task SingletonRetainsHeldSourceSign()
    {
        float[] raw = [-.5f, -.5f, -.5f, -.5f];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [.375f], raw,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("held", [], transformTracks: [track], durationSeconds: 2)]));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal([.375f], times);
        Assert.Equal(raw, values);
        var emitted = new SceneCurve(4, times, values, SceneInterpolation.Step);
        foreach (var time in HeldSampleTimes)
        {
            var sampled = new float[4];
            emitted.Sample(time, sampled, TestContext.Current.CancellationToken);
            Assert.Equal(raw, sampled);
        }

        Assert.Equal(raw, track.Values);
    }

    /// <summary>Antipodal and near-antipodal raw interpolation refuse the whole export instead of silently dropping one clip.</summary>
    /// <param name="antipodal">Uses an exact zero midpoint instead of a near-zero raw amplitude.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnqualifiedRawNormRefusesBeforeOutput(bool antipodal)
    {
        var end = antipodal ? new Quaternion(0, 0, 0, -1) : Quaternion.Normalize(new Quaternion(0, 0, .01f, -1));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
            [0, 0, 0, 1, end.X, end.Y, end.Z, end.W], SceneInterpolation.GamebryoCounterWarpedNlerp);
        var original = track.Values.ToArray();
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 1, 2, 3]);
        var source = Document([
            new SceneAnimation("same", [], transformTracks: [translation]),
            new SceneAnimation("same", [], transformTracks: [translation, track])
        ]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        using var tree = new BlendTestTree();
        var request = Request(source);
        await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, source));
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "refused.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(original, track.Values);
    }

    /// <summary>
    ///     Cancellation reaches the shared conversion and package publication without changing the original source
    ///     buffers.
    /// </summary>
    [Fact]
    public async Task CancellationLeavesSourceAndOutputUntouched()
    {
        var track = Track();
        var original = track.Values.ToArray();
        using var tree = new BlendTestTree();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneGamebryoComponentConversion.Analyze(track, cancellation.Token));
        Assert.Throws<OperationCanceledException>(() =>
            SceneGamebryoComponentConversion.Lower(track, cancellation.Token));
        var request = Request(Document([new SceneAnimation("cancel", [], transformTracks: [track])]));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "cancel.zip"), cancellationToken: cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(original, track.Values);
    }

    /// <summary>
    ///     Authors exact unit keys whose consecutive dots are negative one half and whose raw interpolation stays clear
    ///     of zero.
    /// </summary>
    /// <param name="node">The stable source node ordinal.</param>
    /// <param name="reverse">Reverses the source orientation sequence for the second saved-file clip.</param>
    internal static SceneTransformTrack Track(int node = 0, bool reverse = false)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Rotation,
            [.125f, .5f, 1.75f], reverse
                ? [-.5f, .5f, -.5f, .5f, .5f, .5f, .5f, -.5f, 0, 0, 0, 1]
                : [0, 0, 0, 1, .5f, .5f, .5f, -.5f, -.5f, .5f, -.5f, .5f],
            SceneInterpolation.GamebryoCounterWarpedNlerp,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(9, SceneValueProvenance.Authored,
                reverse ? "reverse authored sign chain" : "authored sign chain"));
    }

    /// <summary>Checks the original source interpolation, owner ordinal and policy after package or native-file persistence.</summary>
    internal static void AssertDescriptor(SceneTransformTrack track, JsonElement declaration)
    {
        Assert.Equal("GamebryoCounterWarpedNlerp", declaration.GetProperty("interpolation").GetString());
        Assert.Equal("transform-tracks", declaration.GetProperty("sourceDomain").GetString());
        Assert.Equal(0, declaration.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(track.NodeIndex, declaration.GetProperty("node").GetInt32());
        Assert.Equal("Rotation", declaration.GetProperty("property").GetString());
        var policy = declaration.GetProperty("sourcePolicy");
        Assert.Equal(9, policy.GetProperty("priority").GetInt32());
        Assert.Equal(track.SourcePolicy!.Evidence, policy.GetProperty("evidence").GetString());
    }

    /// <summary>Builds a valid unit-scale source so the public pose evaluator exposes its original orientation directly.</summary>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        return BlendTestDocuments.Single(animations: clips,
            nodes: [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Exercises direct package admission without depending on fidelity-plan filtering.</summary>
    private static BlenderPackageRequest Request(ModelDocument source)
    {
        return new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
    }

    /// <summary>Reads the serialized Float32 stream independently of conversion.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }
}
