using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Pins the draw order that makes transparency look right, which nothing tested before.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="SceneDrawOrder" /> is a comparer, so every property it claims is checkable
///         without a device: opaque and masked draws keep their source order, blended draws follow in
///         decreasing camera depth, and the source index breaks ties so the same scene and camera
///         always produce the same sequence. These are the rules a painter's-algorithm renderer
///         depends on, and getting any of them subtly wrong produces a picture that is merely wrong
///         rather than broken — which is exactly the kind of regression a suite has to catch.
///     </para>
///     <para>
///         The poses here come from the real <see cref="ScenePoseEvaluator" /> rather than a stand-in,
///         so the world positions the ordering reads are the ones the renderer would read.
///     </para>
/// </remarks>
public sealed class SceneDrawOrderTests
{
    /// <summary>Builds a scene of unit quads, one per requested placement, at the given depths.</summary>
    /// <param name="depths">One Z position per primitive, in source order.</param>
    /// <param name="blended">Which primitives take a blended material; the rest are opaque.</param>
    /// <returns>A document whose single scene places every primitive on one node.</returns>
    private static ModelDocument Scene(float[] depths, params int[] blended)
    {
        var blendedSet = blended.ToHashSet();
        var materials = new List<SceneMaterial>
        {
            new("opaque", Vector4.One),
            new("blended", new Vector4(1f, 1f, 1f, 0.5f), null, SceneAlphaMode.Blend)
        };

        var primitives = new List<ScenePrimitive>();
        for (var index = 0; index < depths.Length; index++)
        {
            // A triangle whose three corners sit at one Z, so its bounds center is exactly that Z.
            var z = depths[index];
            SceneVertex[] vertices =
            [
                new(new Vector3(0f, 0f, z), Vector3.UnitY, Vector4.One, Vector2.Zero),
                new(new Vector3(1f, 0f, z), Vector3.UnitY, Vector4.One, Vector2.Zero),
                new(new Vector3(0f, 1f, z), Vector3.UnitY, Vector4.One, Vector2.Zero)
            ];
            primitives.Add(new ScenePrimitive($"p{index}", vertices, [0, 1, 2],
                blendedSet.Contains(index) ? 1 : 0));
        }

        return new ModelDocument("test", "draw-order", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", primitives)], materials, [], []);
    }

    /// <summary>Evaluates the rest pose for a document's only scene.</summary>
    private static ScenePoseWorkspace Posed(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var workspace = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(workspace, token);
        return workspace;
    }

    /// <summary>A camera on the Z axis looking along it, by default toward increasing Z.</summary>
    /// <param name="eyeZ">Where to place the eye along Z.</param>
    /// <param name="forwardZ">Which way it faces: +1 toward increasing Z, -1 toward decreasing.</param>
    private static SceneRenderParameters Camera(float eyeZ = 0f, float forwardZ = 1f)
    {
        var eye = new Vector3(0f, 0f, eyeZ);
        // This ordering fixture admits geometry on both sides of the eye. Visibility is covered
        // separately; reversing/advancing the eye must not remove the depths being compared here.
        var view = Matrix4x4.CreateLookAt(eye, eye + new Vector3(0, 0, forwardZ), Vector3.UnitY);
        var projection = Matrix4x4.CreateOrthographic(8, 8, -1000, 1000);
        return new SceneRenderParameters(view * projection, eye,
            new Vector3(0f, 0f, forwardZ), Vector3.Zero, -Vector3.UnitZ, 1f, Vector3.Zero);
    }

    /// <summary>Runs the ordering for one scene and camera and returns the resulting index sequence.</summary>
    private static int[] Order(ModelDocument document, SceneRenderParameters camera)
    {
        var order = new SceneDrawOrder(Posed(document));
        order.Update(camera, cancellationToken: TestContext.Current.CancellationToken);
        return order.Indices.ToArray();
    }

    /// <summary>Opaque placements preserve authored order even when their depths are deliberately unsorted.</summary>
    [Fact]
    public void OpaqueDrawsKeepTheirSourceOrderWhateverTheirDepth()
    {
        // Opaque geometry is resolved by the depth buffer, so reordering it would only cost overdraw
        // determinism. Depths here descend deliberately: an implementation that sorted everything by
        // distance would reverse this and be caught.
        Assert.Equal([0, 1, 2, 3], Order(Scene([9f, 1f, 7f, 3f]), Camera()));
    }

    /// <summary>Opaque placements precede blended placements, whose depths then determine their order.</summary>
    [Fact]
    public void EveryBlendedDrawFollowsEveryOpaqueOne()
    {
        // The blended draws are the two nearest to the camera. A comparer that ranked purely on
        // depth would place them first and blend them against an unpainted background.
        var order = Order(Scene([10f, 1f, 20f, 2f], 1, 3), Camera());

        Assert.Equal([0, 2], order[..2]);
        Assert.Equal([3, 1], order[2..]);
    }

    /// <summary>A near transmissive surface waits for a later-authored opaque background to populate the snapshot.</summary>
    [Fact]
    public void OpaqueBackgroundPrecedesNearTransmissionDespiteSourceOrder()
    {
        var document = TransmissionScene(
            (1, SceneAlphaMode.Opaque, 0.75f, false),
            (20, SceneAlphaMode.Opaque, 0, false));

        Assert.Equal([1, 0], Order(document, Camera()));
    }

    /// <summary>
    ///     Masked backgrounds enter the opaque snapshot; masked transmission follows it before ordinary transparency and
    ///     effects.
    /// </summary>
    [Fact]
    public void MaskedTransmissionRetainsCoverageWithinTheTransmissionPass()
    {
        var document = TransmissionScene(
            (80, SceneAlphaMode.Blend, 0.5f, false),
            (3, SceneAlphaMode.Opaque, 0.5f, false),
            (40, SceneAlphaMode.Mask, 0, false),
            (10, SceneAlphaMode.Mask, 0.5f, false),
            (100, SceneAlphaMode.Additive, 0, false),
            (7, SceneAlphaMode.Opaque, 0, false));

        Assert.Equal([2, 5, 3, 1, 0, 4], Order(document, Camera()));
    }

    /// <summary>Camera reversal reorders transmissive surfaces by depth while preserving source identity for coplanar ties.</summary>
    [Fact]
    public void TransmissionTiesStayStableAcrossCameraReversal()
    {
        var pose = Posed(TransmissionScene(
            (4, SceneAlphaMode.Opaque, 1, false),
            (8, SceneAlphaMode.Mask, 0.5f, false),
            (4, SceneAlphaMode.Mask, 0.25f, false)));
        var order = new SceneDrawOrder(pose);
        var version = pose.Version;

        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0, 2], order.Indices.ToArray());
        order.Update(Camera(forwardZ: -1), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0, 2, 1], order.Indices.ToArray());
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([1, 0, 2], order.Indices.ToArray());
        Assert.Equal(version, pose.Version);
    }

    /// <summary>Sky retains its authored background order before opaque geometry and the world transmission pass.</summary>
    [Fact]
    public void SkyIsCompleteBeforeWorldTransmission()
    {
        var document = TransmissionScene(
            (1, SceneAlphaMode.Opaque, 0.75f, false),
            (90, SceneAlphaMode.Blend, 0, true),
            (20, SceneAlphaMode.Opaque, 0, false),
            (40, SceneAlphaMode.Opaque, 0, true));
        var pose = Posed(document);
        var token = TestContext.Current.CancellationToken;
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(8, 0.1f, 100), 1);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, camera, token);
        var order = new SceneDrawOrder(pose, presentation);

        order.Update(new SceneRenderParameters(camera, Vector3.Zero, -Vector3.UnitZ, 1, Vector3.Zero),
            presentation, token);

        Assert.Equal([1, 3, 2, 0], order.Indices.ToArray());
    }

    /// <summary>Reuses the original triangle fixture with independent PBR and sky declarations per placement.</summary>
    /// <param name="draws">Depth, alpha coverage, transmission fraction and background identity in authored order.</param>
    /// <returns>A scene whose rendered placements retain separate source identities despite identical mesh labels.</returns>
    private static ModelDocument TransmissionScene(
        params (float Z, SceneAlphaMode Alpha, float Factor, bool Sky)[] draws)
    {
        var geometry = Scene(draws.Select(static draw => draw.Z).ToArray()).Meshes[0].Primitives;
        var materials = new List<SceneMaterial>();
        var meshes = new List<SceneMesh>();
        var nodes = new List<SceneNode>();
        for (var index = 0; index < draws.Length; index++)
        {
            var draw = draws[index];
            var primitive = geometry[index];
            materials.Add(new SceneMaterial("surface", Vector4.One, alphaMode: draw.Alpha, unlit: false)
            {
                LightingModel = SceneLightingModel.MetallicRoughness,
                TransmissionFactor = draw.Factor
            });
            meshes.Add(new SceneMesh("mesh",
                [new ScenePrimitive(primitive.Name, primitive.Vertices, primitive.Indices, index)]));
            nodes.Add(new SceneNode("placement", Matrix4x4.Identity, meshIndex: index,
                presentation: draw.Sky ? new SceneNodePresentation(true) : null));
        }

        return new ModelDocument("test", "transmission order",
            [new SceneDefinition("scene", Enumerable.Range(0, draws.Length))], nodes, meshes, materials);
    }

    /// <summary>Blended placements sort from greatest to least camera depth.</summary>
    [Fact]
    public void BlendedDrawsGoFarthestFirst()
    {
        // Painter's algorithm: the far surface must already be in the target before a nearer
        // translucent one blends over it. Ascending order would invert every transparency.
        Assert.Equal([2, 0, 1], Order(Scene([5f, 1f, 9f], 0, 1, 2), Camera()));
    }

    /// <summary>Equal-depth blended placements retain deterministic source order.</summary>
    [Fact]
    public void BlendedDrawsAtOneDepthFallBackToSourceOrder()
    {
        // Without a deterministic tie-break the sequence for coplanar transparencies would depend on
        // the sort's internal behaviour, so the same scene and camera could draw differently twice.
        Assert.Equal([0, 1, 2], Order(Scene([4f, 4f, 4f], 0, 1, 2), Camera()));
    }

    /// <summary>Reversing the view direction reverses the depth order of the two blended placements.</summary>
    [Fact]
    public void TurningTheCameraAroundReversesTheBlendedOrder()
    {
        // Depth is measured along the view direction, so which translucent surface is "behind" the
        // other is a property of where the camera looks, not of the scene's coordinates.
        var scene = Scene([1f, 9f], 0, 1);

        Assert.Equal([1, 0], Order(scene, Camera(forwardZ: 1f)));
        Assert.Equal([0, 1], Order(scene, Camera(forwardZ: -1f)));
    }

    /// <summary>Eye translation along a fixed view direction preserves the relative order of retained blended placements.</summary>
    [Fact]
    public void SlidingTheEyeAlongTheViewDirectionDoesNotReorderAnything()
    {
        // Worth pinning because it is easy to assume otherwise: moving the eye subtracts the same
        // constant from every depth, so it cannot change their relative order. Only turning can.
        // A renderer that re-sorted on every camera translation would be doing wasted work, and one
        // that expected translation to reorder would be wrong about what it is looking at.
        var scene = Scene([1f, 9f], 0, 1);

        Assert.Equal([1, 0], Order(scene, Camera(-100f)));
        Assert.Equal([1, 0], Order(scene, Camera()));
        Assert.Equal([1, 0], Order(scene, Camera(5f)));
        Assert.Equal([1, 0], Order(scene, Camera(100f)));
    }

    /// <summary>Extreme finite placement depths remain distinguishable instead of overflowing into a source-order tie.</summary>
    [Fact]
    public void FarApartDrawsStillSortByDepthRatherThanCollapsingToATie()
    {
        // The implementation widens to double before halving and subtracting the eye, and says in a
        // comment that it does so to stay finite at extremes. This is that claim, exercised so that
        // removing the widening actually changes the answer.
        //
        // Both bounds centres are computed as (min + max) * 0.5. At 2e38 and 3e38 that intermediate
        // sum is 4e38 and 6e38, and float tops out near 3.4e38, so in float BOTH collapse to
        // infinity, compare equal, and fall through to the index tie-break - which silently draws
        // the nearer translucent surface first. In double both stay finite and the farther one
        // correctly leads. The nearer draw is placed FIRST in source order on purpose: if it were
        // second, the tie-break would coincide with the correct answer and hide the defect.
        var order = Order(Scene([2e38f, 3e38f], 0, 1),
            // A finite matrix maps the intended extreme depths to approximately .4 and .6.
            new SceneRenderParameters(Matrix4x4.CreateScale(1, 1, 2e-39f), new Vector3(0f, 0f, -3e38f),
                Vector3.UnitZ, Vector3.Zero, -Vector3.UnitZ, 1f, Vector3.Zero));

        Assert.Equal([1, 0], order);
    }

    /// <summary>Ordering an unevaluated pose fails with the published-pose diagnostic.</summary>
    [Fact]
    public void UpdatingBeforeAPoseIsPublishedIsRefused()
    {
        var document = Scene([1f]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var order = new SceneDrawOrder(evaluator.CreateWorkspace(0, token));

        Assert.Contains("published scene pose",
            Assert.Throws<InvalidOperationException>(() =>
                order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken)).Message,
            StringComparison.Ordinal);
    }

    /// <summary>Ordering storage accepts a second evaluated workspace over the same document and scene.</summary>
    [Fact]
    public void AnotherPoseOfTheSameSceneIsAccepted()
    {
        // Two workspaces over one document is the double-buffered case this exists for: the ordering
        // storage is reused across sample pairs rather than reallocated every frame.
        var document = Scene([5f, 1f], 0, 1);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var first = evaluator.CreateWorkspace(0, token);
        var second = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(first, token);
        evaluator.EvaluateRest(second, token);

        var order = new SceneDrawOrder(first);
        order.SetPose(second);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([0, 1], order.Indices.ToArray());
    }

    /// <summary>A structurally similar replacement document fails the exact-source-scene identity check.</summary>
    [Fact]
    public void APoseFromADifferentDocumentIsRefused()
    {
        // Accepting one would index the new document's meshes with the old document's placements,
        // which is a silent wrong picture rather than a crash.
        var order = new SceneDrawOrder(Posed(Scene([1f, 2f])));

        Assert.Contains("same exact source scene",
            Assert.Throws<ArgumentException>(() => order.SetPose(Posed(Scene([1f, 2f])))).Message,
            StringComparison.Ordinal);
    }

    /// <summary>A replacement fixture with fewer placements is rejected by the ordering owner.</summary>
    [Fact]
    public void APoseWithADifferentPlacementCountIsRefused()
    {
        var order = new SceneDrawOrder(Posed(Scene([1f, 2f, 3f])));

        Assert.Throws<ArgumentException>(() => order.SetPose(Posed(Scene([1f, 2f]))));
    }

    /// <summary>Selecting the existing workspace again preserves the single-placement ordering result.</summary>
    [Fact]
    public void SettingTheSamePoseTwiceIsANoOp()
    {
        var workspace = Posed(Scene([1f]));
        var order = new SceneDrawOrder(workspace);

        order.SetPose(workspace);
        order.Update(Camera(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([0], order.Indices.ToArray());
    }
}
