// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks native B-spline payloads independently of destination curve conversion.</summary>
public sealed class BlendBSplineAnimationTests
{
    /// <summary>Every supported degree and control encoding preserves numeric sampling and its original descriptor.</summary>
    /// <param name="degree">The source polynomial degree.</param>
    /// <param name="quantized">Whether source controls use signed Int16 decoding.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public async Task NumericDegreesAndEncodingsRetainSourceSampling(int degree, bool quantized)
    {
        var spline = NumericSpline(degree, quantized);
        var track = Track(SceneTransformProperty.Translation, spline);
        var scale = Track(SceneTransformProperty.Scale, spline);
        var original = spline.ControlPoints.ToArray();
        var compact = spline.QuantizedControlPoints.ToArray();
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("spline", [], transformTracks: [track, scale])]));
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(spline.StopSeconds, clip.GetProperty("durationSeconds").GetSingle());
        var channels = clip.GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(["Translation", "Scale"], channels.Select(channel => channel.GetProperty("property").GetString()));
        foreach (var channel in channels)
        {
            Assert.Equal(degree switch { 0 => "Step", 1 => "Linear", _ => "CubicSpline" },
                channel.GetProperty("interpolation").GetString());
            var times = Read(package, channel, "times");
            var values = Read(package, channel, "values");
            Assert.Equal(.25f, times[0]);
            Assert.Equal(2.25f, times[^1]);
            for (var index = 0; index <= 160; index++)
            {
                var time = index / 64f;
                var expected = new float[3];
                spline.Sample(time, expected, TestContext.Current.CancellationToken);
                AssertNear(expected, Sample(channel, times, values, time), .00001);
            }

            foreach (var time in times.SelectMany(value => new[]
                         { MathF.BitDecrement(value), value, MathF.BitIncrement(value) }))
            {
                var expected = new float[3];
                spline.Sample(time, expected, TestContext.Current.CancellationToken);
                AssertNear(expected, Sample(channel, times, values, time), .00001);
            }
        }

        foreach (var declaration in clip.GetProperty("metadata").GetProperty("channels").EnumerateArray())
        {
            Assert.Equal("BSpline", declaration.GetProperty("interpolation").GetString());
            AssertDescriptor(spline, declaration.GetProperty("spline"));
            Assert.Equal("unchanged spline controls",
                declaration.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        }

        Assert.Equal(original, spline.ControlPoints);
        Assert.Equal(compact, spline.QuantizedControlPoints);
        Assert.Empty(track.Times);
        Assert.Empty(track.Values);
    }

    /// <summary>
    ///     Raw quaternion amplitudes survive component interpolation and are normalized only when interpreted as
    ///     orientations.
    /// </summary>
    /// <param name="quantized">Whether the quaternion uses compact source storage.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QuaternionPolynomialRetainsUnequalControlAmplitudes(bool quantized)
    {
        var spline = RotationSpline(quantized);
        var sourceControls = spline.ControlPoints.ToArray();
        var compactControls = spline.QuantizedControlPoints.ToArray();
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([
                new SceneAnimation("rotation", [], transformTracks: [Track(SceneTransformProperty.Rotation, spline)])
            ]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        var first = Sample(channel, times, values, 0);
        Assert.True(Math.Abs(Math.Sqrt(first.Sum(value => value * value)) - 1) > .25,
            "Normalizing source controls before interpolation changes the source curve.");
        for (var index = 0; index <= 256; index++)
        {
            var time = index / 128f;
            var raw = new float[4];
            spline.Sample(time, raw, TestContext.Current.CancellationToken);
            var output = Sample(channel, times, values, time);
            AssertNear(raw, output, .00001);
            Assert.InRange(AngleDegrees(raw, output), 0, .1);
        }

        AssertDescriptor(spline, clip.GetProperty("metadata").GetProperty("channels")[0].GetProperty("spline"));
        Assert.Equal(sourceControls, spline.ControlPoints);
        Assert.Equal(compactControls, spline.QuantizedControlPoints);
    }

    /// <summary>Scalar Euler and partial morph sources retain independent knot grids and complete duration inference.</summary>
    [Fact]
    public async Task ScalarEulerAndMorphSplinesRetainIndependentChannels()
    {
        var angle = new SceneBSplineCurve(2, 1, .25f, 1.75f, new[] { 0, .5f, 1.5f });
        var weight = new SceneBSplineCurve(3, 1, .5f, 3, new[] { 0, .2f, .8f, 1 });
        var held = new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [0]);
        var clip = new SceneAnimation("scalar", [],
            eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz,
                    new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: angle), held, held)
            ],
            morphTargetTracks:
            [new SceneMorphTargetTrack(0, 0, new SceneCurve(1, [], [], SceneInterpolation.BSpline, spline: weight))]);
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document([clip], primitive));
        var exported = package.Root.GetProperty("animations")[0];
        Assert.Equal(3, exported.GetProperty("durationSeconds").GetSingle());
        Assert.Equal(4, exported.GetProperty("channels").GetArrayLength());
        var channels = exported.GetProperty("channels").EnumerateArray().Where(channel =>
            channel.GetProperty("property").GetString() == "MorphWeights" ||
            channel.GetProperty("componentOffset").GetInt32() == 0).ToArray();
        Assert.Equal(["EulerRotation", "MorphWeights"],
            channels.Select(channel => channel.GetProperty("property").GetString()));
        for (var index = 0; index < channels.Length; index++)
        {
            var spline = index == 0 ? angle : weight;
            var times = Read(package, channels[index], "times");
            var values = Read(package, channels[index], "values");
            Assert.Equal(spline.StartSeconds, times[0]);
            Assert.Equal(spline.StopSeconds, times[^1]);
            for (var sample = 0; sample <= 96; sample++)
            {
                var expected = new float[1];
                spline.Sample(sample / 32f, expected, TestContext.Current.CancellationToken);
                AssertNear(expected, Sample(channels[index], times, values, sample / 32f), .00001);
            }
        }
    }

    /// <summary>Zero crossings and unqualified small raw amplitudes refuse the entire package before creating output.</summary>
    /// <param name="crossesZero">Uses a sign-changing raw curve instead of uniformly unsupported small amplitude.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnqualifiedQuaternionRefusesAtomically(bool crossesZero)
    {
        float[] controls = crossesZero ? [0, 0, 0, 1, 0, 0, 0, -1] : [0, 0, 0, .01f, 0, 0, 0, .02f];
        var spline = new SceneBSplineCurve(1, 4, 0, 2, controls);
        var source = Document([
            new SceneAnimation("valid", [],
                transformTracks: [Track(SceneTransformProperty.Translation, NumericSpline(1, false))]),
            new SceneAnimation("invalid", [], transformTracks: [Track(SceneTransformProperty.Rotation, spline)])
        ]);
        await RefusesBeforeOutput(source);
        Assert.Equal(controls, spline.ControlPoints);
    }

    /// <summary>Derived spline keys count toward native storage even when the original track has no ordinary keys.</summary>
    [Fact]
    public async Task DerivedSplinePayloadCannotEvadeNativeBudget()
    {
        const int count = 524_288;
        var spline = new SceneBSplineCurve(0, 3, 0, 16384, new float[count * 3]);
        var track = Track(SceneTransformProperty.Translation, spline);
        await RefusesBeforeOutput(Document([new SceneAnimation("budget", [], transformTracks: [track])]));
        Assert.Equal(count, spline.ControlPointCount);
        Assert.Empty(track.Times);
    }

    /// <summary>Cancellation preserves compact controls and prevents publishing a partial archive.</summary>
    [Fact]
    public async Task CanceledSplinePackagePreservesCompactSource()
    {
        var spline = NumericSpline(3, true);
        var original = spline.QuantizedControlPoints.ToArray();
        var request = Request(Document([
            new SceneAnimation("cancel", [], transformTracks: [Track(SceneTransformProperty.Translation, spline)])
        ]));
        using var tree = new BlendTestTree();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var path = Path.Combine(tree.OutputDirectory, "cancel.zip");
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageWriter.BuildManifest(request, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BlenderPackageWriter.WriteAsync(request, path, cancellationToken: cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(original, spline.QuantizedControlPoints);
    }

    /// <summary>Constructs four exactly timed spans with signed, unequal numeric controls.</summary>
    internal static SceneBSplineCurve NumericSpline(int degree, bool quantized)
    {
        var count = (degree + 4) * 3;
        var compact = new short[count];
        for (var index = 0; index < count; index++)
        {
            compact[index] = (short)(index * 4093 % 50000 - 25000);
        }

        compact[0] = short.MinValue;
        return quantized
            ? new SceneBSplineCurve(degree, 3, .25f, 2.25f, compact, .25f, -1.5f)
            : new SceneBSplineCurve(degree, 3, .25f, 2.25f, compact.Select(value => value / 16384f));
    }

    /// <summary>Provides a positive-W cubic with unequal raw control amplitudes and a nontrivial three-axis orientation.</summary>
    internal static SceneBSplineCurve RotationSpline(bool quantized)
    {
        return quantized
            ? new SceneBSplineCurve(3, 4, 0, 2,
                new short[]
                {
                    0, 0, 0, 32767, 10000, -6000, 3000, 26000, -3000, 12000, 6000, 12000, 6000, 3000, -10000, 21000
                }, 0, 2)
            : new SceneBSplineCurve(3, 4, 0, 2,
                new[] { 0, 0, 0, 2, .6f, -.4f, .2f, 1.6f, -.2f, .8f, .4f, .7f, .4f, .2f, -.6f, 1.3f });
    }

    /// <summary>Creates an immutable source declaration with no synthetic ordinary keys.</summary>
    internal static SceneTransformTrack Track(SceneTransformProperty property, SceneBSplineCurve spline, int node = 0)
    {
        return new SceneTransformTrack(node, property, [], [], SceneInterpolation.BSpline, spline: spline,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored,
                "unchanged spline controls"));
    }

    /// <summary>Uses explicit nonidentity rest TRS so partial animation cannot silently replace defaults.</summary>
    private static ModelDocument Document(SceneAnimation[] clips, ScenePrimitive? primitive = null)
    {
        return BlendTestDocuments.Single(primitive, animations: clips,
            nodes:
            [
                new SceneNode("same",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, .4f),
                        new Vector3(1, 2, .5f)),
                    meshIndex: 0)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Checks every retained descriptor field without conflating decoded and compact controls.</summary>
    internal static void AssertDescriptor(SceneBSplineCurve source, JsonElement actual)
    {
        Assert.Equal(source.Degree, actual.GetProperty("degree").GetInt32());
        Assert.Equal(source.ComponentCount, actual.GetProperty("componentCount").GetInt32());
        Assert.Equal(source.ControlPointCount, actual.GetProperty("controlPointCount").GetInt32());
        Assert.Equal(source.StartSeconds, actual.GetProperty("startSeconds").GetSingle());
        Assert.Equal(source.StopSeconds, actual.GetProperty("stopSeconds").GetSingle());
        Assert.Equal(source.IsQuantized, actual.GetProperty("isQuantized").GetBoolean());
        if (source.IsQuantized)
        {
            Assert.Equal(source.Bias, actual.GetProperty("bias").GetSingle());
            Assert.Equal(source.Multiplier, actual.GetProperty("multiplier").GetSingle());
        }
    }

    /// <summary>Creates a direct package request to exercise admission without writer-plan assumptions.</summary>
    private static BlenderPackageRequest Request(ModelDocument source)
    {
        return new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
    }

    /// <summary>Ensures both manifest planning and direct writing refuse without leaving any archive.</summary>
    private static async Task RefusesBeforeOutput(ModelDocument source)
    {
        using var tree = new BlendTestTree();
        var request = Request(source);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "refused.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Reads a package stream independently of the numeric lowering implementation.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>Evaluates serialized component interpolation using double arithmetic and standard Hermite basis functions.</summary>
    private static double[] Sample(JsonElement channel, float[] times, float[] values, float time)
    {
        var width = channel.GetProperty("width").GetInt32();
        var policy = channel.GetProperty("interpolation").GetString();
        var cubic = policy == "CubicSpline";
        var stride = width * (cubic ? 3 : 1);
        var offset = cubic ? width : 0;
        var left = 0;
        while (left + 1 < times.Length && times[left + 1] <= time)
        {
            left++;
        }

        var output = new double[width];
        for (var component = 0; component < width; component++)
        {
            var a = values[left * stride + offset + component];
            if (left + 1 == times.Length || time <= times[left] || policy == "Step")
            {
                output[component] = a;
                continue;
            }

            var b = values[(left + 1) * stride + offset + component];
            var duration = (double)times[left + 1] - times[left];
            var u = (time - times[left]) / duration;
            output[component] = policy == "Linear"
                ? a * (1 - u) + b * u
                : (2 * u * u * u - 3 * u * u + 1) * a + (u * u * u - 2 * u * u + u) * duration *
                  values[left * stride + 2 * width + component] +
                  (-2 * u * u * u + 3 * u * u) * b +
                  (u * u * u - u * u) * duration * values[(left + 1) * stride + component];
        }

        return output;
    }

    /// <summary>Checks component precision separately from quaternion orientation equivalence.</summary>
    private static void AssertNear(float[] expected, double[] actual, double tolerance)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var component = 0; component < expected.Length; component++)
        {
            Assert.InRange(actual[component], expected[component] - tolerance, expected[component] + tolerance);
        }
    }

    /// <summary>Measures angular orientation error after independent double-precision normalization.</summary>
    private static double AngleDegrees(float[] expected, double[] actual)
    {
        var dot = 0d;
        var a = 0d;
        var b = 0d;
        for (var component = 0; component < 4; component++)
        {
            dot += expected[component] * actual[component];
            a += (double)expected[component] * expected[component];
            b += actual[component] * actual[component];
        }

        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(a * b), 0, 1)) * 180 / Math.PI;
    }
}
