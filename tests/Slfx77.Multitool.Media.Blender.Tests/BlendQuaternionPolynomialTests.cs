// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks raw quaternion polynomial payloads independently of Blender's native curve evaluator.</summary>
public sealed class BlendQuaternionPolynomialTests
{
    private static readonly float[] SampleTimes = [0, .171875f, .34375f, .4375f, .78125f, 1.109375f, 1.625f, 2.125f];
    private static readonly float[] HeldSampleTimes = [0, .375f, .8125f, 2];

    /// <summary>
    ///     Nonunit interior samples, opposing unit key hemispheres and nonuniform intervals retain the original component
    ///     curve.
    /// </summary>
    /// <param name="policy">The original component interpolation policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline)]
    [InlineData(SceneInterpolation.Hermite)]
    public async Task RawPolynomialRetainsComponentsAndSourceDeclarations(SceneInterpolation policy)
    {
        var track = SafeTrack(policy);
        var timesBefore = track.Times.ToArray();
        var valuesBefore = track.Values.ToArray();
        var source = Document([new SceneAnimation("same", [], transformTracks: [track])]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
        var certificate = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation-quaternion-polynomial");
        Assert.Equal("animation/transform-tracks/0/rotation", certificate.FeatureId);
        Assert.Equal(
            policy == SceneInterpolation.CubicSpline
                ? ModelFidelityOutcome.Converted
                : ModelFidelityOutcome.Approximated,
            certificate.Outcome);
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
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal(0, clip.GetProperty("sourceIndex").GetInt32());
        Assert.Equal("Rotation", channel.GetProperty("property").GetString());
        Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
        Assert.Equal("CubicSpline", channel.GetProperty("interpolation").GetString());
        Assert.Equal("transform-tracks", channel.GetProperty("sourceDomain").GetString());
        Assert.Equal(0, channel.GetProperty("sourceTrack").GetInt32());
        Assert.Equal(4, channel.GetProperty("width").GetInt32());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal(timesBefore, times);
        var converted = policy == SceneInterpolation.CubicSpline
            ? valuesBefore
            : SceneSourceCurveConversion.Lower(track.Times, track.Values, 4, policy, track.TbcParameters,
                track.TbcEndpoints, TestContext.Current.CancellationToken).Values;
        Assert.Equal(converted, values);
        Assert.True(Quaternion.Dot(Key(values, 0), Key(values, 1)) < 0,
            "Raw polynomial keys must not be hemisphere-adjusted.");
        var curve = RawCurve(track);
        var interior = new float[4];
        curve.Sample(.3125f, interior, TestContext.Current.CancellationToken);
        var interiorNorm = Math.Sqrt(interior.Sum(value => (double)value * value));
        Assert.True(Math.Abs(interiorNorm - 1) > .25, "The raw polynomial must retain nonunit interior amplitudes.");
        // These spot checks detect serialization regressions; continuous admission belongs to the Core certificate.
        foreach (var time in SampleTimes
                     .Concat(times.SelectMany(value => new[]
                         { MathF.BitDecrement(value), value, MathF.BitIncrement(value) })))
        {
            var expected = new float[4];
            curve.Sample(time, expected, TestContext.Current.CancellationToken);
            var actual = Sample(times, values, "CubicSpline", time);
            for (var component = 0; component < 4; component++)
            {
                Assert.InRange(actual[component], expected[component] - .00001, expected[component] + .00001);
            }

            Assert.InRange(AngleDegrees(new Quaternion(expected[0], expected[1], expected[2], expected[3]),
                new Quaternion((float)actual[0], (float)actual[1], (float)actual[2], (float)actual[3])), 0, .1);
        }

        AssertDescriptor(track, Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray()));
        Assert.Equal(timesBefore, track.Times);
        Assert.Equal(valuesBefore, track.Values);
        Assert.Null(track.TbcParameters);
        Assert.Null(track.TbcEndpoints);
        Assert.Equal(policy, track.Interpolation);
    }

    /// <summary>
    ///     Singleton Hermite holds its authored unit key while constant declarations retain their exact nonunit source
    ///     metadata.
    /// </summary>
    /// <param name="policy">The original polynomial policy.</param>
    /// <param name="constant">Uses an explicit constant instead of one authored key.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite, false)]
    [InlineData(SceneInterpolation.CubicSpline, true)]
    [InlineData(SceneInterpolation.Hermite, true)]
    public async Task ConstantAndSingletonPoliciesRemainHeld(SceneInterpolation policy, bool constant)
    {
        float[] raw = [.75f, -.25f, .5f, -1.5f];
        if (!constant)
        {
            var unit = Quaternion.Normalize(new Quaternion(raw[0], raw[1], raw[2], raw[3]));
            raw = [unit.X, unit.Y, unit.Z, unit.W];
        }

        float[] triples = [.1f, .2f, 0, -.3f, .. raw, -.2f, .3f, 0, .4f];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, constant ? [] : [.375f],
            constant ? [] : triples, policy,
            state: constant ? SceneAnimationChannelState.Constant : SceneAnimationChannelState.Keyed,
            staticValue: constant ? raw : null);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("held", [], transformTracks: [track], durationSeconds: 2)]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        const string interpolation = "Step";
        Assert.Equal(interpolation, channel.GetProperty("interpolation").GetString());
        Assert.Equal(2, clip.GetProperty("durationSeconds").GetSingle());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Single(times);
        if (!constant)
        {
            Assert.Equal("ComponentPolynomial", channel.GetProperty("rotationCurve").GetString());
            Assert.Equal(raw, values);
            Assert.Equal([.375f], track.Times);
            Assert.Equal(triples, track.Values);
        }
        else
        {
            Assert.Empty(track.Times);
            Assert.Empty(track.Values);
            Assert.Equal(raw, track.StaticValue);
            Assert.Equal(raw,
                clip.GetProperty("metadata").GetProperty("channels")[0].GetProperty("staticValue").EnumerateArray()
                    .Select(value => value.GetSingle()));
        }

        foreach (var time in HeldSampleTimes)
        {
            var actual = Sample(times, values, interpolation, time);
            Assert.InRange(AngleDegrees(new Quaternion(raw[0], raw[1], raw[2], raw[3]),
                new Quaternion((float)actual[0], (float)actual[1], (float)actual[2], (float)actual[3])), 0, .1);
        }
    }

    /// <summary>Unsafe amplitude domains refuse the complete export, including its otherwise valid clip and channel.</summary>
    /// <param name="policy">The original polynomial policy.</param>
    /// <param name="failure">The raw amplitude failure.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline, "zero crossing")]
    [InlineData(SceneInterpolation.Hermite, "zero crossing")]
    [InlineData(SceneInterpolation.CubicSpline, "small")]
    [InlineData(SceneInterpolation.Hermite, "small")]
    [InlineData(SceneInterpolation.CubicSpline, "large")]
    [InlineData(SceneInterpolation.Hermite, "large")]
    public async Task UnsafePolynomialRefusesWholeExport(SceneInterpolation policy, string failure)
    {
        var b = failure == "zero crossing" ? -1 : 1;
        var normalizedTangent = failure == "small" ? -3.96f : failure == "large" ? 32 : 0;
        var tangent = policy == SceneInterpolation.CubicSpline ? normalizedTangent / 2 : normalizedTangent;
        // Unit endpoint keys stay structurally valid; the raw interior reaches zero, .01 or 9.
        float[] triples =
        [
            0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, tangent,
            0, 0, 0, -tangent, 0, 0, 0, b, 0, 0, 0, 0
        ];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 2],
            triples, policy);
        var valid = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 1, 2, 3]);
        var source = Document([
            new SceneAnimation("same", [], transformTracks: [valid]),
            new SceneAnimation("same", [], transformTracks: [valid, track])
        ]);
        await RefusesBeforeOutput(source);
        Assert.Equal(triples, track.Values);
    }

    /// <summary>Cancellation refuses publication without modifying source keys, tangent declarations or endpoint vectors.</summary>
    /// <param name="policy">The original polynomial policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline)]
    [InlineData(SceneInterpolation.Hermite)]
    public async Task CanceledPolynomialLeavesNoOutput(SceneInterpolation policy)
    {
        var track = SafeTrack(policy);
        var original = track.Values.ToArray();
        using var tree = new BlendTestTree();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var request = Request(Document([new SceneAnimation("cancel", [], transformTracks: [track])]));
        Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageWriter.BuildManifest(request, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "cancel.zip"), cancellationToken: cancellation.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
        Assert.Equal(original, track.Values);
    }

    /// <summary>Oversized native payloads refuse from collection counts before enumerating or allocating the source curve.</summary>
    /// <param name="policy">The original polynomial policy.</param>
    [Theory]
    [InlineData(SceneInterpolation.CubicSpline)]
    [InlineData(SceneInterpolation.Hermite)]
    public void NativeBudgetRefusesBeforeSourceTraversal(SceneInterpolation policy)
    {
        const int count = 400_000;
        var curve = new BlendAnimationCurve("transform-tracks", 0, 0, "Rotation", 0, 4,
            new CountOnlyList<float>(count), new CountOnlyList<float>(count * 12),
            policy, SceneAnimationChannelState.Keyed, null, null, null, null);
        var error = Assert.Throws<NotSupportedException>(() =>
            BlendAnimationCurves.Lower(curve, TestContext.Current.CancellationToken));
        Assert.Contains("bounded", error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Native admission preserves the existing structural rejection of component TBC, nonunit keys and singleton
    ///     CubicSpline.
    /// </summary>
    /// <param name="failure">The structurally invalid source declaration.</param>
    [Theory]
    [InlineData("component TBC")]
    [InlineData("nonunit CubicSpline")]
    [InlineData("nonunit Hermite")]
    [InlineData("singleton CubicSpline")]
    public void InvalidSourcePoliciesStillFailStructuralValidation(string failure)
    {
        var policy = failure == "component TBC" ? SceneInterpolation.Tbc :
            failure == "nonunit Hermite" ? SceneInterpolation.Hermite : SceneInterpolation.CubicSpline;
        var singleton = failure == "singleton CubicSpline";
        var amplitude = failure.StartsWith("nonunit", StringComparison.Ordinal) ? 2f : 1f;
        float[] key = [0, 0, 0, 0, 0, 0, 0, amplitude, 0, 0, 0, 0];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, singleton ? [0] : [0, 2],
            policy == SceneInterpolation.Tbc ? [0, 0, 0, 1, 0, 0, 0, 1] : singleton ? key : [.. key, .. key], policy,
            tbcParameters: policy == SceneInterpolation.Tbc
                ? [new SceneTbcParameters(0, 0, 0), new SceneTbcParameters(0, 0, 0)]
                : null,
            tbcEndpoints: policy == SceneInterpolation.Tbc
                ? new SceneTbcEndpointTangents([0, 0, 0, 0], [0, 0, 0, 0])
                : null);
        var source = Document([new SceneAnimation("invalid source", [], transformTracks: [track])]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Authors unit quaternion keys with opposing hemispheres and positive Z, while preserving arbitrary source
    ///     tangents.
    /// </summary>
    /// <param name="policy">The source component interpolation policy.</param>
    /// <param name="node">The source node ordinal.</param>
    internal static SceneTransformTrack SafeTrack(SceneInterpolation policy, int node = 0)
    {
        float[] values =
        [
            .03f, -.04f, 0, .05f, 1.5f, .25f, .5f, 1, .4f, -.2f, 0, .3f,
            -.3f, .1f, 0, -.25f, -1.25f, -.5f, .5f, -.75f, .2f, .4f, 0, -.15f,
            -.15f, -.2f, 0, .35f, .75f, -.25f, .5f, 1.25f, -.05f, .06f, 0, .02f
        ];
        for (var index = 0; index < 3; index++)
        {
            // Fixture construction authors legal unit keys; no exporter or sampler normalization is performed here.
            var unit = Quaternion.Normalize(Key(values, index));
            values[index * 12 + 4] = unit.X;
            values[index * 12 + 5] = unit.Y;
            values[index * 12 + 6] = unit.Z;
            values[index * 12 + 7] = unit.W;
        }

        return new SceneTransformTrack(node, SceneTransformProperty.Rotation, [.125f, .5f, 1.75f], values, policy,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(7, SceneValueProvenance.Authored,
                "raw polynomial " + policy));
    }

    /// <summary>Uses Core's ordinary numeric sampler without introducing quaternion normalization into the source curve.</summary>
    internal static SceneCurve RawCurve(SceneTransformTrack track)
    {
        return new SceneCurve(4, track.Times, track.Values, track.Interpolation);
    }

    /// <summary>Checks source identity and tangent policy after package or saved-file serialization.</summary>
    internal static void AssertDescriptor(SceneTransformTrack track, JsonElement actual)
    {
        Assert.Equal(track.Interpolation.ToString(), actual.GetProperty("interpolation").GetString());
        Assert.Equal("transform-tracks", actual.GetProperty("sourceDomain").GetString());
        Assert.Equal(track.NodeIndex, actual.GetProperty("node").GetInt32());
        Assert.Equal("Rotation", actual.GetProperty("property").GetString());
        Assert.Equal(track.SourcePolicy!.Evidence,
            actual.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        Assert.Equal(7, actual.GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        Assert.False(actual.TryGetProperty("tbcParameters", out _));
        Assert.False(actual.TryGetProperty("tbcEndpoints", out _));
    }

    /// <summary>Normalizes both orientations in double precision before measuring their shortest angular separation.</summary>
    internal static double AngleDegrees(Quaternion expected, Quaternion actual)
    {
        var dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y + (double)expected.Z * actual.Z +
                  (double)expected.W * actual.W;
        var a = (double)expected.X * expected.X + (double)expected.Y * expected.Y + (double)expected.Z * expected.Z +
                (double)expected.W * expected.W;
        var b = (double)actual.X * actual.X + (double)actual.Y * actual.Y + (double)actual.Z * actual.Z +
                (double)actual.W * actual.W;
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(a * b), 0, 1)) * 180 / Math.PI;
    }

    /// <summary>Uses explicit rest TRS to keep partial rotation channels separate from rest translation and scale.</summary>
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

    /// <summary>Creates a package request without relying on fidelity-plan filtering.</summary>
    private static BlenderPackageRequest Request(ModelDocument source)
    {
        return new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
    }

    /// <summary>Exercises planning, manifest admission and direct writing before checking for any partial archive.</summary>
    private static async Task RefusesBeforeOutput(ModelDocument source)
    {
        using var tree = new BlendTestTree();
        var request = Request(source);
        await Assert.ThrowsAsync<NotSupportedException>(() => BlendTestWriter.PlanAsync(tree, source));
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "refused.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>Reads an emitted stream independently from the conversion implementation.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>Reads the value slot of one cubic quaternion key.</summary>
    private static Quaternion Key(float[] values, int index)
    {
        return new Quaternion(values[index * 12 + 4], values[index * 12 + 5], values[index * 12 + 6],
            values[index * 12 + 7]);
    }

    /// <summary>Evaluates emitted raw components with the standard double-precision Hermite basis.</summary>
    private static double[] Sample(float[] times, float[] values, string interpolation, float time)
    {
        var cubic = interpolation == "CubicSpline";
        var stride = cubic ? 12 : 4;
        var offset = cubic ? 4 : 0;
        var left = 0;
        while (left + 1 < times.Length && times[left + 1] <= time)
        {
            left++;
        }

        var output = new double[4];
        for (var component = 0; component < 4; component++)
        {
            var a = values[left * stride + offset + component];
            if (left + 1 == times.Length || time <= times[left] || !cubic)
            {
                output[component] = a;
                continue;
            }

            var b = values[(left + 1) * stride + offset + component];
            var duration = (double)times[left + 1] - times[left];
            var u = (time - times[left]) / duration;
            output[component] = (2 * u * u * u - 3 * u * u + 1) * a +
                                (u * u * u - 2 * u * u + u) * duration * values[left * stride + 8 + component] +
                                (-2 * u * u * u + 3 * u * u) * b +
                                (u * u * u - u * u) * duration * values[(left + 1) * stride + component];
        }

        return output;
    }

    /// <summary>Supplies a logical payload extent whose data must never be visited during the early native budget check.</summary>
    /// <typeparam name="T">The logical collection item type.</typeparam>
    private sealed class CountOnlyList<T>(int count) : IReadOnlyList<T>
    {
        public int Count { get; } = count;

        /// <summary>Always throws to detect indexing before the native budget has been admitted.</summary>
        public T this[int index] => throw new InvalidOperationException("Budget admission must precede indexing.");

        /// <summary>Always throws to detect enumeration before the native budget has been admitted.</summary>
        public IEnumerator<T> GetEnumerator()
        {
            throw new InvalidOperationException("Budget admission must precede enumeration.");
        }

        /// <summary>Delegates to the generic enumerator and therefore throws on any enumeration attempt.</summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
