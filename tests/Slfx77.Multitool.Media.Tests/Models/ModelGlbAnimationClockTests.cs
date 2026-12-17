// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Verifies clock admission, clock metadata, and exact timing and text-event metadata in emitted GLB files.</summary>
public sealed class ModelGlbAnimationClockTests
{
    /// <summary>
    ///     The model writer lowers clip, transform and morph clocks and refuses only matrix-track clocks, while the
    ///     direct scene path, which has no admission report, still refuses every declared clock.
    /// </summary>
    /// <param name="kind">The clip or track carrying the source clock.</param>
    [Theory]
    [InlineData("clip")]
    [InlineData("transform")]
    [InlineData("morph")]
    [InlineData("matrix")]
    public async Task ModelWriterLowersClocksAndDirectPathStillRefuses(string kind)
    {
        var clock = new SceneAnimationClock(-2, 0.25f, -1, 2, SceneAnimationCycle.Reverse);
        var clip = kind switch
        {
            "transform" => new SceneAnimation("same", [], transformTracks: [Translation(clock)]),
            "morph" => new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1], clock: clock)]),
            "matrix" => new SceneAnimation("same", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0, 1],
                    [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)], SceneMatrixInterpolation.LinearClamped,
                    clock: clock)
            ]),
            _ => new SceneAnimation("same", [], transformTracks: [Translation()], clock: clock)
        };
        var source = Fixture(new SceneAnimation("same", [], transformTracks: [Translation()]), clip);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        foreach (var intent in Enum.GetValues<GltfExportIntent>())
        {
            Assert.Throws<NotSupportedException>(() =>
                SceneGltfBuilder.Build(LegacyCoordinates(source), intent, TestContext.Current.CancellationToken));
        }

        var directory = Directory.CreateTempSubdirectory("multitool-clock-admission-").FullName;
        try
        {
            if (kind == "matrix")
            {
                Assert.False(plan.IsSupported);
                var row = Assert.Single(plan.Fidelity.Rows,
                    candidate => candidate.ReasonCode == "animation.clock-unsupported");
                Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 1), row.Target);
                Assert.Equal("animation/matrix-tracks/0/clock", row.FeatureId);
                Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
                await Assert.ThrowsAsync<NotSupportedException>(() => writer.WriteAsync(
                    new ModelWriteRequest(plan, Path.Combine(directory, "clock.glb")),
                    TestContext.Current.CancellationToken));
                Assert.Empty(Directory.GetFiles(directory));
            }
            else
            {
                Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
                Assert.DoesNotContain(plan.Fidelity.Rows,
                    candidate => candidate.ReasonCode == "animation.clock-unsupported");
                var feature = kind == "clip" ? "animation/clock" : "animation/" + kind + "-tracks/0/clock";
                var row = Assert.Single(plan.Fidelity.Rows, candidate =>
                    candidate.Target == new SceneElementRef(SceneElementKind.Animation, 1) &&
                    candidate.FeatureId == feature);
                Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
                Assert.Equal("animation.clock-retimed", row.ReasonCode);
                Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(plan.Fidelity.Rows,
                    candidate => candidate.Target.Index == 1 && candidate.FeatureId == "animation/cycle").Outcome);
                Assert.DoesNotContain(plan.Fidelity.Rows, candidate => candidate.Target.Index == 0 &&
                                                                       candidate.FeatureId.EndsWith("clock",
                                                                           StringComparison.Ordinal));
                var output = Path.Combine(directory, "clock.glb");
                var result = await writer.WriteAsync(new ModelWriteRequest(plan, output),
                    TestContext.Current.CancellationToken);
                Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
                var graph = ModelRoot.Load(output);
                Assert.Equal(2, graph.LogicalAnimations.Count);
                var clipRow = Assert.Single(
                    JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!
                        .AsArray(),
                    candidate => candidate!["sourceAnimation"]!.GetValue<int>() == 1)!;
                Assert.Equal(1, clipRow["outputAnimation"]!.GetValue<int>());
                // Reverse with frequency -2 over a three-second interval: out and back takes three seconds.
                Assert.Equal(3, clipRow["outputWindowSeconds"]!.GetValue<double>(), 12);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Same(clip, source.Animations[1]);
    }

    /// <summary>A clock on a channel-free clip is retained as metadata and never acquires an invented animation.</summary>
    [Fact]
    public async Task ClockOnlyClipIsMetadataWithoutAnInventedAnimation()
    {
        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var source = Fixture(new SceneAnimation("clock only", [], clock: clock));
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var row = Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/clock");
        Assert.Equal(ModelFidelityOutcome.Metadata, row.Outcome);
        Assert.Equal("animation.clock-metadata", row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Metadata,
            Assert.Single(plan.Fidelity.Rows, row => row.FeatureId == "animation/channels").Outcome);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(LegacyCoordinates(source),
            GltfExportIntent.Viewer,
            TestContext.Current.CancellationToken));
        var directory = Directory.CreateTempSubdirectory("multitool-clock-only-").FullName;
        try
        {
            var output = Path.Combine(directory, "clock.glb");
            await writer.WriteAsync(new ModelWriteRequest(plan, output), TestContext.Current.CancellationToken);
            var graph = ModelRoot.Load(output);
            Assert.Empty(graph.LogicalAnimations);
            var clipRow =
                Assert.Single(
                    JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!
                        .AsArray())!;
            Assert.Null(clipRow["outputAnimation"]);
            Assert.Null(clipRow["outputWindowSeconds"]);
            Assert.Equal("Clamp", clipRow["clock"]!["cycle"]!.GetValue<string>());
            Assert.Equal(1f, clipRow["clock"]!["stopSeconds"]!.GetValue<float>());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>GLB readback retains exact rate evidence and duplicate events without renumbering event-only source clips.</summary>
    /// <param name="eventOnly">Whether the first clip has no channels and remains metadata only.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TimingAndEventsSurviveEmittedGlb(bool eventOnly)
    {
        var timing = new SceneAnimationTiming(30000d / 1001, 4800, "source ticks / second",
            SceneValueProvenance.ReverseEngineered, "fixture \"rate\" — exact evidence");
        SceneAnimationEvent[] events =
            [new(-0.5f, "start\nvoice"), new(0.25f, "same \U0001F3B5"), new(0.25f, "same \U0001F3B5"), new(0.75f, "")];
        var first = new SceneAnimation("same", [], transformTracks: eventOnly ? [] : [Translation()],
            durationSeconds: eventOnly ? 7 : 1, timing: timing, events: events);
        var second = new SceneAnimation("same", [], transformTracks: [Translation()],
            events: [new SceneAnimationEvent(1, "end")]);
        var source = Fixture(first, second);
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.Equal(ModelFidelityOutcome.Metadata, Assert.Single(plan.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Animation, 0) &&
                   row.FeatureId == "animation/timing").Outcome);
        var directory = Directory.CreateTempSubdirectory("multitool-animation-metadata-").FullName;
        try
        {
            var output = Path.Combine(directory, "metadata.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, output),
                TestContext.Current.CancellationToken);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var graph = ModelRoot.Load(output);
            Assert.Equal(eventOnly ? 1 : 2, graph.LogicalAnimations.Count);
            var rows = JsonNode.Parse(graph.GetJsonPreview())!["extras"]!["multitoolAnimationMetadata"]!["clips"]!
                .AsArray();
            Assert.Equal(2, rows.Count);
            var item = rows[0]!;
            Assert.Equal(0, item["sourceAnimation"]!.GetValue<int>());
            Assert.Equal("same", item["name"]!.GetValue<string>());
            Assert.Equal(eventOnly ? 7f : 1f, item["durationSeconds"]!.GetValue<float>());
            if (eventOnly)
            {
                Assert.Null(item["outputAnimation"]);
            }
            else
            {
                Assert.Equal(0, item["outputAnimation"]!.GetValue<int>());
            }

            Assert.Equal(1, rows[1]!["sourceAnimation"]!.GetValue<int>());
            Assert.Equal(eventOnly ? 0 : 1, rows[1]!["outputAnimation"]!.GetValue<int>());
            Assert.Equal(timing.FramesPerSecond!.Value, item["timing"]!["framesPerSecond"]!.GetValue<double>());
            Assert.Equal(timing.RawRate!.Value, item["timing"]!["rawRate"]!.GetValue<double>());
            Assert.Equal(timing.RawRateUnit, item["timing"]!["rawRateUnit"]!.GetValue<string>());
            Assert.Equal(timing.Provenance.ToString(), item["timing"]!["provenance"]!.GetValue<string>());
            Assert.Equal(timing.Evidence, item["timing"]!["evidence"]!.GetValue<string>());
            var stored = item["events"]!.AsArray();
            Assert.Equal(events.Length, stored.Count);
            for (var index = 0; index < events.Length; index++)
            {
                Assert.Equal(index, stored[index]!["ordinal"]!.GetValue<int>());
                Assert.Equal(events[index].TimeSeconds, stored[index]!["timeSeconds"]!.GetValue<float>());
                Assert.Equal(events[index].Text, stored[index]!["text"]!.GetValue<string>());
            }

            var keys = graph.LogicalAnimations[^1].FindTranslationChannel(graph.LogicalNodes[0]).GetTranslationSampler()
                .GetLinearKeys();
            Assert.Equal(new float[] { 0, 1 }, keys.Select(key => key.Key));
            Assert.Equal(new Vector3(1, 2, 3), keys.Last().Value);
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        Assert.Equal(events, source.Animations[0].Events);
        Assert.Throws<NotSupportedException>(() => SceneGltfBuilder.Build(LegacyCoordinates(source),
            GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Oversized event text is rejected before replacing existing extras.</summary>
    [Fact]
    public void OversizedEventMetadataCannotPartiallyReplaceCarriers()
    {
        var source = Fixture(new SceneAnimation("large", [], transformTracks: [Translation()],
            events: [new SceneAnimationEvent(0, new string('x', ModelGltfCarriers.MaximumMetadataBytes / 6 + 1))]));
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["sentinel"] = "retained" };
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCarriers.Apply(graph, source, [], TestContext.Current.CancellationToken));
        Assert.Equal("retained", graph.Extras!["sentinel"]!.GetValue<string>());
    }

    /// <summary>Malformed UTF-16 is disclosed and rejected instead of silently replaced in JSON.</summary>
    /// <param name="field">The metadata field containing an unpaired surrogate.</param>
    [Theory]
    [InlineData("name")]
    [InlineData("unit")]
    [InlineData("evidence")]
    [InlineData("event-high")]
    [InlineData("event-low")]
    public async Task UnpairedUtf16CannotClaimExactMetadata(string field)
    {
        const string high = "before\uD800after";
        const string low = "before\uDC00after";
        var timing = new SceneAnimationTiming(rawRateUnit: field == "unit" ? high : "ticks",
            evidence: field == "evidence" ? low : "measured");
        var source = Fixture(new SceneAnimation(field == "name" ? high : "valid", [],
            transformTracks: [Translation()], timing: timing,
            events: [new SceneAnimationEvent(0, field == "event-high" ? high : field == "event-low" ? low : "valid")]));
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.False(plan.IsSupported);
        var row = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "animation.text-unsupported");
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Equal(field == "name"
            ? "animation/name"
            : field.StartsWith("event", StringComparison.Ordinal)
                ? "animation/events"
                : "animation/timing", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        var graph = ModelRoot.CreateModel();
        graph.Extras = new JsonObject { ["sentinel"] = "retained" };
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfCarriers.Apply(graph, source, [], TestContext.Current.CancellationToken));
        Assert.Equal("retained", graph.Extras!["sentinel"]!.GetValue<string>());
    }

    /// <summary>Old animation fields keep their channel behavior and produce no new metadata carrier.</summary>
    [Fact]
    public async Task LegacyAnimationHasNoNewMetadataOrAdmissionRows()
    {
        var source = Fixture(new SceneAnimation("legacy", [], transformTracks: [Translation()]));
        var writer = new ModelGlbWriter();
        var environment =
            await writer.PreflightAsync(new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(),
            TestContext.Current.CancellationToken));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        Assert.DoesNotContain(plan.Fidelity.Rows,
            row => row.ReasonCode is "animation.clock-unsupported" or "animation.events-metadata"
                or "animation.timing-metadata");
        Assert.Null(ModelGltfAnimationMetadata.Create(source, TestContext.Current.CancellationToken));
        _ = SceneGltfBuilder.Build(LegacyCoordinates(source), GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Retains the fixture's geometry and animation declarations in the direct builder's legacy coordinate
    ///     convention.
    /// </summary>
    /// <param name="source">The strict model-writer fixture; its declared units and basis remain unchanged.</param>
    /// <returns>An independent document wrapper without source-coordinate metadata requiring writer lowering.</returns>
    private static ModelDocument LegacyCoordinates(ModelDocument source)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            source.Materials, source.Images, source.Samplers, source.Animations,
            source.DefaultSceneIndex);
    }

    /// <summary>Creates an explicit component channel with an optional source clock.</summary>
    private static SceneTransformTrack Translation(SceneAnimationClock? clock = null)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3], clock: clock);
    }

    /// <summary>Provides authored TRS, coordinates and complete morph data for every declared track location.</summary>
    private static ModelDocument Fixture(params SceneAnimation[] animations)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ModelDocument("synthetic", "animation declarations", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    new ScenePrimitive("triangle", vertices, [0, 1, 2],
                        morphTargets: [new SceneMorphTarget("shape", [Vector3.Zero, Vector3.Zero, Vector3.Zero])])
                ], morphWeights: [0])
            ],
            [], [], [], animations, units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
