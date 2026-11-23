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
            new NativeSceneDrawScheduleEntry(1, pose.Instances[1], new Vector3(0, 0, 10), 0, 0),
            new NativeSceneDrawScheduleEntry(2, pose.Instances[2], new Vector3(12, 0, 0), 1, 1)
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
        var schedule = Schedule(pose, true);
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
            0 => [new NativeSceneDrawScheduleEntry(1, pose.Instances[1], Vector3.Zero, 0, 0)],
            1 =>
            [
                new NativeSceneDrawScheduleEntry(0, pose.Instances[0], Vector3.Zero, 0, 0),
                new NativeSceneDrawScheduleEntry(1, pose.Instances[1], Vector3.Zero, 0, 1),
                new NativeSceneDrawScheduleEntry(2, pose.Instances[2], Vector3.Zero, 0, 2)
            ],
            _ =>
            [
                new NativeSceneDrawScheduleEntry(1, pose.Instances[2], Vector3.Zero, 0, 0),
                new NativeSceneDrawScheduleEntry(2, pose.Instances[2], Vector3.Zero, 0, 1)
            ]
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
        Assert.Throws<NotSupportedException>(() =>
            NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule, routes[1..]));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, null, routes));
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule,
            [routes[0], new NativeScenePrimitiveDrawRoute(0, 1, []), routes[2]]));
    }

    /// <summary>Source transmission stays refused even when every transparent draw is scheduled.</summary>
    [Fact]
    public void TransmissionCannotBypassMaterialAdmission()
    {
        var pose = Pose(Document(true));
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
        entries[0] = new NativeSceneDrawScheduleEntry(2, pose.Instances[2], Vector3.UnitX, 3, 1);
        Assert.NotEqual(original.Digest, new NativeSceneDrawSchedule(pose.Document, 0, entries).Digest);
        Assert.NotEqual(original.Digest, Schedule(pose, true).Digest);
        Assert.Equal(Vector3.Zero, original.Entries[1].WorldSphereCenter);
        NativeSceneDrawSchedule.ValidateMatch(original, original.Digest);
        Assert.Throws<ArgumentException>(() => NativeSceneDrawSchedule.ValidateMatch(original, null));
        Assert.Throws<ArgumentException>(() => NativeSceneDrawSchedule.ValidateMatch(null, original.Digest));
        var source = new ThumbnailCacheKey([1, 2, 3]);
        var token = TestContext.Current.CancellationToken;
        Assert.NotEqual(NativeSceneThumbnailIdentity.Create(source, Request(original.Digest), token),
            NativeSceneThumbnailIdentity.Create(source, Request(Schedule(pose, true).Digest), token));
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
            Request(digest, false)));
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
        Assert.Throws<InvalidOperationException>(() =>
            new SceneDrawOrder(pose, maximumBytes: 296, drawSchedule: schedule));
        var order = new SceneDrawOrder(pose, maximumBytes: 297, drawSchedule: schedule);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, order.Indices.Length);
    }

    /// <summary>The source background keeps its cutout/combined-alpha passes, explicit order and ordinary projection.</summary>
    [Fact]
    public void BackgroundPhasePreservesSourceOrderAndNormalProjection()
    {
        var pose = Pose(BackgroundDocument());
        var schedule = BackgroundSchedule(pose);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose);
        var order = new SceneDrawOrder(pose, presentation, drawSchedule: schedule);
        var frame = new CameraFrame(new CameraPose(new Vector3(2, 3, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(20, .1f, 100), 1);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        order.Update(new SceneRenderParameters(frame, Vector3.Zero, Vector3.UnitY, 1, Vector3.Zero),
            presentation, TestContext.Current.CancellationToken);
        Assert.Equal([4, 5, 3, 0, 2, 1], order.Indices.ToArray());
        Assert.Equal(frame.ViewProjection,
            order.GetProjection(3, frame.ViewProjection, SceneSkyProjection.Create(frame)));
        Assert.NotEqual(SceneSkyProjection.Create(frame),
            order.GetProjection(3, frame.ViewProjection, SceneSkyProjection.Create(frame)));
        Assert.Equal(Matrix4x4.CreateTranslation(frame.Pose.Position), presentation.GetWorldCorrection(1));
        Assert.Equal(Matrix4x4.Identity, pose.WorldMatrices.Span[1]);
        Assert.Equal(SceneAlphaMode.Mask, pose.Document.Materials[3].AlphaMode);
        Assert.Equal(new ScenePoseInstance(1, 1, 0, null), pose.Instances[3]);
        Assert.False(order.UsesOpaqueSnapshot(3));
        NativeSceneColorPolicy.ValidateMaterials(NativeSceneColorDomain.DisplaySrgbOpaque, pose, schedule,
            TestContext.Current.CancellationToken);
    }

    /// <summary>The renderer consumes exactly one reset before world draws, including a hidden background.</summary>
    /// <param name="hidden">Whether authored visibility omits every background draw.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackgroundDepthBoundaryRunsOnceBeforeWorld(bool hidden)
    {
        var pose = Pose(BackgroundDocument(hidden: hidden));
        var presentation = ScenePresentationWorkspace.CreateForPose(pose);
        var frame = new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 1);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var order = new SceneDrawOrder(pose, presentation, drawSchedule: BackgroundSchedule(pose));
        order.Update(new SceneRenderParameters(frame, Vector3.Zero, Vector3.UnitY, 1, Vector3.Zero),
            presentation, TestContext.Current.CancellationToken);
        var pending = order.HasBackgroundPhase;
        var boundaries = new List<int>();
        foreach (var instance in order.Indices)
        {
            if (order.TakeBackgroundDepthClear(instance, ref pending))
            {
                boundaries.Add(instance);
            }
        }

        Assert.Equal([0], boundaries);
        Assert.False(pending);
        Assert.Equal(hidden ? 3 : 6, order.Indices.Length);
    }

    /// <summary>Missing or foreign background ordinals cannot silently change complete phase coverage.</summary>
    /// <param name="outsideDomain">Whether the last ordinal is absent rather than omitted.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackgroundCoverageRefusesMissingOrForeignInstance(bool outsideDomain)
    {
        var pose = Pose(BackgroundDocument());
        var entries = BackgroundSchedule(pose).Entries;
        var schedule = new NativeSceneDrawSchedule(pose.Document, 0, entries, outsideDomain ? [3, 4, 6] : [3, 4]);
        Assert.Throws<ArgumentException>(() => NativeSceneDrawOrderAdmission.ValidateSchedule(
            pose, schedule, TestContext.Current.CancellationToken));
    }

    /// <summary>Retained anchors, absent sky identity, billboards and multiple background placements remain unsupported.</summary>
    /// <param name="kind">The independently unsupported presentation requirement.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void BackgroundPresentationRefusesUnprovedSemantics(int kind)
    {
        var pose = Pose(BackgroundDocument(kind));
        var schedule = BackgroundSchedule(pose, kind == 4 ? [0, 3, 4, 5] : [5, 3, 4]);
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateSchedule(
            pose, schedule, TestContext.Current.CancellationToken));
    }

    /// <summary>A cutout-only background needs no fabricated transparent material or entry.</summary>
    [Fact]
    public void BackgroundOnlyCutoutNeedsNoTransparentQueue()
    {
        var original = BackgroundDocument();
        var source = new ModelDocument("test", "cutout", [new SceneDefinition("scene", [0])],
            [new SceneNode("sky", Matrix4x4.Identity, meshIndex: 0, presentation: new SceneNodePresentation(true))],
            [new SceneMesh("cutout", [original.Meshes[1].Primitives[1]])], original.Materials);
        var pose = Pose(source);
        var schedule = new NativeSceneDrawSchedule(source, 0, [], [0]);
        NativeSceneDrawOrderAdmission.ValidateSchedule(pose, schedule, TestContext.Current.CancellationToken);
        NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule, [new NativeScenePrimitiveDrawRoute(0, 0, [])]);
        Assert.Throws<NotSupportedException>(() => NativeSceneDrawOrderAdmission.ValidateRoutes(pose, schedule, []));
        var order = new SceneDrawOrder(pose, drawSchedule: schedule);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
    }

    /// <summary>Phase membership/order is snapshotted into the cache identity while old world-only digests stay unchanged.</summary>
    [Fact]
    public void BackgroundIdentitySnapshotsOrderAndSeparatesCache()
    {
        var pose = Pose(BackgroundDocument());
        int[] indices = [5, 3, 4];
        var schedule = BackgroundSchedule(pose, indices);
        indices[0] = 4;
        Assert.Equal([5, 3, 4], schedule.BackgroundInstanceIndices);
        var reversed = BackgroundSchedule(pose, [3, 5, 4]);
        Assert.NotEqual(schedule.Digest, reversed.Digest);
        var key = new ThumbnailCacheKey([1, 2, 3]);
        Assert.NotEqual(
            NativeSceneThumbnailIdentity.Create(key, Request(schedule.Digest), TestContext.Current.CancellationToken),
            NativeSceneThumbnailIdentity.Create(key, Request(reversed.Digest), TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => BackgroundSchedule(pose, [3, 3, 4]));
        var world = Pose(Document());
        var previous = Schedule(world);
        Assert.Equal(previous.Digest, new NativeSceneDrawSchedule(world.Document, 0, previous.Entries, []).Digest);
        // Six ordering slots at 67 bytes, four transparent declarations at 48, and three background indices at four.
        Assert.Throws<InvalidOperationException>(() =>
            new SceneDrawOrder(pose, maximumBytes: 605, drawSchedule: schedule));
        _ = new SceneDrawOrder(pose, maximumBytes: 606, drawSchedule: schedule);
    }

    /// <summary>Without the new declaration, Bethesda's sky projection and original source ordering stay intact.</summary>
    [Fact]
    public void StockSkyKeepsProjectionOrderAndNoDepthBoundary()
    {
        var pose = Pose(BackgroundDocument());
        var presentation = ScenePresentationWorkspace.CreateForPose(pose);
        var order = new SceneDrawOrder(pose, presentation);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([3, 4, 5, 0, 1, 2], order.Indices.ToArray());
        var camera = Matrix4x4.CreateOrthographic(8, 8, .1f, 100);
        var sky = Matrix4x4.CreatePerspectiveFieldOfView(1, 1, .1f, 32000);
        Assert.Equal(sky, order.GetProjection(3, camera, sky));
        Assert.Equal(camera, order.GetProjection(0, camera, sky));
        var pending = order.HasBackgroundPhase;
        Assert.False(pending);
        Assert.False(order.TakeBackgroundDepthClear(0, ref pending));
    }

    /// <summary>Creates one world mesh and one separate authored background placement.</summary>
    /// <param name="kind">Optional unsupported background presentation for admission tests.</param>
    /// <param name="hidden">Whether the complete background is authored invisible.</param>
    /// <returns>A six-instance static document with exact unchanged source indices.</returns>
    private static ModelDocument BackgroundDocument(int kind = 0, bool hidden = false)
    {
        var world = Document();
        var presentation = kind == 2
            ? null
            : new SceneNodePresentation(true,
                kind == 3 ? SceneBillboardMode.CameraPlane : SceneBillboardMode.None);
        return new ModelDocument("test", "background", [new SceneDefinition("scene", [0, 1])],
            [
                world.Nodes[0], new SceneNode("sky",
                    kind == 1 ? Matrix4x4.CreateTranslation(7, 8, 9) : Matrix4x4.Identity,
                    meshIndex: 1, presentation: presentation) { Visible = !hidden }
            ],
            [
                world.Meshes[0], new SceneMesh("background",
                [
                    world.Meshes[0].Primitives[1],
                    new ScenePrimitive("cutout", world.Meshes[0].Primitives[0].Vertices,
                        world.Meshes[0].Primitives[0].Indices, 3),
                    world.Meshes[0].Primitives[2]
                ])
            ],
            [.. world.Materials, new SceneMaterial("cutout", Vector4.One, alphaMode: SceneAlphaMode.Mask)]);
    }

    /// <summary>Supplies the genuine transparent queue and the independent effective background submission order.</summary>
    /// <param name="pose">The complete original placement domain.</param>
    /// <param name="background">Optional source ordering or an intentionally malformed admission witness.</param>
    /// <returns>The immutable schedule, without changing any material classification.</returns>
    private static NativeSceneDrawSchedule BackgroundSchedule(ScenePoseWorkspace pose,
        IReadOnlyList<int>? background = null)
    {
        return new NativeSceneDrawSchedule(pose.Document, 0,
        [
            new NativeSceneDrawScheduleEntry(1, pose.Instances[1], Vector3.Zero, 0, 0),
            new NativeSceneDrawScheduleEntry(2, pose.Instances[2], new Vector3(20, 0, 0), 0, 1),
            new NativeSceneDrawScheduleEntry(3, pose.Instances[3], Vector3.Zero, 0, 2),
            new NativeSceneDrawScheduleEntry(5, pose.Instances[5], Vector3.Zero, 0, 3)
        ], background ?? [5, 3, 4]);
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
            [
                new SceneMesh("mesh",
                [
                    new ScenePrimitive("opaque", vertices, [0, 1, 2], 0),
                    new ScenePrimitive("alpha", vertices, [0, 1, 2], 1),
                    new ScenePrimitive("additive", vertices, [0, 1, 2], 2)
                ])
            ], materials, [], []);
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
    private static NativeSceneDrawSchedule Schedule(ScenePoseWorkspace pose, bool reverse = false)
    {
        return new NativeSceneDrawSchedule(pose.Document, 0,
        [
            new NativeSceneDrawScheduleEntry(1, pose.Instances[1], Vector3.Zero, 0, reverse ? 1 : 0),
            new NativeSceneDrawScheduleEntry(2, pose.Instances[2], Vector3.Zero, 0, reverse ? 0 : 1)
        ]);
    }

    /// <summary>Creates a camera whose clip volume includes the complete tiny fixture.</summary>
    /// <returns>One coherent opaque render request.</returns>
    private static SceneRenderParameters Camera()
    {
        return new SceneRenderParameters(Matrix4x4.CreateOrthographic(8, 8, -1000, 1000), Vector3.Zero, Vector3.UnitZ,
            Vector3.Zero, -Vector3.UnitZ, 1, Vector3.Zero);
    }

    /// <summary>Creates a cache recipe that explicitly binds the acquired schedule.</summary>
    /// <param name="digest">The immutable expected schedule identity.</param>
    /// <param name="ignoreOutputAlpha">Whether captured output is opaque.</param>
    /// <param name="backgroundAlpha">The opaque clear requirement.</param>
    /// <returns>A fixed camera capture request.</returns>
    private static NativeSceneCaptureRequest Request(string digest, bool ignoreOutputAlpha = true,
        float backgroundAlpha = 1)
    {
        return new NativeSceneCaptureRequest(2, 1, new NativeSceneAppearance(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), Vector3.Zero, Vector3.UnitY, 1, Vector3.One))
        {
            DrawScheduleDigest = digest,
            IgnoreOutputAlpha = ignoreOutputAlpha,
            BackgroundAlpha = backgroundAlpha
        };
    }
}
