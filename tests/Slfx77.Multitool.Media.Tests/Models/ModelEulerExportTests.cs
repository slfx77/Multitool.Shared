// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks independently keyed Euler rotations through actual GLB publication and independent quaternion playback.</summary>
public sealed class ModelEulerExportTests
{
    private const double MaximumDegrees = .1;

    /// <summary>Unequal continuous axis grids retain the Hamilton qZ*qY*qX order and their source polynomial domains.</summary>
    [Fact]
    public async Task IndependentAxesPreserveCompositionAndTheirKeyGrids()
    {
        var x = new SceneCurve(1, [0, 1, 3], [-.25f, .75f, .25f]);
        var y = new SceneCurve(1, [0, 2, 3], [0, .125f, .25f, .125f, .625f, -.125f, -.125f, .25f, 0],
            SceneInterpolation.CubicSpline);
        var track = new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, y, Held(.375f));
        var source = Document([new SceneAnimation("independent axes", [], eulerRotationTracks: [track])]);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows,
            value => value.FeatureId == "animation/euler-rotation-tracks/0/rotation");
        Assert.Equal("animation.euler-rotation-converted", row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("degrees", row.Bounds!.Unit);
        Assert.Equal(MaximumDegrees, row.Bounds.MaximumError);
        Assert.True(row.Bounds.IsWithinLimit);
        var graph = await Export(source);
        var sampler = RotationSampler(graph, 0, 0);
        for (var index = 0; index <= 192; index++)
        {
            var time = index / 64f;
            var xValue = time <= 1 ? -.25 + time : .75 - .25 * (time - 1);
            var yValue = time <= 2
                ? Hermite(.125, .625, .5, .25, time / 2d)
                : Hermite(.625, .25, -.125, -.125, time - 2d);
            AssertRotation(graph, sampler, time, Euler(xValue, yValue, .375));
        }

        Assert.Equal([0f, 1, 3], x.Times);
        Assert.Equal([0f, 2, 3], y.Times);
        Assert.Equal(SceneInterpolation.CubicSpline, y.Interpolation);
        Assert.Same(track, source.Animations[0].EulerRotationTracks[0]);
    }

    /// <summary>Multiple complete turns cannot collapse to the endpoint quaternion's short arc.</summary>
    /// <param name="turns">The number of complete authored rotations.</param>
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task WindingBeyondOneTurnPreservesIntermediateOrientations(int turns)
    {
        var end = turns * 2 * MathF.PI;
        var track = new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Held(0), Held(0),
            new SceneCurve(1, [0, 2], [0, end]));
        var source = Document([new SceneAnimation("winding", [], eulerRotationTracks: [track])]);
        var graph = await Export(source);
        var sampler = RotationSampler(graph, 0, 0);
        Assert.True(Times(graph, sampler).Length > 2);
        for (var index = 0; index <= 1024; index++)
        {
            var time = index / 512f;
            AssertRotation(graph, sampler, time, Euler(0, 0, end * (double)time / 2));
        }

        Assert.Equal(end, track.Z.Values[1]);
    }

    /// <summary>
    ///     Euler rotation replaces only the authored local rotation while translation and nonuniform scale remain
    ///     unchanged.
    /// </summary>
    [Fact]
    public async Task NonidentityRestTrsKeepsTranslationAndScale()
    {
        var rest = new SceneTrs(new Vector3(4, -3, 2), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1),
            new Vector3(2, 3, 4));
        var source = Document([
            new SceneAnimation("replace rotation", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, new SceneCurve(1, [0, 2], [0, .75f]), Held(.25f),
                    Held(-.5f))
            ])
        ], rest);
        var graph = await Export(source);
        var node = JsonNode.Parse(graph.GetJsonPreview())!["nodes"]![0]!;
        Assert.Equal([4f, -3, 2], node["translation"]!.AsArray().Select(value => value!.GetValue<float>()));
        Assert.Equal([2f, 3, 4], node["scale"]!.AsArray().Select(value => value!.GetValue<float>()));
        var sampler = RotationSampler(graph, 0, 0);
        for (var index = 0; index <= 64; index++)
        {
            AssertRotation(graph, sampler, index / 32f, Euler(.75 * index / 64, .25, -.5));
        }

        Assert.Equal(rest, source.Nodes[0].LocalTrs);
    }

    /// <summary>Signed source times and a reversed controller compose after the clip clock without changing source keys.</summary>
    /// <param name="reverseClip">Whether the clip traverses its interval forward and backward.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignedKeysAndNestedClocksRetainPlayback(bool reverseClip)
    {
        var controller = new SceneAnimationClock(-1, 1, -1, 1, SceneAnimationCycle.Clamp);
        var clipClock = new SceneAnimationClock(1, 0, 0, 2,
            reverseClip ? SceneAnimationCycle.Reverse : SceneAnimationCycle.Clamp);
        var x = new SceneCurve(1, [-1, 0, 1], [-.5f, .25f, .75f]);
        var y = new SceneCurve(1, [-1, -.25f, 1], [.5f, -.25f, .25f]);
        var track = new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, y, Held(.125f), controller);
        var source = Document([
            new SceneAnimation("signed clocks", [], clock: clipClock, eulerRotationTracks: [track])
        ]);
        var graph = await Export(source);
        var sampler = RotationSampler(graph, 0, 0);
        var duration = reverseClip ? 4 : 2;
        Assert.Equal(duration, graph.LogicalAnimations[0].Duration);
        ComparePose(source, graph, sampler, 0, 0, duration);
        Assert.Equal([-1f, 0, 1], x.Times);
        Assert.Equal([-1f, -.25f, 1], y.Times);
        Assert.Same(controller, track.Clock);
        Assert.Same(clipClock, source.Animations[0].Clock);
    }

    /// <summary>Source cubic and spline axes retain their distinct interpolation under one derived quaternion sampler.</summary>
    /// <param name="interpolation">The source numeric policy used for the changing X axis.</param>
    [Theory]
    [InlineData(SceneInterpolation.Hermite)]
    [InlineData(SceneInterpolation.Tbc)]
    [InlineData(SceneInterpolation.BSpline)]
    public async Task SourceCurvePoliciesPreservePose(SceneInterpolation interpolation)
    {
        var x = interpolation switch
        {
            SceneInterpolation.Hermite => new SceneCurve(1, [0, 1, 3],
                [0, -.25f, .5f, .25f, .75f, -.25f, -.5f, .25f, 0], interpolation),
            SceneInterpolation.Tbc => new SceneCurve(1, [0, 1, 3], [-.25f, .75f, .25f], interpolation,
                tbcParameters:
                [
                    new SceneTbcParameters(.1f, .2f, -.1f), new SceneTbcParameters(-.2f, .1f, .25f),
                    new SceneTbcParameters(0, 0, 0)
                ], tbcEndpoints: new SceneTbcEndpointTangents([.5f], [-.5f])),
            _ => new SceneCurve(1, [], [], interpolation,
                spline: new SceneBSplineCurve(3, 1, 0, 3, [-.25f, .5f, .75f, -.5f, .25f, .5f]))
        };
        var source = Document([
            new SceneAnimation("source interpolation", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x,
                    new SceneCurve(1, [0, 1.5f, 3], [.25f, -.5f, .5f]), Held(.125f))
            ])
        ]);
        var original = x.Values.ToArray();
        var graph = await Export(source);
        ComparePose(source, graph, RotationSampler(graph, 0, 0), 0, 0, 3);
        Assert.Equal(interpolation, x.Interpolation);
        Assert.Equal(original, x.Values);
    }

    /// <summary>Pure STEP axes retain every unequal-grid boundary and never interpolate across an instantaneous turn.</summary>
    [Fact]
    public async Task StepAxesPreserveExactJumps()
    {
        var x = new SceneCurve(1, [0, 1, 3], [0, .75f, -.25f], SceneInterpolation.Step);
        var y = new SceneCurve(1, [0, 2, 3], [.25f, -.5f, .5f], SceneInterpolation.Step);
        var source = Document([
            new SceneAnimation("steps", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, y, Held(.125f))])
        ]);
        var graph = await Export(source);
        var sampler = RotationSampler(graph, 0, 0);
        Assert.Equal("STEP", sampler["interpolation"]!.GetValue<string>());
        Assert.Equal([0f, 1, 2, 3], Times(graph, sampler));
        foreach (var time in new[] { 0, .5f, MathF.BitDecrement(1), 1, 1.5f, MathF.BitDecrement(2), 2, 2.5f, 3 })
        {
            AssertRotation(graph, sampler, time, Euler(time < 1 ? 0 : time < 3 ? .75 : -.25,
                time < 2 ? .25 : time < 3 ? -.5 : .5, .125));
        }
    }

    /// <summary>Constant Euler axes hold through an explicit duration while the original curves retain no invented keys.</summary>
    [Fact]
    public async Task ConstantAxesRetainAuthoredDuration()
    {
        var x = Held(.25f);
        var y = Held(-.5f);
        var z = Held(.75f);
        var source = Document([
            new SceneAnimation("constant", [], durationSeconds: 4,
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, y, z)])
        ]);
        var graph = await Export(source);
        var sampler = RotationSampler(graph, 0, 0);
        Assert.Equal(4, graph.LogicalAnimations[0].Duration);
        Assert.Equal([0f, 4], Times(graph, sampler));
        foreach (var time in new[] { 0, .5f, 2, 4 })
        {
            AssertRotation(graph, sampler, time, Euler(.25, -.5, .75));
        }

        Assert.Empty(x.Times);
        Assert.Empty(y.Values);
        Assert.Equal([.75f], z.StaticValue);
    }

    /// <summary>
    ///     Original node and clip identities survive duplicate labels, a metadata-only prefix and coordinate-parent
    ///     insertion.
    /// </summary>
    [Fact]
    public async Task MetadataRetainsOriginalTrackAndAxisDeclarations()
    {
        var policy =
            new SceneAnimationTrackSourcePolicy(-4, SceneValueProvenance.Authored, "original Euler controller");
        var clock = new SceneAnimationClock(1, 0, 0, 2, SceneAnimationCycle.Clamp);
        var track = new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz,
            new SceneCurve(1, [0, 2], [0, .5f], staticValue: [9]), Held(.25f),
            new SceneCurve(1, [], [], SceneInterpolation.BSpline,
                spline: new SceneBSplineCurve(3, 1, 0, 2, [0f, .25f, .5f, .75f])), clock, policy);
        var source = Document([
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "metadata only")]),
            new SceneAnimation("same", [], eulerRotationTracks: [track])
        ]);
        var graph = await Export(source);
        Assert.Single(graph.LogicalAnimations);
        Assert.Equal("same", graph.LogicalNodes[0].Name);
        Assert.Equal("same", graph.LogicalNodes[1].Name);
        Assert.True(graph.LogicalNodes.Count > source.Nodes.Count);
        ComparePose(source, graph, RotationSampler(graph, 0, 1), 1, 1, 2);
        var clips =
            JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
        Assert.Null(clips[0]!["outputAnimation"]);
        Assert.Equal(1, clips[1]!["sourceAnimation"]!.GetValue<int>());
        Assert.Equal(0, clips[1]!["outputAnimation"]!.GetValue<int>());
        var row = Assert.Single(clips[1]!["eulerRotationTracks"]!.AsArray())!;
        Assert.Equal(0, row["sourceTrack"]!.GetValue<int>());
        Assert.Equal(1, row["sourceNode"]!.GetValue<int>());
        Assert.Equal("Xyz", row["order"]!.GetValue<string>());
        Assert.Equal("Linear", row["x"]!["interpolation"]!.GetValue<string>());
        Assert.Equal(9, row["x"]!["staticValue"]![0]!.GetValue<float>());
        Assert.Equal("Constant", row["y"]!["state"]!.GetValue<string>());
        Assert.Equal(.25f, row["y"]!["staticValue"]![0]!.GetValue<float>());
        Assert.Equal("BSpline", row["z"]!["interpolation"]!.GetValue<string>());
        Assert.Equal(3, row["z"]!["spline"]!["degree"]!.GetValue<int>());
        Assert.Equal("Clamp", row["clock"]!["cycle"]!.GetValue<string>());
        Assert.Equal(-4, row["sourcePolicy"]!["priority"]!.GetValue<int>());
        Assert.Equal(policy.Evidence, row["sourcePolicy"]!["evidence"]!.GetValue<string>());
        Assert.Same(track, source.Animations[1].EulerRotationTracks[0]);
    }

    /// <summary>
    ///     Euler policy evidence with an unpaired surrogate is refused during planning instead of being silently replaced
    ///     in JSON.
    /// </summary>
    [Fact]
    public async Task InvalidPolicyUnicodeIsExplicitInAdmission()
    {
        const string evidence = "controller\uD800";
        var source = Document([
            new SceneAnimation("invalid policy", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Held(.25f), Held(0), Held(0),
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(1, SceneValueProvenance.Authored, evidence))
            ])
        ]);
        var plan = await Plan(new ModelGlbWriter(), source);
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows,
            value => value.FeatureId == "animation/euler-rotation-tracks/0/source-policy");
        Assert.Equal("animation.text-unsupported", row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(evidence, source.Animations[0].EulerRotationTracks[0].SourcePolicy!.Evidence);
    }

    /// <summary>
    ///     An oversized Euler descriptor is rejected before replacing existing graph metadata or truncating the original
    ///     evidence.
    /// </summary>
    [Fact]
    public void OversizedEulerMetadataLeavesExistingCarrierUntouched()
    {
        var evidence = new string('x', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1);
        var source = Document([
            new SceneAnimation("large policy", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, Held(.25f), Held(0), Held(0),
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(1, SceneValueProvenance.Authored, evidence))
            ])
        ]);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["sentinel"] = "retained" };
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCarriers.Apply(graph, source, [], TestContext.Current.CancellationToken));
        Assert.Equal("retained", graph.Extras!["sentinel"]!.GetValue<string>());
        Assert.Same(evidence, source.Animations[0].EulerRotationTracks[0].SourcePolicy!.Evidence);
    }

    /// <summary>
    ///     Euler, ordinary rotation, translation, morph and material channels coexist without merging duplicate-named
    ///     placements.
    /// </summary>
    [Fact]
    public async Task EulerCoexistsWithOrdinaryMorphAndPropertyChannels()
    {
        var end = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .75f);
        var clip = new SceneAnimation("mixed", [new SceneMorphTrack(1, 1, [0, 2], [-.25f, .75f])],
            transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, 2, 0, 0]),
                new SceneTransformTrack(1, SceneTransformProperty.Rotation, [0, 2],
                    [0, 0, 0, 1, end.X, end.Y, end.Z, end.W])
            ],
            eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, new SceneCurve(1, [0, 2], [0, .5f]), Held(.25f),
                    Held(-.125f))
            ],
            propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
                    new SceneCurve(1, [0, 2], [.25f, .75f]))
            ]);
        var source = Document([clip]);
        var graph = await Export(source);
        var animation = Assert.Single(graph.LogicalAnimations);
        Assert.Equal(5, animation.Channels.Count);
        AssertRotation(graph, RotationSampler(graph, 0, 0), 1, Euler(.25, .25, -.125));
        AssertRotation(graph, RotationSampler(graph, 0, 1), 1, Euler(0, .375, 0));
        Assert.Equal(Vector3.UnitX,
            animation.FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler().CreateCurveSampler()
                .GetPoint(1));
        Assert.Equal(.25f,
            animation.FindMorphChannel(graph.LogicalNodes[1]).GetMorphSampler().CreateCurveSampler().GetPoint(1)[0]);
        var channels = JsonNode.Parse(graph.GetJsonPreview())!["animations"]![0]!["channels"]!.AsArray();
        Assert.Contains(channels, value =>
            value!["target"]!["extensions"]?["KHR_animation_pointer"]?["pointer"]?.GetValue<string>() ==
            "/materials/0/pbrMetallicRoughness/baseColorFactor");
        Assert.Equal(1, source.Animations[0].TransformTracks[1].NodeIndex);
    }

    /// <summary>Mixed discontinuous and continuous axes cannot be silently forced into one incompatible quaternion sampler.</summary>
    [Fact]
    public async Task MixedStepAndContinuousAxesRefuseBeforePublication()
    {
        var source = Document([
            new SceneAnimation("mixed axis policies", [], eulerRotationTracks:
            [
                new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz,
                    new SceneCurve(1, [0, 1, 2], [0, .5f, -.25f], SceneInterpolation.Step),
                    new SceneCurve(1, [0, 2], [0, .75f]), Held(0))
            ])
        ]);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.False(plan.IsSupported);
        Assert.Contains(plan.Fidelity.Rows, row => row.FeatureId == "animation/euler-rotation-tracks/0/rotation" &&
                                                   row.ReasonCode == "animation.euler-rotation-unrepresentable");
        var directory = Directory.CreateTempSubdirectory("multitool-euler-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "refused.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Cancellation cannot publish a partially lowered Euler clip or mutate borrowed axis buffers.</summary>
    [Fact]
    public async Task CancellationPreservesSourceAndPublishesNoFile()
    {
        var x = new SceneCurve(1, [0, 2], [0, 1]);
        var source = Document([
            new SceneAnimation("cancel", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, x, Held(.25f), Held(0))])
        ]);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        Assert.Throws<OperationCanceledException>(() =>
            writer.Plan(source, environment, new ModelConvertOptions(), cancellation.Token));
        var directory = Directory.CreateTempSubdirectory("multitool-euler-cancel-").FullName;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                writer.WriteAsync(new ModelWriteRequest(plan, Path.Combine(directory, "cancel.glb")),
                    cancellation.Token));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal([0f, 2], x.Times);
        Assert.Equal([0f, 1], x.Values);
    }

    /// <summary>Creates a constant scalar axis without synthetic source keys.</summary>
    private static SceneCurve Held(float value)
    {
        return new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [value]);
    }

    /// <summary>Builds two duplicate-named placements with complete morph domains and one independently addressable material.</summary>
    private static ModelDocument Document(SceneAnimation[] animations, SceneTrs? rest = null)
    {
        var primitive = new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            morphTargets: [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.Zero, Vector3.Zero])]);
        return new ModelDocument("fixture", "Euler export", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", rest ?? new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One),
                    meshIndex: 0),
                new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
            ],
            [new SceneMesh("same", [primitive], morphWeights: [0])],
            [new SceneMaterial("same", Vector4.One, alphaMode: SceneAlphaMode.Blend)],
            animations: animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Uses the production writer's normal preflight and source-bound planning path.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Writes and reloads one actual GLB while removing only its uniquely owned temporary output directory.</summary>
    private static async Task<ModelRoot> Export(ModelDocument source)
    {
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-euler-export-").FullName;
        try
        {
            var path = Path.Combine(directory, "euler.glb");
            Assert.Equal(ModelItemOutcome.Converted,
                (await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken))
                .Outcome);
            return ModelRoot.Load(path);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Finds an exact serialized node rotation channel without looking up duplicate display names.</summary>
    private static JsonNode RotationSampler(ModelRoot graph, int animation, int node)
    {
        var clip = JsonNode.Parse(graph.GetJsonPreview())!["animations"]![animation]!;
        var channel = Assert.Single(clip["channels"]!.AsArray(), value =>
            value!["target"]!["path"]?.GetValue<string>() == "rotation" &&
            value["target"]!["node"]?.GetValue<int>() == node)!;
        return clip["samplers"]![channel["sampler"]!.GetValue<int>()]!;
    }

    /// <summary>Reads key times directly from the reloaded GLB binary accessor.</summary>
    private static float[] Times(ModelRoot graph, JsonNode sampler)
    {
        return graph.LogicalAccessors[sampler["input"]!.GetValue<int>()].AsScalarArray().ToArray();
    }

    /// <summary>Checks the sampled orientation against a double-precision reference using sign-independent angular distance.</summary>
    private static void AssertRotation(ModelRoot graph, JsonNode sampler, float time, double[] expected)
    {
        var actual = Sample(graph, sampler, time);
        var dot = Math.Abs(Enumerable.Range(0, 4).Sum(index => actual[index] * expected[index]));
        var degrees = 2 * Math.Acos(Math.Clamp(dot, 0, 1)) * 180 / Math.PI;
        Assert.True(degrees <= MaximumDegrees + .00001,
            $"At {time}: orientation error {degrees:R} degrees exceeds {MaximumDegrees}.");
    }

    /// <summary>Evaluates STEP or shortest-arc SLERP from serialized accessor values without using exporter curve helpers.</summary>
    private static double[] Sample(ModelRoot graph, JsonNode sampler, float time)
    {
        var times = Times(graph, sampler);
        var values = graph.LogicalAccessors[sampler["output"]!.GetValue<int>()].AsVector4Array();
        var mode = sampler["interpolation"]?.GetValue<string>() ?? "LINEAR";
        Assert.True(mode is "STEP" or "LINEAR",
            "Euler conversion must use its certified STEP or LINEAR quaternion path.");
        var left = 0;
        while (left + 1 < times.Length && time >= times[left + 1])
        {
            left++;
        }

        var a = Normalize([values[left].X, values[left].Y, values[left].Z, values[left].W]);
        if (time <= times[0] || left == times.Length - 1 || mode == "STEP")
        {
            return a;
        }

        var b = Normalize([values[left + 1].X, values[left + 1].Y, values[left + 1].Z, values[left + 1].W]);
        var dot = Enumerable.Range(0, 4).Sum(index => a[index] * b[index]);
        if (dot < 0)
        {
            b = b.Select(value => -value).ToArray();
            dot = -dot;
        }

        var u = ((double)time - times[left]) / (times[left + 1] - times[left]);
        if (dot > .999999)
        {
            return Normalize(Enumerable.Range(0, 4).Select(index => a[index] * (1 - u) + b[index] * u).ToArray());
        }

        var angle = Math.Acos(Math.Clamp(dot, 0, 1));
        var leftWeight = Math.Sin((1 - u) * angle) / Math.Sin(angle);
        var rightWeight = Math.Sin(u * angle) / Math.Sin(angle);
        return Normalize(Enumerable.Range(0, 4).Select(index => leftWeight * a[index] + rightWeight * b[index])
            .ToArray());
    }

    /// <summary>Computes the exact XYZ convention directly from double-precision half-angle products.</summary>
    private static double[] Euler(double x, double y, double z)
    {
        var sx = Math.Sin(x / 2);
        var cx = Math.Cos(x / 2);
        var sy = Math.Sin(y / 2);
        var cy = Math.Cos(y / 2);
        var sz = Math.Sin(z / 2);
        var cz = Math.Cos(z / 2);
        return Normalize([
            cz * cy * sx - sz * sy * cx, cz * sy * cx + sz * cy * sx,
            sz * cy * cx - cz * sy * sx, cz * cy * cx + sz * sy * sx
        ]);
    }

    /// <summary>
    ///     Normalizes an oracle quaternion without selecting its sign or interpreting a numeric vector as a source
    ///     rotation.
    /// </summary>
    private static double[] Normalize(double[] value)
    {
        var length = Math.Sqrt(value.Sum(component => component * component));
        return value.Select(component => component / length).ToArray();
    }

    /// <summary>Evaluates one normalized Hermite polynomial independently of numeric source conversion.</summary>
    private static double Hermite(double a, double b, double outgoing, double incoming, double u)
    {
        return (2 * u * u * u - 3 * u * u + 1) * a + (u * u * u - 2 * u * u + u) * outgoing +
               (-2 * u * u * u + 3 * u * u) * b + (u * u * u - u * u) * incoming;
    }

    /// <summary>
    ///     Checks the complete output interval against the independent Core evaluator, preserving exact source clip and
    ///     node indices.
    /// </summary>
    private static void ComparePose(ModelDocument source, ModelRoot graph, JsonNode sampler, int clip, int node,
        float duration)
    {
        var token = TestContext.Current.CancellationToken;
        var coordinates = ModelGltfCoordinates.Plan(source, new ModelConvertOptions(), token);
        var prepared = ModelGltfCoordinates.Apply(source, coordinates, token);
        var evaluator = new SceneSampleEvaluator(prepared, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        for (var index = 0; index <= 256; index++)
        {
            var time = duration * index / 256;
            evaluator.EvaluateClip(sample, clip, time, token);
            Assert.True(Matrix4x4.Decompose(sample.Pose.LocalMatrices.Span[node], out _, out var rotation, out _));
            AssertRotation(graph, sampler, time, Normalize([rotation.X, rotation.Y, rotation.Z, rotation.W]));
        }
    }
}
