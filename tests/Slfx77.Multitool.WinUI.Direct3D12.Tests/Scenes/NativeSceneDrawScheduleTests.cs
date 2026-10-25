// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks authored static scheduling against real pose domains without allocating native resources.</summary>
public sealed class NativeSceneDrawScheduleTests
{
    /// <summary>Radial sphere distance combines genuine modes, while an absent declaration retains separate stock passes.</summary>
    [Fact]
    public void SphereDistanceCombinesModesWithoutChangingMaterials()
    {
        var pose = Pose(Document());
        var schedule = new NativeSceneDrawSchedule(pose.Document, 0,
        [
            new(1, pose.Instances[1], new Vector3(0, 0, 10), 0, 0),
            new(2, pose.Instances[2], new Vector3(12, 0, 0), 1, 1)
        ]);
        var camera = Camera();
        var scheduled = new SceneDrawOrder(pose, drawSchedule: schedule);
        scheduled.Update(camera, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 2, 1], scheduled.Indices.ToArray()); // 12 - 1 > 10; depth-axis ordering would differ.
        Assert.Equal([0, 2, 1], scheduled.GetInspectionIndices(0, 3).ToArray());
        var ordinary = new SceneDrawOrder(pose);
        ordinary.Update(camera, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 1, 2], ordinary.Indices.ToArray());
        Assert.Equal(SceneAlphaMode.Blend, pose.Document.Materials[1].AlphaMode);
        Assert.Equal(SceneAlphaMode.Additive, pose.Document.Materials[2].AlphaMode);
        Assert.Equal(new ScenePoseInstance(0, 0, 2, null), pose.Instances[2]);
    }

    /// <summary>Equal-distance splits follow explicitly reversed source submission, including inspection and repeated updates.</summary>
    [Fact]
    public void EffectiveReverseSubmissionBreaksTiesStably()
    {
        var pose = Pose(Document());
        var schedule = Schedule(pose, reverse: true);
        var order = new SceneDrawOrder(pose, drawSchedule: schedule);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 2, 1], order.Indices.ToArray());
        Assert.Equal([2, 1], order.GetInspectionIndices(1, 2).ToArray());
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 2, 1], order.Indices.ToArray());
    }

    /// <summary>Coverage cannot omit the additive draw, include an opaque draw or replace an original tuple.</summary>
    /// <param name="kind">The independently malformed declaration.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void InvalidPlacementCoverageRefuses(int kind)
    {
        var pose = Pose(Document());
        NativeSceneDrawScheduleEntry[] entries = kind switch
        {
            0 => [new(1, pose.Instances[1], Vector3.Zero, 0, 0)],
            1 => [new(0, pose.Instances[0], Vector3.Zero, 0, 0),
                  new(1, pose.Instances[1], Vector3.Zero, 0, 1),
                  new(2, pose.Instances[2], Vector3.Zero, 0, 2)],
            _ => [new(1, pose.Instances[2], Vector3.Zero, 0, 0),
                  new(2, pose.Instances[2], Vector3.Zero, 0, 1)]
        };
        var schedule = new NativeSceneDrawSchedule(pose.Document, 0, entries);
        Assert.Throws<ArgumentException>(() => NativeSceneDrawOrderAdmission.ValidateSchedule(
            pose, schedule, TestContext.Current.CancellationToken));
    }

    /// <summary>Identical-looking documents cannot exchange declarations across source replacement.</summary>
    [Fact]
    public void ForeignDocumentRefusesBeforeNativePreparation()
    {
        var pose = Pose(Document());
        var foreign = Pose(Document());
        Assert.Throws<ArgumentException>(() => NativeSceneDrawOrderAdmission.ValidateSchedule(
            foreign, Schedule(pose), TestContext.Current.CancellationToken));
    }

    /// <summary>Complete per-primitive routes exclude both stock fragment passes and refuse any stock fallthrough.</summary>
    [Fact]
    public void CompleteRoutesPreserveGenuineBlendAndExcludeStockSplits()
    {
        var pose = Pose(Document());
        var schedule = Schedule(pose);
        NativeScenePrimitiveDrawRoute[] routes =
        [
            new(0, 0, []),
            new(0, 1, [], NativeSceneNormalPolicy.Material, NativeSceneBlendSubmission.Complete),
            new(0, 2, [], NativeSceneNormalPolicy.Material, NativeSceneBlendSubmission.Complete)
        ];
        NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule, routes);
        NativeSceneColorPolicy.ValidateMaterials(NativeSceneColorDomain.DisplaySrgbOpaque, pose, schedule,
            TestContext.Current.CancellationToken);
        Assert.False(NativeSceneDrawOrderAdmission.UsesSplitBlend(pose.Document.Materials[1], false, false, routes[1]));
        Assert.True(NativeSceneDrawOrderAdmission.UsesSplitBlend(pose.Document.Materials[1], false, false, null));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule, routes[1..]));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, null, routes));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule,
            [routes[0], new(0, 1, []), routes[2]]));
    }

    /// <summary>Source transmission stays refused even when every transparent draw is scheduled.</summary>
    [Fact]
    public void TransmissionCannotBypassMaterialAdmission()
    {
        var pose = Pose(Document(transmission: true));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateSchedule(
            pose, Schedule(pose), TestContext.Current.CancellationToken));
    }

    /// <summary>Canonical snapshots ignore caller list order, retain values, and distinguish actual sphere/submission changes.</summary>
    [Fact]
    public void ImmutableDigestBindsExactSphereAndEffectiveOrder()
    {
        var pose = Pose(Document());
        var entries = Schedule(pose).Entries.ToArray();
        var original = new NativeSceneDrawSchedule(pose.Document, 0, entries);
        Array.Reverse(entries);
        var permuted = new NativeSceneDrawSchedule(pose.Document, 0, entries);
        Assert.Equal(original.Digest, permuted.Digest);
        entries[0] = new(2, pose.Instances[2], Vector3.UnitX, 3, 1);
        Assert.NotEqual(original.Digest, new NativeSceneDrawSchedule(pose.Document, 0, entries).Digest);
        Assert.NotEqual(original.Digest, Schedule(pose, reverse: true).Digest);
        Assert.Equal(Vector3.Zero, original.Entries[1].WorldSphereCenter);
        NativeSceneDrawSchedule.ValidateMatch(original, original.Digest);
        Assert.Throws<ArgumentException>(() => NativeSceneDrawSchedule.ValidateMatch(original, null));
        Assert.Throws<ArgumentException>(() => NativeSceneDrawSchedule.ValidateMatch(null, original.Digest));
        var source = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        Assert.NotEqual(NativeSceneThumbnailIdentity.Create(source, Request(original.Digest), token),
            NativeSceneThumbnailIdentity.Create(source, Request(Schedule(pose, reverse: true).Digest), token));
    }

    /// <summary>Repeated placement and submission ordinals cannot create ambiguous execution or identity.</summary>
    /// <param name="duplicatePlacement">Whether the original placement rather than its submission ordinal repeats.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateOrdinalsRefuse(bool duplicatePlacement)
    {
        var pose = Pose(Document());
        NativeSceneDrawScheduleEntry[] entries =
        [
            new(1, pose.Instances[1], Vector3.Zero, 0, 0),
            new(duplicatePlacement ? 1 : 2, pose.Instances[2], Vector3.Zero, 0, duplicatePlacement ? 1 : 0)
        ];
        Assert.Throws<ArgumentException>(() => new NativeSceneDrawSchedule(pose.Document, 0, entries));
    }

    /// <summary>Scheduling cannot silently use transparent readback or an unbound recipe.</summary>
    [Fact]
    public void CaptureOptionsAndDigestRejectBeforeCacheLookup()
    {
        var pose = Pose(Document());
        var digest = Schedule(pose).Digest;
        NativeSceneColorPolicy.ValidateCapture(Request(digest));
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateCapture(
            Request(digest, ignoreOutputAlpha: false)));
        Assert.Throws<NotSupportedException>(() => NativeSceneColorPolicy.ValidateCapture(
            Request(digest, backgroundAlpha: 0)));
        Assert.Throws<ArgumentException>(() => Request("not-a-digest"));
    }

    /// <summary>Admission retains original cancellation identity and accounts for declaration plus reusable ordering payload.</summary>
    [Fact]
    public void CancellationAndOrderingBudgetRemainExplicit()
    {
        var pose = Pose(Document());
        var schedule = Schedule(pose);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            NativeSceneDrawOrderAdmission.ValidateSchedule(pose, schedule, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        // Three instances at 67 bytes plus two conservative 48-byte declarations.
        Assert.Throws<InvalidOperationException>(() => new SceneDrawOrder(pose, maximumBytes: 296, drawSchedule: schedule));
        var order = new SceneDrawOrder(pose, maximumBytes: 297, drawSchedule: schedule);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, order.Indices.Length);
    }

    /// <summary>Creates three visible primitives with unchanged opaque, alpha and additive source materials.</summary>
    /// <param name="transmission">Adds an independent unsupported transmission requirement.</param>
    /// <returns>A minimal complete immutable scene.</returns>
    private static ModelDocument Document(bool transmission = false)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        SceneMaterial[] materials =
        [
            new("opaque", Vector4.One, unlit: !transmission) { TransmissionFactor = transmission ? .5f : 0 },
            new("alpha", new Vector4(1, 1, 1, .5f), null, SceneAlphaMode.Blend),
            new("additive", new Vector4(1, 1, 1, .5f), null, SceneAlphaMode.Additive)
        ];
        return new ModelDocument("schedule", "test", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh",
                [new ScenePrimitive("opaque", vertices, [0, 1, 2], 0),
                 new ScenePrimitive("alpha", vertices, [0, 1, 2], 1),
                 new ScenePrimitive("additive", vertices, [0, 1, 2], 2)])], materials, [], []);
    }

    /// <summary>Publishes the real rest pose without source presentation or coordinate rewriting.</summary>
    /// <param name="document">The retained exact source.</param>
    /// <returns>The evaluated instance domain.</returns>
    private static ScenePoseWorkspace Pose(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return pose;
    }

    /// <summary>Declares equal spheres with either authored or explicitly reversed effective split submission.</summary>
    /// <param name="pose">The original placement domain.</param>
    /// <param name="reverse">Uses source split two before split one on an equal-distance tie.</param>
    /// <returns>An immutable schedule for both genuine transparent draws.</returns>
    private static NativeSceneDrawSchedule Schedule(ScenePoseWorkspace pose, bool reverse = false) =>
        new(pose.Document, 0,
        [
            new(1, pose.Instances[1], Vector3.Zero, 0, reverse ? 1 : 0),
            new(2, pose.Instances[2], Vector3.Zero, 0, reverse ? 0 : 1)
        ]);

    /// <summary>Creates a camera whose clip volume includes the complete tiny fixture.</summary>
    /// <returns>One coherent opaque render request.</returns>
    private static SceneRenderParameters Camera() =>
        new(Matrix4x4.CreateOrthographic(8, 8, -1000, 1000), Vector3.Zero, Vector3.UnitZ,
            Vector3.Zero, -Vector3.UnitZ, 1, Vector3.Zero);

    /// <summary>Creates a cache recipe that explicitly binds the acquired schedule.</summary>
    /// <param name="digest">The immutable expected schedule identity.</param>
    /// <param name="ignoreOutputAlpha">Whether captured output is opaque.</param>
    /// <param name="backgroundAlpha">The opaque clear requirement.</param>
    /// <returns>A fixed camera capture request.</returns>
    private static NativeSceneCaptureRequest Request(string digest, bool ignoreOutputAlpha = true, float backgroundAlpha = 1) =>
        new(2, 1, new NativeSceneAppearance(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One))
        {
            DrawScheduleDigest = digest,
            IgnoreOutputAlpha = ignoreOutputAlpha,
            BackgroundAlpha = backgroundAlpha
        };
}
