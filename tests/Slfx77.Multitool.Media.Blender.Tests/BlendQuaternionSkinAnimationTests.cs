// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks native quaternion streams and whole-clip admission without requiring a Blender installation.</summary>
public sealed class BlendQuaternionSkinAnimationTests
{
    /// <summary>Step rotations retain the original XYZW key components and unequal time intervals.</summary>
    [Fact]
    public async Task StepQuaternionRetainsExactSourceComponents()
    {
        float[] values = [0, 0, 0, 1, 0, 0, -1, 0, 1, 0, 0, 0];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [.125f, .5f, 2], values,
            SceneInterpolation.Step);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("step", [], transformTracks: [track])]));
        var channel = Assert.Single(package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray());
        Assert.Equal("Rotation", channel.GetProperty("property").GetString());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        Assert.Equal(4, channel.GetProperty("width").GetInt32());
        Assert.Equal(track.Times, Read(package, channel, "times"));
        Assert.Equal(values, Read(package, channel, "values"));
        Assert.Equal(values, track.Values);
    }

    /// <summary>
    ///     Serialized component-linear quaternions approximate the original shortest-arc spherical path throughout each
    ///     segment.
    /// </summary>
    /// <param name="negateLast">Stores the equivalent last quaternion with its opposite sign.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LinearQuaternionSamplesMatchSourceSlerp(bool negateLast)
    {
        var first = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), .35f);
        var middle = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(-2, 1, .5f)), 3.10f);
        var last = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, -3, 2)), -.75f);
        if (negateLast)
        {
            last = Quaternion.Negate(last);
        }

        float[] sourceTimes = [0, .375f, 2];
        float[] sourceValues =
        [
            first.X, first.Y, first.Z, first.W, middle.X, middle.Y, middle.Z, middle.W,
            last.X, last.Y, last.Z, last.W
        ];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, sourceTimes, sourceValues,
            sourcePolicy: new SceneAnimationTrackSourcePolicy(11, SceneValueProvenance.Authored,
                "unchanged quaternion source"));
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("slerp", [], transformTracks: [track])]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal("Linear", channel.GetProperty("interpolation").GetString());
        var times = Read(package, channel, "times");
        var values = Read(package, channel, "values");
        Assert.Equal(times.Length * 4, values.Length);
        Assert.Equal(0, times[0]);
        Assert.Equal(2, times[^1]);
        for (var index = 1; index < times.Length; index++)
        {
            Assert.True(times[index] > times[index - 1]);
        }

        for (var index = 0; index <= 512; index++)
        {
            var time = index / 256f;
            var expected = time <= .375f
                ? Quaternion.Slerp(first, middle, time / .375f)
                : Quaternion.Slerp(middle, last, (time - .375f) / 1.625f);
            Assert.InRange(AngleDegrees(expected, SampleLinear(times, values, time)), 0, .10001);
        }

        var metadata = Assert.Single(clip.GetProperty("metadata").GetProperty("channels").EnumerateArray());
        Assert.Equal("Linear", metadata.GetProperty("interpolation").GetString());
        Assert.Equal(11, metadata.GetProperty("sourcePolicy").GetProperty("priority").GetInt32());
        Assert.Equal("unchanged quaternion source",
            metadata.GetProperty("sourcePolicy").GetProperty("evidence").GetString());
        Assert.Equal(sourceTimes, track.Times);
        Assert.Equal(sourceValues, track.Values);
    }

    /// <summary>
    ///     A constant quaternion emits one normalized held XYZW orientation while retaining its duration and unchanged
    ///     source value.
    /// </summary>
    [Fact]
    public async Task ConstantQuaternionRetainsValueAndDuration()
    {
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.25f);
        float[] value = [rotation.X, rotation.Y, rotation.Z, rotation.W];
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: value);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree,
            Document([new SceneAnimation("constant", [], transformTracks: [track], durationSeconds: 3)]));
        var clip = package.Root.GetProperty("animations")[0];
        var channel = Assert.Single(clip.GetProperty("channels").EnumerateArray());
        Assert.Equal(3, clip.GetProperty("durationSeconds").GetSingle());
        Assert.Equal("Step", channel.GetProperty("interpolation").GetString());
        Assert.Equal([0f], Read(package, channel, "times"));
        var output = Read(package, channel, "values");
        Assert.Equal(4, output.Length);
        Assert.InRange(AngleDegrees(rotation, new Quaternion(output[0], output[1], output[2], output[3])), 0, .001);
        Assert.Equal(value, track.StaticValue);
        Assert.Equal("Constant",
            clip.GetProperty("metadata").GetProperty("channels")[0].GetProperty("state").GetString());
        Assert.Empty(track.Values);
    }

    /// <summary>Quaternion, translation and morph channels are emitted together with their original source-domain identities.</summary>
    [Fact]
    public async Task MixedQuaternionClipRetainsEveryImplementedChannel()
    {
        var clip = new SceneAnimation("mixed", [new SceneMorphTrack(0, 1, [0, 1], [.25f, .75f])],
            transformTracks: [Translation(), Rotation(SceneInterpolation.Linear)]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, Document([clip]));
        var channels = package.Root.GetProperty("animations")[0].GetProperty("channels").EnumerateArray().ToArray();
        Assert.Equal(3, channels.Length);
        Assert.Equal(["Translation", "Rotation", "MorphWeights"],
            channels.Select(channel => channel.GetProperty("property").GetString()));
        Assert.Equal([0, 1, 0], channels.Select(channel => channel.GetProperty("sourceTrack").GetInt32()));
        Assert.Equal(["transform-tracks", "transform-tracks", "morph-tracks"],
            channels.Select(channel => channel.GetProperty("sourceDomain").GetString()));
        Assert.All(channels, channel => Assert.Equal(0, channel.GetProperty("node").GetInt32()));
    }

    /// <summary>A rotation clock without an authored duration plays over its own Clamp window, beside the ordinary clip.</summary>
    [Fact]
    public async Task RotationClockWithoutDurationPlaysOverItsWindow()
    {
        var clocked = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 1, 0, 0, 1, 0], clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var source = Document([
            new SceneAnimation("same", [], transformTracks: [Translation(), clocked]),
            new SceneAnimation("same", [], transformTracks: [Rotation(SceneInterpolation.Step)])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(1, clips[0].GetProperty("durationSeconds").GetSingle());
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "playback-window"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationClockWindow);
        Assert.Same(clocked, source.Animations[0].TransformTracks[1]);
    }

    /// <summary>
    ///     A controller clock whose window exceeds Float32 time omits its complete legacy clip while keeping subsequent
    ///     supported clip indices.
    /// </summary>
    [Fact]
    public async Task UnrepresentableRotationClockDropsWholeLegacyClip()
    {
        var clocked = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 1, 0, 0, 1, 0], clock: BlendClockAnimationTests.UnrepresentableClock());
        var source = Document([
            new SceneAnimation("same", [], transformTracks: [Translation(), clocked]),
            new SceneAnimation("same", [], transformTracks: [Rotation(SceneInterpolation.Step)])
        ]);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(1, clip.GetProperty("sourceIndex").GetInt32());
        Assert.DoesNotContain(package.Names, name => name.Contains("animation_0000_", StringComparison.Ordinal));
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.All(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()),
            row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
        Assert.Same(clocked, source.Animations[0].TransformTracks[1]);
    }

    /// <summary>
    ///     An Xbox 360 estimate Squad track, which used to be a hard refusal, now packages beside a clip of supported ordinary
    ///     quaternion channels, as the PC Float32 policy does, with both clips in the archive. Control: an Xbox 360 Squad
    ///     track the certificate cannot admit (a quarter turn over one Float32 step) still refuses before any output.
    /// </summary>
    [Fact]
    public async Task EstimateSquadPackagesBesideOrdinaryQuaternionClips()
    {
        float[] values = [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1];
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        float[] turn =
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            quarter.X, quarter.Y, quarter.Z, quarter.W, quarter.X, quarter.Y, quarter.Z, quarter.W, quarter.X,
            quarter.Y, quarter.Z, quarter.W
        ];

        // <summary>Combines an ordinary quaternion clip with a translation and Squad clip using the supplied source policy and controls.</summary>
        // <param name="policy">Source Squad evaluation policy.</param>
        // <param name="times">Key times for the Squad track.</param>
        // <param name="triples">Packed Squad quaternion triples for those keys.</param>
        ModelDocument Source(SceneGamebryoSquadPolicy policy, float[] times, float[] triples)
        {
            return Document([
                new SceneAnimation("supported", [], transformTracks: [Rotation(SceneInterpolation.Linear)]),
                new SceneAnimation("squad", [], transformTracks:
                [
                    Translation(), new SceneTransformTrack(0, SceneTransformProperty.Rotation,
                        times, triples, SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: policy)
                ])
            ]);
        }

        var token = TestContext.Current.CancellationToken;
        var pc = new BlenderPackageRequest(Source(SceneGamebryoSquadPolicy.PcFloat32, [0, 1], values),
            BlendTestDocuments.Options(),
            new ModelFidelityReport([], token), []);
        _ = BlenderPackageWriter.BuildManifest(pc, token);
        using var tree = new BlendTestTree();
        using var package =
            await BlendTestPackage.WriteAsync(tree, Source(SceneGamebryoSquadPolicy.Xbox360Estimate, [0, 1], values));
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        // Control: the certificate, not the policy, decides; a quarter turn over one Float32 step refuses before output.
        var refused = new BlenderPackageRequest(
            Source(SceneGamebryoSquadPolicy.Xbox360Estimate, [1, MathF.BitIncrement(1)], turn),
            BlendTestDocuments.Options(), new ModelFidelityReport([], token), []);
        var path = Path.Combine(tree.OutputDirectory, "refused-squad.zip");
        var error = Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(refused, token));
        Assert.Contains("Squad", error.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlenderPackageWriter.WriteAsync(refused, path, cancellationToken: token));
        Assert.False(File.Exists(path));
    }

    /// <summary>
    ///     Exact skin bindings carry complete ordinary quaternion and morph clips instead of falling back to a static
    ///     package.
    /// </summary>
    /// <param name="mode">The explicitly supported source bind interpretation.</param>
    [Theory]
    [InlineData(SceneSkinBindMode.InverseBind)]
    [InlineData(SceneSkinBindMode.JointLocalIdentity)]
    public async Task ExactSkinAnimationsAreAdmitted(SceneSkinBindMode mode)
    {
        var source = SkinDocument(mode);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(4, clips[0].GetProperty("channels").GetArrayLength());
        Assert.Equal(4, clips[1].GetProperty("channels").GetArrayLength());
        Assert.Equal(mode, source.Skins[0].BindMode);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>A driven joint scale is retained with both complete clips by the native affine binding path.</summary>
    [Fact]
    public async Task AnimatedJointScaleRetainsWholeClip()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, SkinDocument(SceneSkinBindMode.InverseBind, true));
        var clips = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], clips.Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Contains(clips[0].GetProperty("channels").EnumerateArray(),
            channel => channel.GetProperty("property").GetString() == "Scale");
    }

    /// <summary>Explicit point identities retain native skin animation when their deformation correspondence agrees.</summary>
    [Fact]
    public async Task PointIndexedSkinRetainsNativeAnimationClips()
    {
        var source = SkinDocument(SceneSkinBindMode.InverseBind, pointIndices: true);
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var clips = package.Root.GetProperty("animations");
        Assert.Equal([0, 1], clips.EnumerateArray().Select(clip => clip.GetProperty("sourceIndex").GetInt32()));
        Assert.Contains(package.Names, name => name.StartsWith("streams/animation_", StringComparison.Ordinal));
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.Target.Kind == SceneElementKind.Animation && row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>
    ///     Conflicting rotation modes across clips cannot silently reinterpret an object's persistent Blender rotation
    ///     mode.
    /// </summary>
    [Fact]
    public async Task EulerAndQuaternionOnTheSameOwnerRefuseBeforeOutput()
    {
        var axis = new SceneCurve(1, [0, 1], [0, .5f]);
        var source = Document([
            new SceneAnimation("quaternion", [], transformTracks: [Rotation(SceneInterpolation.Linear)]),
            new SceneAnimation("Euler", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, axis, axis, axis)])
        ]);
        using var tree = new BlendTestTree();
        var request = new BlenderPackageRequest(source, BlendTestDocuments.Options(),
            new ModelFidelityReport([], TestContext.Current.CancellationToken), []);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageWriter.WriteAsync(request,
            Path.Combine(tree.OutputDirectory, "rotation-modes.zip"),
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tree.OutputDirectory));
    }

    /// <summary>
    ///     Creates exact two-joint bindings, varying blended weights and duplicate skinned placements with independent
    ///     morph rest values.
    /// </summary>
    /// <param name="mode">The explicit inverse-bind or joint-local source interpretation.</param>
    /// <param name="driveScale">Adds a scale driver to the first clip for affine binding coverage.</param>
    /// <param name="pointIndices">Adds explicit point topology requiring separate animated influence-welding qualification.</param>
    /// <param name="weights">Optional replacement for the six two-lane source weights, which otherwise sum exactly to one.</param>
    /// <returns>A source fixture shared with the saved-file deformation integration test.</returns>
    internal static ModelDocument SkinDocument(SceneSkinBindMode mode, bool driveScale = false,
        bool pointIndices = false,
        float[]? weights = null)
    {
        var rootRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 2.4f);
        var childRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.8f);
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, .625f, 2],
            [0, 0, 0, 1, rootRotation.X, rootRotation.Y, rootRotation.Z, rootRotation.W, 0, 0, 0, -1]);
        var translation = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, .75f, 2],
            [0, 1, 0, .5f, 1.5f, .25f, -.25f, .75f, -.5f]);
        var transforms = new List<SceneTransformTrack> { rotation, translation };
        if (driveScale)
        {
            transforms.Add(new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 2], [1, 1, 1, 1.5f, 1, .75f]));
        }

        SceneAnimation[] clips =
        [
            new("same",
                [
                    new SceneMorphTrack(2, 1, [0, 1, 2], [.2f, .7f, .3f]),
                    new SceneMorphTrack(3, 1, [0, .5f, 2], [.65f, .1f, .5f])
                ],
                transformTracks: transforms, durationSeconds: 2),
            new("same", [new SceneMorphTrack(2, 1, [0, 2], [.8f, .4f]), new SceneMorphTrack(3, 1, [0, 2], [.15f, .9f])],
                transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
                        state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 0, 1]),
                    new SceneTransformTrack(1, SceneTransformProperty.Rotation, [0, .5f, 2],
                        [0, 0, 0, 1, childRotation.X, childRotation.Y, childRotation.Z, childRotation.W, 0, 0, 0, 1],
                        SceneInterpolation.Step)
                ], durationSeconds: 2)
        ];
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
                skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1],
                    weights ?? [.75f, .25f, .25f, .75f, .5f, .5f]),
                morphTargets:
                [
                    new SceneMorphTarget("shape",
                        [new Vector3(.2f, 0, 0), new Vector3(.5f, 0, .2f), new Vector3(0, -.3f, .2f)])
                ])
            { PointIndices = pointIndices ? new ScenePointIndices(3, [0, 1, 2]) : null };
        var skin = new SceneSkin("skin", [0, 1], mode == SceneSkinBindMode.InverseBind
            ? [Matrix4x4.Identity, Matrix4x4.CreateTranslation(0, -1, 0)]
            : [], 0) { BindMode = mode };
        return new ModelDocument("fixture", "native skin animations", [new SceneDefinition("scene", [0, 2, 3])],
            [
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]),
                new SceneNode("same", new SceneTrs(Vector3.UnitY, Quaternion.Identity, Vector3.One)),
                new SceneNode("same", new SceneTrs(new Vector3(5, 6, 7), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0, skinIndex: 0, morphWeights: [.2f]),
                new SceneNode("same", new SceneTrs(new Vector3(-7, -6, -5), Quaternion.Identity, new Vector3(4, 3, 2)),
                    meshIndex: 0, skinIndex: 0, morphWeights: [.65f])
            ],
            [new SceneMesh("shared", [primitive], morphWeights: [.4f])], animations: clips, skins: [skin],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>Creates an authored rigid TRS placement and one morph target for native quaternion tests.</summary>
    private static ModelDocument Document(SceneAnimation[] clips)
    {
        var primitive = new ScenePrimitive("triangle", BlendTestDocuments.Triangle(), [0, 1, 2],
            morphTargets: [new SceneMorphTarget("shape", [Vector3.UnitX, Vector3.Zero, Vector3.Zero])]);
        return BlendTestDocuments.Single(primitive, animations: clips,
            nodes:
            [
                new SceneNode("node",
                    new SceneTrs(new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitX, .25f),
                        new Vector3(2, 3, 4)), meshIndex: 0)
            ],
            units: new SceneUnits(1, SceneValueProvenance.Authored), basis: BlendTestScenes.YUp);
    }

    /// <summary>Creates an ordinary translation distinct from the quaternion component.</summary>
    private static SceneTransformTrack Translation()
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3]);
    }

    /// <summary>Creates unit quaternion values or valid cubic triples under the requested source interpolation.</summary>
    private static SceneTransformTrack Rotation(SceneInterpolation interpolation)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
            interpolation == SceneInterpolation.CubicSpline
                ? [0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0]
                : [0, 0, 0, 1, 0, 0, 1, 0], interpolation);
    }

    /// <summary>Reads a manifest-addressed Float32 channel stream independently from conversion code.</summary>
    private static float[] Read(BlendTestPackage package, JsonElement channel, string property)
    {
        return package.Floats(channel.GetProperty(property).GetProperty("path").GetString()!);
    }

    /// <summary>Evaluates the destination's normalized component-linear representation without using the quaternion lowerer.</summary>
    private static Quaternion SampleLinear(float[] times, float[] values, float time)
    {
        var index = 0;
        while (index + 1 < times.Length && times[index + 1] <= time)
        {
            index++;
        }

        var a = new Quaternion(values[index * 4], values[index * 4 + 1], values[index * 4 + 2], values[index * 4 + 3]);
        if (index + 1 == times.Length || time <= times[index])
        {
            return Quaternion.Normalize(a);
        }

        var b = new Quaternion(values[(index + 1) * 4], values[(index + 1) * 4 + 1], values[(index + 1) * 4 + 2],
            values[(index + 1) * 4 + 3]);
        var u = (time - times[index]) / (times[index + 1] - times[index]);
        return Quaternion.Normalize(a * (1 - u) + b * u);
    }

    /// <summary>Measures shortest orientation distance in degrees using double normalization to avoid Float32 acos noise.</summary>
    private static double AngleDegrees(Quaternion a, Quaternion b)
    {
        var dot = (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z + (double)a.W * b.W;
        var aa = (double)a.X * a.X + (double)a.Y * a.Y + (double)a.Z * a.Z + (double)a.W * a.W;
        var bb = (double)b.X * b.X + (double)b.Y * b.Y + (double)b.Z * b.Z + (double)b.W * b.W;
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(aa * bb), 0, 1)) * 180 / Math.PI;
    }
}
