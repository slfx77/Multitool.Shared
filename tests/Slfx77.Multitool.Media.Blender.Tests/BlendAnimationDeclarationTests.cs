// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Discloses omitted source clock, timing and event declarations by exact animation and track identity.</summary>
public sealed class BlendAnimationDeclarationTests
{
    private static readonly string[] ClockFeatures = ["clip", "animation/clock"];
    private static readonly string[] EventFeatures = ["clip", "animation/events"];

    /// <summary>
    ///     Clocks without an authored duration are admitted over their own window, and their declarations become
    ///     action metadata beside a supported preceding clip.
    /// </summary>
    /// <param name="kind">The clock location on the second, identically named animation.</param>
    [Theory]
    [InlineData("clip")]
    [InlineData("transform")]
    [InlineData("morph")]
    [InlineData("matrix")]
    public async Task ClocksWithoutDurationAreAdmittedWithTheirDeclarations(string kind)
    {
        using var tree = new BlendTestTree();
        // Reverse at unit frequency over [0, 1]: out and back, a two-second window.
        var clip = Clip(kind, new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Reverse), out var events);
        var source = Fixture(new SceneAnimation("same", [], transformTracks: [Translation()]), clip);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(1));
        Assert.DoesNotContain(rows, row => row.Outcome == ModelFidelityOutcome.Dropped);
        BlendFidelityRows.Expect(Assert.Single(rows, row => row.FeatureId == "clip"), ModelFidelityOutcome.Converted,
            "animation-native-curves");
        BlendFidelityRows.Expect(Assert.Single(rows, row => row.FeatureId == "animation/playback-window"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationClockWindow);
        var clockFeature = kind == "clip" ? "animation/clock" : $"animation/{kind}-tracks/0/clock";
        foreach (var feature in new[] { "animation/timing", "animation/events", clockFeature })
        {
            BlendFidelityRows.Expect(Assert.Single(rows, row => row.FeatureId == feature),
                ModelFidelityOutcome.Metadata, BlendReasonCodes.AnimationSourceMetadata);
        }

        using var package = await BlendTestPackage.WriteAsync(tree, source);
        var exported = package.Root.GetProperty("animations").EnumerateArray().ToArray();
        Assert.Equal([0, 1], exported.Select(value => value.GetProperty("sourceIndex").GetInt32()));
        Assert.Equal(2, exported[1].GetProperty("durationSeconds").GetSingle());
        Assert.Same(clip, source.Animations[1]);
        Assert.Equal(events, clip.Events);
    }

    /// <summary>
    ///     Clocks whose window exceeds Float32 time drop their complete source clip while a preceding supported clip
    ///     receives native curves.
    /// </summary>
    /// <param name="kind">The clock location on the second, identically named animation.</param>
    [Theory]
    [InlineData("clip")]
    [InlineData("transform")]
    [InlineData("morph")]
    [InlineData("matrix")]
    public async Task UnrepresentableClocksAreDroppedWithoutDroppingSupportedClips(string kind)
    {
        using var tree = new BlendTestTree();
        var clip = Clip(kind, BlendClockAnimationTests.UnrepresentableClock(), out var events);
        var source = Fixture(new SceneAnimation("same", [], transformTracks: [Translation()]), clip);
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        var legacy = Assert.Single(BlendOrdinaryClipRows.Animation(plan));
        Assert.Equal("clip", legacy.FeatureId);
        BlendFidelityRows.Expect(legacy, ModelFidelityOutcome.Converted, "animation-native-curves");
        BlendOrdinaryClipRows.ExpectPlanned(plan);
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(1));
        Assert.Equal(4, rows.Count);
        BlendOrdinaryClipRows.ExpectNone(plan, 1);
        var clockFeature = kind == "clip" ? "animation/clock" : $"animation/{kind}-tracks/0/clock";
        Assert.Equal(
            new[] { "clip", "animation/timing", "animation/events", clockFeature }.Order(StringComparer.Ordinal),
            rows.Select(row => row.FeatureId).Order(StringComparer.Ordinal));
        Assert.All(rows,
            row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
        Assert.Same(clip, source.Animations[1]);
        Assert.Equal(events, clip.Events);
    }

    /// <summary>Channel-free declarations receive dropped rows without implying generated actions or markers.</summary>
    [Fact]
    public async Task ClockOnlyAndEventOnlyClipsRemainExplicitlyDropped()
    {
        using var tree = new BlendTestTree();
        var source = Fixture(
            new SceneAnimation("same", [], clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp)),
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "sound")], durationSeconds: 2));
        var plan = await BlendTestWriter.PlanAsync(tree, source);
        Assert.Equal(ClockFeatures,
            BlendFidelityRows.Of(plan, BlendFidelityRows.Animation()).Select(row => row.FeatureId));
        Assert.Equal(EventFeatures,
            BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(1)).Select(row => row.FeatureId));
        Assert.All(plan.Fidelity.Rows.Where(row => row.Target.Kind == SceneElementKind.Animation),
            row => BlendFidelityRows.Expect(row, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b));
    }

    /// <summary>Places one clock on the clip or on its only transform, morph or matrix track, with timing and events.</summary>
    /// <param name="kind">The clock location.</param>
    /// <param name="clock">The clock to place.</param>
    /// <param name="events">Receives the clip's declared events.</param>
    /// <returns>A clip without an authored duration.</returns>
    private static SceneAnimation Clip(string kind, SceneAnimationClock clock, out SceneAnimationEvent[] events)
    {
        var timing = new SceneAnimationTiming(24, 4800, "ticks", SceneValueProvenance.Authored, "source rate");
        events =
        [
            new SceneAnimationEvent(-0.5f, "start"), new SceneAnimationEvent(0.25f, "voice"),
            new SceneAnimationEvent(0.25f, "voice")
        ];
        return kind switch
        {
            "transform" => new SceneAnimation("same", [], transformTracks: [Translation(clock)], timing: timing,
                events: events),
            "morph" => new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1], clock: clock)],
                timing: timing, events: events),
            "matrix" => new SceneAnimation("same", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0, 1],
                    [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)], SceneMatrixInterpolation.LinearClamped,
                    clock: clock)
            ], timing: timing, events: events),
            _ => new SceneAnimation("same", [], transformTracks: [Translation()], clock: clock, timing: timing,
                events: events)
        };
    }

    /// <summary>Creates one component channel without baking its optional source clock.</summary>
    private static SceneTransformTrack Translation(SceneAnimationClock? clock = null)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3], clock: clock);
    }

    /// <summary>Provides authored TRS and a complete morph domain for every declared clock location.</summary>
    private static ModelDocument Fixture(params SceneAnimation[] animations)
    {
        return new ModelDocument("synthetic", "animation declarations", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("mesh", [
                    BlendTestScenes.Quad(morphTargets:
                    [
                        new SceneMorphTarget("shape",
                            [Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero])
                    ])
                ], morphWeights: [0])
            ],
            animations: animations, units: BlendTestScenes.NifUnits, sourceBasis: BlendTestScenes.ZUp);
    }
}
