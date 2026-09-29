// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks conservative Direct3D clip rejection and pose-bound reuse without a graphics device.</summary>
public sealed class SceneFrustumCullingTests
{
    /// <summary>All six identity-volume boundaries retain touching geometry and reject separated bounds.</summary>
    /// <param name="plane">Left, right, bottom, top, near or far plane ordinal.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void SixClipPlanesRetainTouchesAndRejectSeparatedBounds(int plane)
    {
        var (touch, outward) = Boundary(plane);
        var volume = new SceneClipVolume(Matrix4x4.Identity);
        Assert.True(volume.MayIntersect(touch, touch));
        var crossing = touch - outward * .125f;
        var outside = touch + outward * .125f;
        Assert.True(volume.MayIntersect(Vector3.Min(crossing, outside), Vector3.Max(crossing, outside)));
        var farther = touch + outward * .25f;
        Assert.False(volume.MayIntersect(Vector3.Min(outside, farther), Vector3.Max(outside, farther)));
        Assert.True(volume.MayIntersect(new Vector3(-.5f, -.5f, .25f), new Vector3(.5f, .5f, .75f)));
    }

    /// <summary>Translated and rotated real cameras use their world-to-clip matrix for both supported projection families.</summary>
    /// <param name="perspective">Whether the camera uses perspective instead of orthographic projection.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualCameraFramesRejectBehindFarAndLateralGeometry(bool perspective)
    {
        var eye = new Vector3(40, -30, 20);
        var camera = new CameraFrame(new CameraPose(eye, -Vector3.UnitX, Vector3.UnitY),
            perspective ? CameraLens.Perspective(MathF.PI / 2, 1, 100) : CameraLens.Orthographic(8, 1, 100), 1);
        var volume = new SceneClipVolume(camera.ViewProjection);
        var center = eye - Vector3.UnitX * 5;
        Assert.True(volume.MayIntersect(center - new Vector3(.1f), center + new Vector3(.1f)));
        var behind = eye + Vector3.UnitX * 5;
        Assert.False(volume.MayIntersect(behind, behind));
        var far = eye - Vector3.UnitX * 150;
        Assert.False(volume.MayIntersect(far, far));
        var lateral = center + camera.Pose.Right * 20;
        Assert.False(volume.MayIntersect(lateral, lateral));
        var touching = center + camera.Pose.Right * (perspective ? 5 : 4);
        Assert.True(volume.MayIntersect(touching, touching));
    }

    /// <summary>Invalid bounds retain the draw, while nonfinite matrices fail at the existing render-parameter admission.</summary>
    [Fact]
    public void NonfiniteReversedAndDegenerateInputsRemainConservative()
    {
        var volume = new SceneClipVolume(Matrix4x4.Identity);
        Assert.True(volume.MayIntersect(new Vector3(float.NaN, 0, 0), Vector3.One));
        Assert.True(volume.MayIntersect(Vector3.Zero, new Vector3(float.PositiveInfinity, 1, 1)));
        Assert.True(volume.MayIntersect(new Vector3(3, 0, 0), new Vector3(2, 1, 1)));
        var invalid = Matrix4x4.Identity;
        invalid.M11 = float.NaN;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneRenderParameters(invalid, Vector3.Zero,
            -Vector3.UnitZ,
            Vector3.Zero, Vector3.UnitZ, 1, Vector3.One));
        invalid.M11 = float.PositiveInfinity;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneRenderParameters(invalid, Vector3.Zero,
            -Vector3.UnitZ,
            Vector3.Zero, Vector3.UnitZ, 1, Vector3.One));
        Assert.True(new SceneClipVolume(default).MayIntersect(new Vector3(100), new Vector3(101)));
    }

    /// <summary>
    ///     Large finite coefficient cancellation retains an interior point without turning distant geometry into an
    ///     unconditional pass.
    /// </summary>
    [Fact]
    public void ExtremeFiniteCancellationDoesNotInventAnOutsideClassification()
    {
        var transform = Matrix4x4.Identity;
        transform.M11 = 1e20f;
        transform.M41 = -1e20f;
        var volume = new SceneClipVolume(transform);
        var interior = new Vector3(1, 0, .5f);
        Assert.True(volume.MayIntersect(interior, interior));
        var clearlyOutside = new Vector3(2, 0, .5f);
        Assert.False(volume.MayIntersect(clearlyOutside, clearlyOutside));
        transform.M11 = float.MaxValue;
        transform.M41 = -float.MaxValue;
        // GPU overflow cannot establish safe rejection, even if double-precision arithmetic could.
        Assert.True(new SceneClipVolume(transform).MayIntersect(clearlyOutside, clearlyOutside));
        var enormousBounds = new SceneClipVolume(Matrix4x4.Identity);
        Assert.True(enormousBounds.MayIntersect(new Vector3(-float.MaxValue), new Vector3(float.MaxValue)));
    }

    /// <summary>
    ///     Pose changes invalidate bounds, camera changes reuse the current pose, and canceled updates retain the prior
    ///     draw order.
    /// </summary>
    [Fact]
    public void AnimatedPoseAndCameraChangesInvalidateOnlyTheirOwnInputs()
    {
        var token = TestContext.Current.CancellationToken;
        var document = AnimatedDocument();
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var order = new SceneDrawOrder(pose);
        evaluator.EvaluateClip(pose, 0, 0, token);
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
        evaluator.EvaluateClip(pose, 0, 1, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            order.Update(Parameters(Camera(0)), cancellationToken: canceled.Token));
        Assert.Equal([0], order.Indices.ToArray());
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(order.Indices.ToArray());
        var version = pose.Version;
        order.Update(Parameters(Camera(100)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(order.Indices.ToArray());
        Assert.Equal(version, pose.Version);
        evaluator.EvaluateClip(pose, 0, 0, token);
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
    }

    /// <summary>Two sample banks may share a local version number while representing different positions.</summary>
    [Fact]
    public void SwitchingEqualVersionPoseBanksDoesNotReuseAnotherBanksBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(AnimatedDocument(), token);
        var inside = evaluator.CreateWorkspace(0, token);
        var outside = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(inside, 0, 0, token);
        evaluator.EvaluateClip(outside, 0, 1, token);
        Assert.Equal(inside.Version, outside.Version);
        var order = new SceneDrawOrder(inside);
        var parameters = Parameters(Camera(0));
        order.Update(parameters, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
        order.SetPose(outside);
        order.Update(parameters, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(order.Indices.ToArray());
        order.SetPose(inside);
        order.Update(parameters, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
    }

    /// <summary>The additional bound cache remains inside the exact per-instance numeric storage admission.</summary>
    [Fact]
    public void ExactDrawStorageBudgetIncludesBothBoundEndpoints()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(AnimatedDocument(), token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.Single(pose.Instances);
        Assert.Throws<InvalidOperationException>(() => new SceneDrawOrder(pose, maximumBytes: 37));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneDrawOrder(pose, maximumBytes: -1));
        var order = new SceneDrawOrder(pose, maximumBytes: 38);
        evaluator.EvaluateRest(pose, token);
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([0], order.Indices.ToArray());
    }

    /// <summary>Only indexed geometry establishes bounds; an unused vertex cannot keep an offscreen triangle submitted.</summary>
    [Fact]
    public void UnreferencedVerticesDoNotExpandBoundsIntoTheView()
    {
        var token = TestContext.Current.CancellationToken;
        var vertices = Triangle().Select(vertex => vertex with { Position = vertex.Position + new Vector3(100, 0, 0) })
            .ToList();
        vertices.Add(new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        var document = new ModelDocument("fixture", "unused vertex", [new SceneDefinition("scene", [0])],
            [new SceneNode("surface", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var order = new SceneDrawOrder(pose);
        order.Update(Parameters(Camera(0)), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(order.Indices.ToArray());
    }

    /// <summary>Offscreen sky, billboard and camera-dependent skins retain their existing explicit presentation path.</summary>
    [Fact]
    public void CameraDependentDrawsRemainWhileOrdinaryOffscreenDrawIsRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var facing = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera);
        var transform = Matrix4x4.CreateTranslation(100, 0, 0);
        var document = new ModelDocument("fixture", "effects", [new SceneDefinition("scene", [0, 1, 2, 3, 4])],
            [
                new SceneNode("sky", transform, meshIndex: 0, presentation: new SceneNodePresentation(true)),
                new SceneNode("billboard", transform, meshIndex: 0) { Billboard = facing },
                new SceneNode("skin", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0),
                new SceneNode("joint", transform) { Billboard = facing },
                new SceneNode("ordinary", transform, meshIndex: 0)
            ],
            [
                new SceneMesh("rigid", [new ScenePrimitive("triangle", Triangle(), [0, 1, 2])]),
                new SceneMesh("skin", [
                    new ScenePrimitive("triangle", Triangle(), [0, 1, 2],
                        skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]))
                ])
            ],
            skins: [new SceneSkin("palette", [3], [Matrix4x4.Identity])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var camera = Camera(0);
        presentation.Update(pose, camera, token);
        var order = new SceneDrawOrder(pose, presentation);
        order.Update(Parameters(camera), presentation, TestContext.Current.CancellationToken);
        Assert.Equal([0, 1, 2], order.Indices.ToArray().Select(index => pose.Instances[index].NodeIndex).ToArray());
    }

    /// <summary>Returns one identity-clip boundary and its outward normal without relying on plane extraction.</summary>
    /// <param name="plane">The six-plane ordinal.</param>
    /// <returns>The analytic touching point and outward direction.</returns>
    private static (Vector3 Touch, Vector3 Outward) Boundary(int plane)
    {
        return plane switch
        {
            0 => (new Vector3(-1, 0, .5f), -Vector3.UnitX),
            1 => (new Vector3(1, 0, .5f), Vector3.UnitX),
            2 => (new Vector3(0, -1, .5f), -Vector3.UnitY),
            3 => (new Vector3(0, 1, .5f), Vector3.UnitY),
            4 => (Vector3.Zero, -Vector3.UnitZ),
            _ => (Vector3.UnitZ, Vector3.UnitZ)
        };
    }

    /// <summary>Builds a finite triangle moved completely outside the view by an absolute translation clip.</summary>
    /// <returns>The immutable source used to distinguish pose identity and version invalidation.</returns>
    private static ModelDocument AnimatedDocument()
    {
        return new ModelDocument("fixture", "moving draw", [new SceneDefinition("scene", [0])],
            [new SceneNode("moving", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", Triangle(), [0, 1, 2])])],
            animations:
            [
                new SceneAnimation("move", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 100, 0, 0])])
            ]);
    }

    /// <summary>Creates the same small finite referenced triangle for all draw-bound fixtures.</summary>
    /// <returns>Three unchanged source vertices with unit normals.</returns>
    private static SceneVertex[] Triangle()
    {
        return
        [
            new SceneVertex(new Vector3(-.25f, -.25f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(new Vector3(.25f, -.25f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(new Vector3(0, .25f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Creates a real orthographic camera with four-unit lateral coverage centered at the requested X coordinate.</summary>
    /// <param name="x">The camera and view-center X coordinate.</param>
    /// <returns>A coherent frame for native draw ordering.</returns>
    private static CameraFrame Camera(float x)
    {
        return new CameraFrame(new CameraPose(new Vector3(x, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, .1f, 100), 1);
    }

    /// <summary>Supplies the actual camera clip matrix with unrelated constant lighting.</summary>
    /// <param name="camera">The coherent view used for culling and transparent ordering.</param>
    /// <returns>The native frame parameters.</returns>
    private static SceneRenderParameters Parameters(CameraFrame camera)
    {
        return new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.One);
    }
}
