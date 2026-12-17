// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks emitted constant channels, source-only state/fallback retention and explicit B-spline conversion.</summary>
public sealed class ModelGlbChannelStateTests
{
    private static readonly float[] StaticTranslation = [3, 4, 5];
    private static readonly float[] StaticRotation = [0, 0, 2, 2];
    private static readonly int[] TrackOrdinals = [0, 1, 2];
    private static readonly float[] KeyTimes = [0, 1];
    private static readonly Vector3[] KeyValues = [new(1, 2, 3), new(4, 5, 6)];
    private static readonly float[] Fallback = [90, 80, 70];
    private static readonly float[] SplineControls = [0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 0];

    /// <summary>Constants retain duration, rotation semantics and source values while undriven components emit no channel.</summary>
    /// <param name="duration">The authored interval, or no declared interval.</param>
    /// <param name="interpolation">An authored label with no sampling effect on constant or undriven state.</param>
    [Theory]
    [InlineData(null, SceneInterpolation.Linear)]
    [InlineData(0f, SceneInterpolation.Linear)]
    [InlineData(2.5f, SceneInterpolation.Linear)]
    [InlineData(2.5f, SceneInterpolation.BSpline)]
    public async Task ConstantAndNotDrivenStatesSurviveEmittedGlb(float? duration, SceneInterpolation interpolation)
    {
        var noDrive = new SceneTransformTrack(0, SceneTransformProperty.Scale, [], [], interpolation,
            state: SceneAnimationChannelState.NotDriven);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], interpolation,
            state: SceneAnimationChannelState.Constant, staticValue: [3, 4, 5]);
        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [], interpolation,
            state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 2, 2]);
        var source = Fixture(new SceneAnimation("same", [], transformTracks: [noDrive], durationSeconds: 7),
            new SceneAnimation("same", [], transformTracks: [translation, noDrive, rotation],
                durationSeconds: duration));
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.ReasonCode == "animation.bspline-unsupported");
        Assert.Equal(ModelFidelityOutcome.Converted, Assert.Single(plan.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Animation, 1) &&
                   row.FeatureId == "animation/transform-tracks/0/state").Outcome);
        var directory = Directory.CreateTempSubdirectory("multitool-channel-state-").FullName;
        try
        {
            var output = Path.Combine(directory, "states.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            var animation = Assert.Single(graph.LogicalAnimations);
            var node = graph.LogicalNodes[0];
            Assert.Null(animation.FindScaleChannel(node));
            Assert.Equal(source.Nodes[0].LocalTransform, node.LocalMatrix);
            var sampler = animation.FindTranslationChannel(node).GetTranslationSampler();
            Assert.Equal(AnimationInterpolationMode.STEP, sampler.InterpolationMode);
            var keys = sampler.GetLinearKeys().ToArray();
            float[] expectedTimes = duration is > 0 ? [0, duration.Value] : [0];
            Assert.Equal(expectedTimes, keys.Select(key => key.Key));
            Assert.All(keys, key => Assert.Equal(new Vector3(3, 4, 5), key.Value));
            var rotations = animation.FindRotationChannel(node).GetRotationSampler();
            Assert.Equal(AnimationInterpolationMode.STEP, rotations.InterpolationMode);
            Assert.Equal(expectedTimes, rotations.GetLinearKeys().Select(key => key.Key));
            Assert.All(rotations.GetLinearKeys(), key =>
                Assert.True(Math.Abs(Quaternion.Dot(key.Value, Quaternion.Normalize(new Quaternion(0, 0, 2, 2)))) >
                            0.999999f));
            var clips = Metadata(graph);
            Assert.Equal(2, clips.Count);
            Assert.Equal(0, clips[0]!["sourceAnimation"]!.GetValue<int>());
            Assert.Null(clips[0]!["outputAnimation"]);
            Assert.Equal("NotDriven", clips[0]!["transformTracks"]![0]!["state"]!.GetValue<string>());
            Assert.Equal(interpolation.ToString(),
                clips[0]!["transformTracks"]![0]!["interpolation"]!.GetValue<string>());
            Assert.Equal(1, clips[1]!["sourceAnimation"]!.GetValue<int>());
            Assert.Equal(0, clips[1]!["outputAnimation"]!.GetValue<int>());
            var tracks = clips[1]!["transformTracks"]!.AsArray();
            Assert.Equal(TrackOrdinals, tracks.Select(row => row!["sourceTrack"]!.GetValue<int>()));
            Assert.All(tracks, row => Assert.Equal(0, row!["sourceNode"]!.GetValue<int>()));
            Assert.All(tracks,
                row => Assert.Equal(interpolation.ToString(), row!["interpolation"]!.GetValue<string>()));
            Assert.Equal("Constant", tracks[0]!["state"]!.GetValue<string>());
            Assert.Equal("Translation", tracks[0]!["property"]!.GetValue<string>());
            Assert.Equal(StaticTranslation, Values(tracks[0]!));
            Assert.Equal("NotDriven", tracks[1]!["state"]!.GetValue<string>());
            Assert.Null(tracks[1]!["staticValue"]);
            Assert.Equal(StaticRotation, Values(tracks[2]!));
            if (duration is null)
            {
                Assert.Null(clips[1]!["durationSeconds"]);
            }
            else
            {
                Assert.Equal(duration.Value, clips[1]!["durationSeconds"]!.GetValue<float>());
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Empty(translation.Times);
        Assert.Empty(rotation.Values);
        Assert.Null(translation.Spline);
        Assert.Null(noDrive.Spline);
        Assert.Equal(interpolation, translation.Interpolation);
        Assert.Equal(interpolation, noDrive.Interpolation);
        Assert.Equal(StaticRotation, rotation.StaticValue);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Legacy(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A keyed fallback remains source metadata and never replaces emitted keys or their endpoint behavior.</summary>
    [Fact]
    public async Task KeyedFallbackIsMetadataWithoutChangingKeys()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 2, 3, 4, 5, 6],
            staticValue: [90, 80, 70]);
        var source = Fixture(new SceneAnimation("fallback", [], transformTracks: [track], durationSeconds: 1));
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(plan.Fidelity.Rows,
            row => row.FeatureId == "animation/transform-tracks/0/fallback").Outcome);
        var directory = Directory.CreateTempSubdirectory("multitool-keyed-fallback-").FullName;
        try
        {
            var output = Path.Combine(directory, "fallback.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            var sampler = Assert.Single(graph.LogicalAnimations).FindTranslationChannel(graph.LogicalNodes[0])
                .GetTranslationSampler();
            Assert.Equal(AnimationInterpolationMode.LINEAR, sampler.InterpolationMode);
            Assert.Equal(KeyTimes, sampler.GetLinearKeys().Select(key => key.Key));
            Assert.Equal(KeyValues, sampler.GetLinearKeys().Select(key => key.Value));
            var row = Metadata(graph)[0]!["transformTracks"]![0]!;
            Assert.Equal("Keyed", row["state"]!.GetValue<string>());
            Assert.Equal(Fallback, Values(row));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(Fallback, track.StaticValue);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Legacy(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>The model writer converts a cubic source explicitly while the legacy builder still refuses that declaration.</summary>
    [Fact]
    public async Task SourceSplineRequiresExplicitConversion()
    {
        var curve = new SceneBSplineCurve(3, 3, 0, 1, SplineControls);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
            spline: curve);
        var source = Fixture(new SceneAnimation("spline", [], transformTracks: [track]));
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.bspline-converted");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal("animation/transform-tracks/0/spline", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.True(row.Bounds.IsWithinLimit);
        var directory = Directory.CreateTempSubdirectory("multitool-spline-admission-").FullName;
        try
        {
            var output = Path.Combine(directory, "spline.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            var sampler = Assert.Single(graph.LogicalAnimations).FindTranslationChannel(graph.LogicalNodes[0])
                .GetTranslationSampler();
            Assert.Equal(AnimationInterpolationMode.CUBICSPLINE, sampler.InterpolationMode);
            var keys = sampler.GetCubicKeys().ToArray();
            Assert.Equal(2, keys.Length);
            Assert.Equal((0f, Vector3.Zero), (keys[0].Key, keys[0].Value.Value));
            Assert.Equal((1f, new Vector3(8, 0, 0)), (keys[1].Key, keys[1].Value.Value));
            Assert.Equal(Vector3.Zero, keys[0].Value.TangentOut);
            Assert.Equal(new Vector3(24, 0, 0), keys[1].Value.TangentIn);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(Legacy(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
        Assert.Same(curve, track.Spline);
        Assert.Empty(track.Times);
    }

    /// <summary>A keyed B-spline label still requires an actual source curve and cannot acquire fake keys.</summary>
    [Fact]
    public async Task KeyedSplineWithoutCurveIsRejectedAsMalformed()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline);
        var source = Fixture(new SceneAnimation("missing curve", [], transformTracks: [track]));
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            writer.Plan(source, environment, new ModelConvertOptions(), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => SceneGltfBuilder.Build(Legacy(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Returns the new carrier after reading actual encoded GLB JSON.</summary>
    private static JsonArray Metadata(ModelRoot graph)
    {
        return JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
    }

    /// <summary>Reads retained source float components without normalizing them.</summary>
    private static float[] Values(JsonNode row)
    {
        return row["staticValue"]!.AsArray().Select(value => value!.GetValue<float>()).ToArray();
    }

    /// <summary>Plans the fixture through the actual writer's preflight and admission.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates the same source channels under the direct builder's coordinate convention.</summary>
    private static ModelDocument Legacy(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: source.Animations);
    }

    /// <summary>Creates visible geometry with authored base components that undriven channels must retain.</summary>
    private static ModelDocument Fixture(params SceneAnimation[] animations)
    {
        return new ModelDocument("synthetic", "channel states", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("node", new SceneTrs(new Vector3(10, 20, 30), Quaternion.Identity, new Vector3(2, 3, 4)),
                    meshIndex: 0)
            ],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                        new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                        new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
                    ], [0, 1, 2])
                ])
            ],
            animations: animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
