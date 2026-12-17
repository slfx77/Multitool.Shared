using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises background ordering and camera-dependent draw depths through real scene samples.</summary>
public sealed class ScenePresentationRenderingTests
{
    /// <summary>Source instance identities after background and corrected transparent-depth ordering.</summary>
    private static readonly int[] ExpectedDrawOrder = [2, 0, 1];

    /// <summary>Absolute positions covering forward playback, reseeking and the cycle endpoint.</summary>
    private static readonly float[] FlipbookSampleTimes = [0, 0.75f, 0, 1];

    /// <summary>Authored background projection keeps infinite far and signed-axis orientation without stretching.</summary>
    /// <param name="perspective">Whether the world camera uses an infinite perspective lens.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthoredBackgroundRetainsCropAndOrientation(bool perspective)
    {
        var lens = perspective
            ? CameraLens.AuthoredPerspective(1, .1, null, 2)
            : CameraLens.AuthoredOrthographic(-4, 2, 0, 100);
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY), lens, 1);
        var sky = SceneSkyProjection.Create(camera);
        Assert.Equal(camera.ProjectionReversesOrientation, sky.M11 < 0 != sky.M22 < 0);
        Assert.InRange(Math.Abs(Math.Abs(sky.M11) - Math.Abs(sky.M22)), 0, .00001f);
        if (perspective)
        {
            Assert.Equal(camera.ViewProjection, sky);
        }

        var near = Clip(new Vector3(1, 1, -10), sky);
        var far = Clip(new Vector3(2, 2, -20), sky);
        Assert.InRange(Vector2.Distance(near, far), 0, .00001f);
    }

    /// <summary>A valid cropped world camera does not fail because an intermediate sky aspect exceeds Float32.</summary>
    [Fact]
    public void ExtremeAuthoredExtentsRetainRepresentableCroppedBackground()
    {
        var camera = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.AuthoredOrthographic(1e20, 1e-20, 0, 100), 1);
        var sky = SceneSkyProjection.Create(camera);
        Assert.InRange(sky.M11, 1.7f, 1.8f);
        Assert.Equal(sky.M11, sky.M22);
    }

    /// <summary>Background order is stable and blended world ordering uses the billboard's rendered orientation.</summary>
    /// <param name="typed">Whether the source declares a typed node-axis turn instead of the legacy Y-axis policy.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkyPrecedesWorldAndBillboardDepthUsesPresentedPositions(bool typed)
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(4, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var document = new ModelDocument("fixture", "view effects", [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: typed ? null : new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
                {
                    Billboard = typed
                        ? new SceneBillboard(SceneBillboardAim.CameraPosition, Vector3.UnitY, false,
                            Vector3.Zero, Vector3.Zero, null, Vector3.UnitZ, Vector3.UnitY, null,
                            SceneBillboardAxisFrame.Node)
                        : null
                },
                new SceneNode("world", Matrix4x4.CreateTranslation(-1, 0, 0), meshIndex: 0),
                new SceneNode("sky root", Matrix4x4.Identity, [3], presentation: new SceneNodePresentation(true)),
                new SceneNode("sky child", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [new SceneMaterial("alpha", Vector4.One, alphaMode: SceneAlphaMode.Blend, unlit: true)], [], []);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var camera = new CameraFrame(new CameraPose(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, 0.1f, 100), 1);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, camera, token);
        var order = new SceneDrawOrder(pose, presentation);
        order.Update(new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero), presentation,
            TestContext.Current.CancellationToken);
        Assert.Equal(ExpectedDrawOrder, order.Indices.ToArray());
    }

    /// <summary>Orthographic world navigation retains perspective sky rays, including camera roll and translation.</summary>
    [Fact]
    public void OrthographicWorldUsesPerspectiveBackground()
    {
        var eye = new Vector3(30, 40, 50);
        var camera = new CameraFrame(new CameraPose(eye, -Vector3.UnitZ, Vector3.UnitX),
            CameraLens.Orthographic(50, 0.1f, 100), 1.5f);
        var projection = SceneSkyProjection.Create(camera);
        var near = Clip(eye + new Vector3(2, 1, -10), projection);
        var far = Clip(eye + new Vector3(4, 2, -20), projection);
        Assert.InRange(Vector2.Distance(near, far), 0, 0.00001f);
        Assert.True(near.X < 0);
        Assert.True(near.Y > 0);
        var movedEye = eye + new Vector3(200, -50, 75);
        var movedCamera = new CameraFrame(new CameraPose(movedEye, camera.Pose.Forward, camera.Pose.Up),
            camera.Lens, camera.AspectRatio);
        var moved = Clip(movedEye + new Vector3(2, 1, -10), SceneSkyProjection.Create(movedCamera));
        Assert.InRange(Vector2.Distance(near, moved), 0, 0.00002f);
    }

    /// <summary>Playback and reseeking reuse draw storage while omitting every hidden frame's descendants.</summary>
    [Fact]
    public void FlipbookDrawsFollowThePublishedSceneClock()
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var document = new ModelDocument("fixture", "frames", [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("world", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("first frame", Matrix4x4.Identity, [3],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("pickup", 0, 2, 1))),
                new SceneNode("second frame", Matrix4x4.Identity, [4],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("pickup", 1, 2, 1))),
                new SceneNode("first child", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("second child", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("triangle", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])],
            animations: [new SceneAnimation("pickup", [], durationSeconds: 1)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, 0.1f, 100), 1);
        var parameters = new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
        var order = new SceneDrawOrder(pose, presentation);
        foreach (var time in FlipbookSampleTimes)
        {
            evaluator.EvaluateClip(pose, 0, time, token);
            presentation.Update(pose, camera, token);
            order.Update(parameters, presentation, TestContext.Current.CancellationToken);
            Assert.Equal(2, order.Indices.Length);
            Assert.Equal(0, order.Indices[0]);
            Assert.Equal(time == 0.75f ? 2 : 1, order.Indices[1]);
        }
    }

    /// <summary>Converts one finite in-front world point into normalized clip coordinates.</summary>
    /// <param name="point">A point strictly in front of the supplied camera.</param>
    /// <param name="matrix">The actual row-vector projection used by the background draw.</param>
    /// <returns>The divided X/Y coordinates without changing source position.</returns>
    private static Vector2 Clip(Vector3 point, Matrix4x4 matrix)
    {
        var value = Vector4.Transform(new Vector4(point, 1), matrix);
        Assert.True(value.W > 0);
        return new Vector2(value.X / value.W, value.Y / value.W);
    }
}
