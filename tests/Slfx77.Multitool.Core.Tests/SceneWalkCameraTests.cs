using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks continuous posed-geometry collision through the actual shared walk integrator.</summary>
public sealed class SceneWalkCameraTests
{
    /// <summary>Repeated forward movement cannot tunnel through or climb a wall, in different explicit world units.</summary>
    /// <param name="scale">The exact source and camera unit scale.</param>
    [Theory]
    [InlineData(0.01f)]
    [InlineData(1f)]
    [InlineData(100f)]
    public void WalkingStopsAtWallWithoutClimbingOrChangingLens(float scale)
    {
        var token = TestContext.Current.CancellationToken;
        var (_, pose) = Rest(FloorAndWall(scale));
        var body = new SceneWalkBody(2 * scale, 0.5f * scale, 0.5f * scale, 0.2f * scale, 0.001f * scale);
        var collision = new SceneWalkTestCollision(pose, body, 100 * scale, token);
        var camera = Camera(new Vector3(-2, 2, 0) * scale, scale);
        var options = new CameraMotionOptions(Vector3.UnitY, scale, walkSpeed: 40,
            eyeHeight: 2, ceilingHeadroom: 0.2f, stepSettleTolerance: 0.001f);
        var motion = CameraMotion.Create(options, CameraMotionMode.Walk, collision);
        var result = CameraMotion.Advance(camera, motion, default, 0, collision, token);
        for (var frame = 0; frame < 32; frame++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion,
                new CameraMotionInput(Vector3.UnitZ, default), 0.1f, collision, token);
        }

        var final = result.Camera.Pose.Position / scale;
        Assert.InRange(final.X, -0.502f, -0.4999f);
        Assert.InRange(final.Y, 1.9999f, 2.0001f);
        Assert.InRange(Math.Abs(final.Z), 0, 0.0001f);
        Assert.False(result.Motion.IsAirborne);
        Assert.Same(camera.Lens, result.Camera.Lens);
        Assert.Same(camera.Limits, result.Camera.Limits);
        Assert.Equal(new Vector3(-2, 2, 0) * scale, camera.Pose.Position);
    }

    /// <summary>A diagonal command preserves tangential progress after contact rather than stopping both axes.</summary>
    [Fact]
    public void DiagonalWalkSlidesAlongTheWall()
    {
        var token = TestContext.Current.CancellationToken;
        var (_, pose) = Rest(FloorAndWall(1));
        var body = new SceneWalkBody(2, 0.5f, 0.5f, 0.2f, 0.001f);
        var collision = new SceneWalkTestCollision(pose, body, 100, token);
        var camera = Camera(new Vector3(-2, 2, 0), 1);
        var motion = CameraMotion.Create(new CameraMotionOptions(Vector3.UnitY, walkSpeed: 40,
            eyeHeight: 2, ceilingHeadroom: 0.2f), CameraMotionMode.Walk, collision);
        var result = CameraMotion.Advance(camera, motion,
            new CameraMotionInput(new Vector3(1, 0, 1), default), 0.1f, collision, token);

        Assert.InRange(result.Camera.Pose.Position.X, -0.502f, -0.4999f);
        Assert.InRange(result.Camera.Pose.Position.Z, 2.82f, 2.84f);
        Assert.InRange(result.Camera.Pose.Position.Y, 1.9999f, 2.0001f);
        Assert.InRange(Vector3.Distance(camera.Pose.Position, result.Camera.Pose.Position), 0, 4);
    }

    /// <summary>Creates a large floor and a thin wall from literal indexed triangles, without a collision proxy.</summary>
    /// <param name="scale">Document units per fixture unit.</param>
    /// <returns>The original scene document.</returns>
    private static ModelDocument FloorAndWall(float scale)
    {
        Vector3[] positions =
        [
            new(-100, 0, -100), new(100, 0, -100), new(100, 0, 100), new(-100, 0, 100),
            new(0, 0, -100), new(0, 20, -100), new(0, 20, 100), new(0, 0, 100)
        ];
        return Scene([
            new ScenePrimitive("surfaces", positions.Select(position => Vertex(position * scale)),
                [0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7])
        ]);
    }

    /// <summary>Creates a camera facing the literal wall with a retained perspective lens.</summary>
    /// <param name="eye">Initial world eye.</param>
    /// <param name="scale">Explicit fixture unit scale.</param>
    /// <returns>The immutable camera before walking.</returns>
    private static CameraNavigationState Camera(Vector3 eye, float scale)
    {
        return new CameraNavigationState(eye, eye + Vector3.UnitX * (10 * scale), Vector3.UnitY,
            CameraLens.Perspective(1, 0.01f * scale, 1000 * scale),
            new CameraNavigationLimits(0.001 * scale, 1000 * scale, 0.001f * scale, 1000 * scale));
    }
}
