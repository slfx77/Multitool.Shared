// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks certified engine rotation lowering through actual GLB publication and public pose evaluation.</summary>
public sealed class ModelGlbGamebryoRotationTests : IProgress<ModelWriteProgress>
{
    private CancellationTokenSource? _cancelAtLower;

    /// <summary>Cancels synchronously before derived key allocation begins.</summary>
    void IProgress<ModelWriteProgress>.Report(ModelWriteProgress value)
    {
        if (value.Phase == "lower")
        {
            _cancelAtLower?.Cancel();
        }
    }

    /// <summary>Playable keys retain the authored path, exact source metadata and a declared continuous angular bound.</summary>
    /// <param name="fixture">The source path, including unequal spans and an authored long arc.</param>
    [Theory]
    [InlineData("half-turn")]
    [InlineData("unequal spans")]
    [InlineData("authored signs")]
    [InlineData("single key")]
    public async Task ModelWriterEmitsCertifiedRotationWithoutRewritingSource(string fixture)
    {
        var channel = Track(fixture);
        var source = Document(channel);
        var originalTimes = channel.Times.ToArray();
        var originalValues = channel.Values.ToArray();
        var originalFallback = channel.StaticValue!.ToArray();
        var originalPolicy = channel.SourcePolicy;
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, source);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.gamebryo-rotation-converted");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal("animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.NotNull(row.Bounds);
        Assert.Equal("degrees", row.Bounds.Unit);
        Assert.InRange(row.Bounds.MaximumError, 0, 0.1);
        Assert.True(row.Bounds.IsWithinLimit);
        var directory = Directory.CreateTempSubdirectory("multitool-gamebryo-output-").FullName;
        try
        {
            var path = Path.Combine(directory, "rotation.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, path), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(path);
            var animation = Assert.Single(graph.LogicalAnimations);
            var sampler = animation.FindRotationChannel(graph.LogicalNodes[0]).GetRotationSampler();
            var singleton = channel.Times.Count == 1;
            Assert.Equal(singleton ? AnimationInterpolationMode.STEP : AnimationInterpolationMode.LINEAR,
                sampler.InterpolationMode);
            var keys = sampler.GetLinearKeys().ToArray();
            if (singleton)
            {
                Assert.Single(keys);
            }
            else
            {
                Assert.True(keys.Length > channel.Times.Count);
            }

            Assert.Equal(channel.Times[0], keys[0].Key);
            Assert.Equal(channel.Times[^1], keys[^1].Key);
            foreach (var time in channel.Times)
            {
                Assert.Contains(keys, key => key.Key == time);
            }

            for (var index = 1; index < keys.Length; index++)
            {
                Assert.True(keys[index].Key > keys[index - 1].Key);
            }

            Assert.All(keys, key => Assert.InRange(key.Value.Length(), 0.999999f, 1.000001f));
            var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
            var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
            var curve = sampler.CreateCurveSampler();
            for (var index = 0; index <= 1024; index++)
            {
                var time = (float)((channel.Times[^1] + 1d) * index / 1024);
                evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
                var actual = curve.GetPoint(time);
                var expected = Quaternion.CreateFromRotationMatrix(pose.LocalMatrices.Span[0]);
                Assert.InRange(AngularError(expected, actual), 0, 0.1);
            }

            if (fixture == "half-turn")
            {
                var actual = Vector3.Transform(Vector3.UnitX, curve.GetPoint(0.25f));
                // Independently verified counter-warp control: Slerp would instead yield (.7071,.7071,0).
                Assert.InRange(Vector3.Distance(new Vector3(0.67730582f, 0.73570162f, 0), actual), 0, 0.001746f);
            }

            if (fixture == "authored signs")
            {
                var actual = Vector3.Transform(Vector3.UnitX, curve.GetPoint(4));
                Assert.InRange(Vector3.Distance(new Vector3(0.37388271f, 0.92747599f, 0), actual), 0, 0.001746f);
            }

            if (singleton)
            {
                Assert.True(Quaternion.Dot(new Quaternion(0, -1, 0, 0), keys[0].Value) > 0.999999f);
            }

            var metadata = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!;
            Assert.Equal(1, metadata["version"]!.GetValue<int>());
            var clip = Assert.Single(metadata["clips"]!.AsArray())!;
            Assert.Equal(0, clip["sourceAnimation"]!.GetValue<int>());
            Assert.Equal(0, clip["outputAnimation"]!.GetValue<int>());
            var descriptor = Assert.Single(clip["transformTracks"]!.AsArray())!;
            Assert.Equal(0, descriptor["sourceTrack"]!.GetValue<int>());
            Assert.Equal(0, descriptor["sourceNode"]!.GetValue<int>());
            Assert.Equal("Rotation", descriptor["property"]!.GetValue<string>());
            Assert.Equal("Keyed", descriptor["state"]!.GetValue<string>());
            Assert.Equal("GamebryoCounterWarpedNlerp", descriptor["interpolation"]!.GetValue<string>());
            Assert.Equal(originalFallback,
                descriptor["staticValue"]!.AsArray().Select(value => value!.GetValue<float>()));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Same(channel, source.Animations[0].TransformTracks[0]);
        Assert.Equal(originalTimes, channel.Times);
        Assert.Equal(originalValues, channel.Values);
        Assert.Equal(originalFallback, channel.StaticValue);
        Assert.Same(originalPolicy, channel.SourcePolicy);
        Assert.Equal(SceneInterpolation.GamebryoCounterWarpedNlerp, channel.Interpolation);
    }

    /// <summary>Singular, unsafe or unrepresentable timelines never publish an approximated replacement.</summary>
    /// <param name="failure">The continuous source or Float32 output condition that must refuse.</param>
    [Theory]
    [InlineData("antipodal")]
    [InlineData("near antipodal")]
    [InlineData("collapsed time")]
    public async Task UnsupportedCurveReportsExactTrackAndLeavesOutputAbsent(string failure)
    {
        float[] times = failure == "collapsed time" ? [1, MathF.BitIncrement(1)] : [0, 1];
        float[] values = failure switch
        {
            "antipodal" => [0, 0, 0, 1, 0, 0, 0, -1],
            "near antipodal" => [0, 0, 0, 1, 1e-13f, 0, 0, -1],
            _ => [0, 0, 0, 1, 0, 0, 1, 0]
        };
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp);
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, Document(track));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows,
            row => row.ReasonCode == "animation.gamebryo-rotation-unrepresentable");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal("animation/transform-tracks/0/interpolation", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        var directory = Directory.CreateTempSubdirectory("multitool-gamebryo-refusal-").FullName;
        try
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "rotation.glb")),
                TestContext.Current.CancellationToken));
            Assert.Empty(Directory.GetFileSystemEntries(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
    }

    /// <summary>Cancellation at lowering cannot leave a file or replace the original counter-warped keys.</summary>
    [Fact]
    public async Task CancellationBeforeLoweringLeavesOutputAndSourceUntouched()
    {
        var track = Track("unequal spans");
        var times = track.Times.ToArray();
        var values = track.Values.ToArray();
        var writer = new ModelGlbWriter();
        var plan = await Plan(writer, Document(track));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var directory = Directory.CreateTempSubdirectory("multitool-gamebryo-cancel-").FullName;
        using var cancellation = new CancellationTokenSource();
        _cancelAtLower = cancellation;
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writer.WriteAsync(
                new ModelWriteRequest(plan, Path.Combine(directory, "cancelled.glb"), this), cancellation.Token));
            Assert.Empty(Directory.GetFileSystemEntries(directory));
            Assert.Equal(times, track.Times);
            Assert.Equal(values, track.Values);
        }
        finally
        {
            _cancelAtLower = null;
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Every direct graph-builder intent refuses the source declaration before emitting misleading animation.</summary>
    /// <param name="intent">The existing graph-builder output policy.</param>
    [Theory]
    [InlineData(GltfExportIntent.Interchange)]
    [InlineData(GltfExportIntent.Viewer)]
    [InlineData(GltfExportIntent.InterchangeWithMatrixSidecar)]
    public void DirectBuilderCannotUseStepFallback(GltfExportIntent intent)
    {
        var source = Document(SceneInterpolation.GamebryoCounterWarpedNlerp);
        var legacy = new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            animations: source.Animations);
        Assert.Throws<NotSupportedException>(() =>
            SceneGltfBuilder.Build(legacy, intent, TestContext.Current.CancellationToken));
    }

    /// <summary>Ordinary Slerp remains an admitted glTF rotation policy.</summary>
    [Fact]
    public async Task OrdinaryLinearRotationRemainsSupported()
    {
        var writer = new ModelGlbWriter();
        var preflight =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(Document(SceneInterpolation.Linear), preflight,
            new ModelConvertOptions(), TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.ReasonCode == "animation.gamebryo-rotation-unrepresentable");
    }

    /// <summary>Measures sign-independent angular distance after double-precision normalization.</summary>
    private static double AngularError(Quaternion expected, Quaternion actual)
    {
        var dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y + (double)expected.Z * actual.Z +
                  (double)expected.W * actual.W;
        var a = (double)expected.X * expected.X + (double)expected.Y * expected.Y + (double)expected.Z * expected.Z +
                (double)expected.W * expected.W;
        var b = (double)actual.X * actual.X + (double)actual.Y * actual.Y + (double)actual.Z * actual.Z +
                (double)actual.W * actual.W;
        return 2 * Math.Acos(Math.Clamp(Math.Abs(dot) / Math.Sqrt(a * b), 0, 1)) * 180 / Math.PI;
    }

    /// <summary>Creates exact source signs, nonuniform intervals and metadata that lowering must leave intact.</summary>
    private static SceneTransformTrack Track(string fixture)
    {
        float[] times = fixture switch
        {
            "unequal spans" => [0.2f, 2.9f, 3.125f], "authored signs" => [2, 10], "single key" => [5], _ => [0, 1]
        };
        float[] values = fixture switch
        {
            "unequal spans" => [0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1],
            "authored signs" => [0, 0, 0, 1, 0, 0, 0.8660254f, -0.5f],
            "single key" => [0, -1, 0, 0],
            _ => [0, 0, 0, 1, 0, 0, 1, 0]
        };
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoCounterWarpedNlerp,
            staticValue: [0, 0, 0, -1],
            sourcePolicy: new SceneAnimationTrackSourcePolicy(17, SceneValueProvenance.Authored,
                "synthetic original signs"));
    }

    /// <summary>Uses actual writer admission without emitting or editing a source document.</summary>
    private static async Task<ModelGlbPlan> Plan(ModelGlbWriter writer, ModelDocument source)
    {
        var preflight =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        return Assert.IsType<ModelGlbPlan>(writer.Plan(source, preflight, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Provides an authored two-key rotation under the selected interpolation policy.</summary>
    /// <param name="interpolation">The policy under writer admission.</param>
    /// <returns>An immutable source whose half-turn distinguishes Slerp from the engine curve.</returns>
    private static ModelDocument Document(SceneInterpolation interpolation)
    {
        return Document(new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0],
            interpolation));
    }

    /// <summary>Provides drawable geometry and explicit units/basis around the exact supplied rotation track.</summary>
    private static ModelDocument Document(SceneTransformTrack track)
    {
        return new ModelDocument("synthetic", "engine rotation", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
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
            animations: [new SceneAnimation("clip", [], transformTracks: [track])],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
