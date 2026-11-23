// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Walks a terrain composed with real sampled geometry: the terrain node is left out of the production surface query
///     and walked as a ground source, a mesh wall stands on it, and a ceiling slab hangs over it.
/// </summary>
/// <remarks>
///     Fixture (Y up, Z across): the terrain node is flat at 0 up to x = 2, rises on a 3:1 ramp (about 72 degrees) to 6
///     at x = 4 and stays at 6 to x = 20; the wall node stands on it at x = 8 from 6 to 20; the ceiling node is a slab at
///     9 over x = 10 to 14. The body stands its eye 1.6 above the feet with a 0.4 step, a 0.3 radius, 0.2 above the eye
///     and a 0.01 retreat. The near miss is the same geometry walked whole, terrain included, as a view without a ground
///     collision walks it.
/// </remarks>
public sealed class GroundCompositionWalkTests
{
    private static readonly SceneWalkBody Body = new(1.6f, .4f, .3f, .2f, .01f);

    /// <summary>
    ///     A steep terrain slope never blocks a composed walk, which it does when walked as geometry; the terrain lifts the
    ///     walker onto the slope far above the step; and the mesh wall standing on the terrain stops the walker.
    /// </summary>
    [Fact]
    public void ASteepTerrainSlopeNeverBlocksWhileAMeshWallOnItDoes()
    {
        var token = TestContext.Current.CancellationToken;
        var (whole, geometry, terrain, composite) = Fixture(token);
        var foot = new Vector3(1.5f, 1.6f, 0);
        var blocked = whole.ResolveHorizontal(foot, new Vector3(2, 0, 0), Vector3.UnitY, token);
        Assert.InRange(blocked.X, 0, .5f);
        Near(new Vector3(2, 0, 0), composite.ResolveHorizontal(foot, new Vector3(2, 0, 0), Vector3.UnitY, token));

        var slope = new Vector3(3.5f, 1.6f, 0);
        Assert.Null(geometry.SampleGround(slope, Vector3.UnitY, token));
        Assert.Equal(4.5f, composite.SampleGround(slope, Vector3.UnitY, token));

        // The wall's face is at x = 8: the body's 0.3 radius and 0.01 retreat stop the eye at 7.69.
        var plateau = new Vector3(6, 7.6f, 0);
        Near(new Vector3(1.69f, 0, 0),
            composite.ResolveHorizontal(plateau, new Vector3(4, 0, 0), Vector3.UnitY, token));
        Assert.Equal(0, terrain.HorizontalQueries);
    }

    /// <summary>Ceilings come from the geometry; the floor under them from the terrain.</summary>
    /// <remarks>Control: the terrain fixture reports a ceiling 0.01 above the eye, which a wrong composition would return.</remarks>
    [Fact]
    public void CeilingsComeFromTheGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var (_, _, terrain, composite) = Fixture(token);
        var eye = new Vector3(12, 7.6f, 0);
        var ceiling = composite.SampleCeiling(eye, Vector3.UnitY, token);
        Assert.NotNull(ceiling);
        Assert.InRange(ceiling.Value, 8.9999f, 9.0001f);
        Assert.Equal(6f, composite.SampleGround(eye, Vector3.UnitY, token));
        Assert.Equal(0, terrain.CeilingQueries);
    }

    /// <summary>
    ///     Walking forward through the shared integrator, the composed walker climbs the ramp onto the plateau and stops at
    ///     the wall, standing 1.6 above the plateau.
    /// </summary>
    /// <remarks>
    ///     Controls: the whole geometry stops the walker at the ramp's foot (x about 1.82, still at 1.6), and a ground
    ///     source bounded by the step window, as the geometry's support is, would leave it at 1.6 inside the hill: each
    ///     frame rises 1.5, more than the 0.4 step.
    /// </remarks>
    [Fact]
    public void AComposedWalkClimbsTheSteepTerrainAndStopsAtTheWall()
    {
        var token = TestContext.Current.CancellationToken;
        var (whole, _, terrain, composite) = Fixture(token);
        var composed = Walk(composite, token);
        Assert.InRange(composed.X, 7.689f, 7.691f);
        Assert.InRange(composed.Y, 7.5999f, 7.6001f);
        Assert.Equal(0, terrain.HorizontalQueries);
        Assert.Equal(0, terrain.CeilingQueries);

        var walled = Walk(whole, token);
        Assert.InRange(walled.X, 1.82f, 1.83f);
        Assert.InRange(walled.Y, 1.5999f, 1.6001f);
    }

    /// <summary>
    ///     Where the ground source has no ground, the composed walk is the geometry walk, frame by frame and to the bit.
    /// </summary>
    [Fact]
    public void WhereTheGroundSourceIsSilentTheGeometryWalkIsUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var (whole, _, _, _) = Fixture(token);
        var silent = new CompositeCameraCollisionProvider(new CameraMotionTestCollision { Ground = null }, whole, Body);
        var alone = Frames(whole, token);
        var composed = Frames(silent, token);
        Assert.Equal(alone, composed);
    }

    /// <summary>Walks 40 frames of 0.025 s forward along +X at 20 units a second from x = 0 and returns the final eye.</summary>
    /// <param name="collision">The collision to walk.</param>
    /// <param name="token">Test cancellation.</param>
    /// <returns>The final eye.</returns>
    private static Vector3 Walk(ICameraCollisionProvider collision, CancellationToken token)
    {
        return Frames(collision, token)[^1];
    }

    /// <summary>Walks 40 frames of 0.025 s forward along +X at 20 units a second from x = 0, seated first.</summary>
    /// <param name="collision">The collision to walk.</param>
    /// <param name="token">Test cancellation.</param>
    /// <returns>The eye after the seating and after every frame.</returns>
    private static Vector3[] Frames(ICameraCollisionProvider collision, CancellationToken token)
    {
        var options = new CameraMotionOptions(Vector3.UnitY, walkSpeed: 20, eyeHeight: 1.6f, ceilingHeadroom: .2f,
            stepSmoothingRate: 1_000_000, fallThreshold: .5f);
        var eye = new Vector3(0, 1.6f, 0);
        var camera = new CameraNavigationState(eye, eye + Vector3.UnitX * 10, Vector3.UnitY,
            CameraLens.Perspective(1, .01f, 1000), new CameraNavigationLimits(.001, 1000, .001f, 1000));
        var motion = CameraMotion.Create(options, CameraMotionMode.Walk, collision);
        var result = CameraMotion.Advance(camera, motion, default, 0, collision, token);
        var frames = new Vector3[41];
        frames[0] = result.Camera.Pose.Position;
        for (var frame = 1; frame < frames.Length; frame++)
        {
            result = CameraMotion.Advance(result.Camera, result.Motion, new CameraMotionInput(Vector3.UnitZ, default),
                .025f, collision, token);
            frames[frame] = result.Camera.Pose.Position;
        }

        return frames;
    }

    /// <summary>
    ///     Builds the fixture: the whole geometry, the geometry without the terrain node, the analytic terrain and their
    ///     composition.
    /// </summary>
    /// <param name="token">Test cancellation.</param>
    /// <returns>The four collisions.</returns>
    private static (SceneWalkTestCollision Whole, SceneWalkTestCollision Geometry, SceneWalkTestTerrain Terrain,
        CompositeCameraCollisionProvider Composite) Fixture(CancellationToken token)
    {
        var (_, pose) = Rest(Document());
        var whole = new SceneWalkTestCollision(pose, Body, 100, token);
        var geometry = new SceneWalkTestCollision(pose, Body, 100, static node => node != 0, token);
        var terrain = new SceneWalkTestTerrain();
        return (whole, geometry, terrain, new CompositeCameraCollisionProvider(terrain, geometry, Body));
    }

    /// <summary>Creates the three-node scene: terrain, wall and ceiling, each its own node and mesh.</summary>
    /// <returns>The document.</returns>
    private static ModelDocument Document()
    {
        var terrain = new ScenePrimitive("terrain",
            [
                Vertex(new Vector3(-10, 0, -10)), Vertex(new Vector3(2, 0, -10)), Vertex(new Vector3(2, 0, 10)),
                Vertex(new Vector3(-10, 0, 10)), Vertex(new Vector3(4, 6, -10)), Vertex(new Vector3(4, 6, 10)),
                Vertex(new Vector3(20, 6, -10)), Vertex(new Vector3(20, 6, 10))
            ],
            [0, 1, 2, 0, 2, 3, 1, 4, 5, 1, 5, 2, 4, 6, 7, 4, 7, 5]);
        return new ModelDocument("fixture", "ground composition",
            [new SceneDefinition("scene", [0, 1, 2])],
            [
                new SceneNode("terrain", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("wall", Matrix4x4.Identity, meshIndex: 1),
                new SceneNode("ceiling", Matrix4x4.Identity, meshIndex: 2)
            ],
            [
                new SceneMesh("terrain", [terrain]),
                new SceneMesh("wall",
                [
                    Quad(new Vector3(8, 6, -10), new Vector3(8, 20, -10), new Vector3(8, 20, 10), new Vector3(8, 6, 10))
                ]),
                new SceneMesh("ceiling",
                [
                    Quad(new Vector3(10, 9, -10), new Vector3(14, 9, -10), new Vector3(14, 9, 10),
                        new Vector3(10, 9, 10))
                ])
            ]);
    }

    /// <summary>Preserves four literal corners as two indexed triangles with a shared diagonal.</summary>
    /// <param name="a">The first corner.</param>
    /// <param name="b">The second corner.</param>
    /// <param name="c">The third corner.</param>
    /// <param name="d">The fourth corner.</param>
    /// <returns>The primitive.</returns>
    private static ScenePrimitive Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        return new ScenePrimitive("surface", [Vertex(a), Vertex(b), Vertex(c), Vertex(d)], [0, 1, 2, 0, 2, 3]);
    }

    /// <summary>Compares geometry within an explicit tolerance.</summary>
    /// <param name="expected">The expected vector.</param>
    /// <param name="actual">The actual vector.</param>
    /// <param name="tolerance">The largest admitted distance.</param>
    private static void Near(Vector3 expected, Vector3 actual, float tolerance = .0001f)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, tolerance);
    }
}
