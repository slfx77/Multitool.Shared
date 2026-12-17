using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks continuous walk sweeps against actual indexed, sampled geometry and explicit body dimensions.</summary>
public sealed class SceneWalkCollisionTests
{
    /// <summary>The full segment is swept even when its endpoint lies far beyond a zero-thickness wall.</summary>
    /// <param name="distance">Requested horizontal travel in document units.</param>
    [Theory]
    [InlineData(10f)]
    [InlineData(1000000f)]
    public void DirectAndHighSpeedMovesStopBeforeWall(float distance)
    {
        var (_, pose) = Rest(Document([Wall(5)]));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var before = pose.GetWorldPositions(0).ToArray();
        var move = query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), new Vector3(distance, 0, 0), Vector3.UnitY,
            Body(), TestContext.Current.CancellationToken);
        Near(new Vector3(4.69f, 0, 0), move);
        Assert.Equal(before, pose.GetWorldPositions(0).ToArray());
        Assert.True(LengthSquared(move) <= (double)distance * distance);
    }

    /// <summary>The component tangent to a contacted wall survives while the remaining inward component is removed.</summary>
    [Fact]
    public void DiagonalMovementSlidesAlongWall()
    {
        var (_, pose) = Rest(Document([Wall(5)]));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var requested = new Vector3(10, 0, 4);
        var move = query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), requested, Vector3.UnitY, Body(),
            TestContext.Current.CancellationToken);
        Assert.InRange(move.X, 4.68f, 4.7f);
        Assert.InRange(move.Z, 3.98f, 4f);
        Assert.Equal(0, move.Y);
        Assert.True(LengthSquared(move) <= LengthSquared(requested));
    }

    /// <summary>A short wall endpoint still constrains a circular footprint whose center misses the segment itself.</summary>
    [Fact]
    public void EndpointSweepDetectsGrazingBodyAndDeflectsOutward()
    {
        var (_, pose) = Rest(Document([Wall(5, minimumZ: 0, maximumZ: 2)]));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var move = query.ResolveHorizontal(pose, new Vector3(0, 1.6f, -.25f), new Vector3(5, 0, 0), Vector3.UnitY,
            new SceneWalkBody(1.6f, .4f, .5f, .2f, 0), TestContext.Current.CancellationToken);
        Assert.InRange(move.X, 4.5f, 4.95f);
        Assert.InRange(move.Z, -.4f, -.01f);
        Assert.True(LengthSquared(move) <= 25);
    }

    /// <summary>Floor seams, low step faces and walls wholly above the head do not wall the body's current horizontal band.</summary>
    [Fact]
    public void GroundOwnedStepsFloorAndOverheadFacesRemainPassable()
    {
        var floor = Quad(new Vector3(-20, 0, -20), new Vector3(20, 0, -20), new Vector3(20, 0, 20),
            new Vector3(-20, 0, 20));
        var (_, pose) = Rest(Document([floor, Wall(3, maximumY: .2f), Wall(6, 2, 5)]));
        var query = new SceneSurfaceQuery(pose, 6, TestContext.Current.CancellationToken);
        var move = query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), new Vector3(10, 0, 0), Vector3.UnitY,
            Body(), TestContext.Current.CancellationToken);
        Near(new Vector3(10, 0, 0), move);
    }

    /// <summary>Clipping removes a low projected triangle edge before it can produce a false early wall contact.</summary>
    [Fact]
    public void SteepFaceIsClippedBeforeItsFootprintIsSwept()
    {
        var triangle = new ScenePrimitive("slope",
            [Vertex(new Vector3(2, 0, -5)), Vertex(new Vector3(2, 0, 5)), Vertex(new Vector3(4, 4, 0))], [0, 1, 2]);
        var (_, pose) = Rest(Document([triangle]));
        var query = new SceneSurfaceQuery(pose, 1, TestContext.Current.CancellationToken);
        var move = query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), new Vector3(5, 0, 0), Vector3.UnitY,
            Body(), TestContext.Current.CancellationToken);
        // The lower body plane is y=.4; the sloped wall reaches that height at x=2.2, not its low edge x=2.
        Near(new Vector3(1.89f, 0, 0), move);
    }

    /// <summary>Body dimensions and actual geometry scale together without fixed-unit tolerances or an assumed world-up axis.</summary>
    /// <param name="scale">Uniform document scale, including very small and large model units.</param>
    [Theory]
    [InlineData(.00001f)]
    [InlineData(1f)]
    [InlineData(1000000f)]
    public void RotatedWorldUpAndDocumentScalePreserveContact(float scale)
    {
        var rotation = Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromYawPitchRoll(.3f, .7f, .2f));
        var transform = Matrix4x4.CreateScale(scale) * rotation;
        var (_, pose) = Rest(Document([Wall(5)], transform));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var eye = Vector3.Transform(new Vector3(0, 1.6f, 0), transform);
        var up = Vector3.TransformNormal(Vector3.UnitY, rotation);
        var requested = Vector3.TransformNormal(new Vector3(10, 0, 0), transform);
        var move = query.ResolveHorizontal(pose, eye, requested, up * 17, Body(scale),
            TestContext.Current.CancellationToken);
        Near(Vector3.TransformNormal(new Vector3(4.69f, 0, 0), transform), move, scale * .001f);
        Assert.InRange(Math.Abs((double)move.X * up.X + (double)move.Y * up.Y + (double)move.Z * up.Z), 0,
            scale * 1e-5);
        Assert.True(LengthSquared(move) <= LengthSquared(requested));
    }

    /// <summary>
    ///     The sixty-degree ground threshold excludes wall-ratcheting faces while preserving the intended steep walkable
    ///     overlap.
    /// </summary>
    /// <param name="slope">Rise per unit X in the source plane.</param>
    /// <param name="ground">Whether its angle lies within the ground sampler's admitted range.</param>
    [Theory]
    [InlineData(1.5f, true)]
    [InlineData(3f, false)]
    public void GroundSlopeFilterRetainsWallOverlapWithoutChangingOrdinaryRay(float slope, bool ground)
    {
        var surface = Quad(new Vector3(-2, 1 - 2 * slope, -2), new Vector3(2, 1 + 2 * slope, -2),
            new Vector3(2, 1 + 2 * slope, 2), new Vector3(-2, 1 - 2 * slope, 2));
        var (_, pose) = Rest(Document([surface]));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var ordinary = query.Nearest(pose, new Vector3(0, 3, 0), -Vector3.UnitY, 5,
            TestContext.Current.CancellationToken);
        Assert.NotNull(ordinary);
        Near(new Vector3(0, 1, 0), ordinary.Value);
        var support = query.NearestGround(pose, new Vector3(0, 3, 0), Vector3.UnitY * 3, 5,
            TestContext.Current.CancellationToken);
        Assert.Equal(ground, support.HasValue);
        if (support is { } point)
        {
            Near(new Vector3(0, 1, 0), point);
        }

        var move = query.ResolveHorizontal(pose, new Vector3(-2, 1.6f, 0), new Vector3(4, 0, 0), Vector3.UnitY,
            Body(), TestContext.Current.CancellationToken);
        Assert.InRange(move.X, 0, 2);
    }

    /// <summary>Alternating complete pose banks with equal versions rebuilds the wall bounds by workspace identity.</summary>
    [Fact]
    public void AnimatedWallUsesExactPoseBankAndSupportsReplay()
    {
        var source = new ModelDocument("fixture", "animated wall", [new SceneDefinition("scene", [0])],
            [new SceneNode("wall", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [new SceneMesh("wall", [Wall(5)])],
            animations:
            [
                new SceneAnimation("move", [],
                    transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 10, 0, 0])])
            ]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var first = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var second = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(first, 0, 0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(second, 0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(first.Version, second.Version);
        var query = new SceneSurfaceQuery(first, 2, TestContext.Current.CancellationToken);
        Near(new Vector3(4.69f, 0, 0), Move(query, first));
        Near(new Vector3(10, 0, 0), Move(query, second));
        Near(new Vector3(4.69f, 0, 0), Move(query, first));
        evaluator.EvaluateClip(first, 0, 1, TestContext.Current.CancellationToken);
        Near(new Vector3(10, 0, 0), Move(query, first));
    }

    /// <summary>Initial penetration cannot invent a separation movement; outward and tangential movement remain possible.</summary>
    [Fact]
    public void InitialContactDoesNotAddMotionBeyondRequestedBudget()
    {
        var (_, pose) = Rest(Document([Wall(5)]));
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        var eye = new Vector3(4.8f, 1.6f, 0);
        Near(Vector3.Zero,
            query.ResolveHorizontal(pose, eye, new Vector3(.01f, 0, 0), Vector3.UnitY, Body(),
                TestContext.Current.CancellationToken));
        Near(new Vector3(-.01f, 0, 0),
            query.ResolveHorizontal(pose, eye, new Vector3(-.01f, 0, 0), Vector3.UnitY, Body(),
                TestContext.Current.CancellationToken));
        Near(new Vector3(0, 0, .01f),
            query.ResolveHorizontal(pose, eye, new Vector3(0, 0, .01f), Vector3.UnitY, Body(),
                TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation, foreign documents and unpublished workspaces fail without changing subsequent collision results.</summary>
    [Fact]
    public void InvalidAndCanceledQueriesPreserveCurrentGeometry()
    {
        var document = Document([Wall(5)]);
        var (evaluator, pose) = Rest(document);
        var query = new SceneSurfaceQuery(pose, 2, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => Move(query, pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            query.NearestGround(pose, new Vector3(0, 3, 0), Vector3.UnitY, 10, canceled.Token));
        var (_, foreign) = Rest(Document([Wall(5)]));
        Assert.Throws<ArgumentException>(() => Move(query, foreign));
        var unpublished = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => Move(query, unpublished));
        Assert.Throws<ArgumentException>(() => query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), Vector3.UnitX,
            Vector3.Zero, Body(), TestContext.Current.CancellationToken));
        Near(new Vector3(4.69f, 0, 0), Move(query, pose));
    }

    /// <summary>Node exclusion is snapshotted once and applies to both ground and horizontal motion queries.</summary>
    [Fact]
    public void ExcludedVisualGeometryCannotBecomeCollisionAfterPolicyChanges()
    {
        var floor = Quad(new Vector3(-20, 0, -20), new Vector3(20, 0, -20), new Vector3(20, 0, 20),
            new Vector3(-20, 0, 20));
        var (_, pose) = Rest(Document([Wall(5), floor]));
        var included = false;
        var query = new SceneSurfaceQuery(pose, 4, _ => included, TestContext.Current.CancellationToken);
        included = true;
        Near(new Vector3(10, 0, 0), Move(query, pose));
        Assert.Null(query.NearestGround(pose, new Vector3(0, 3, 0), Vector3.UnitY, 10,
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            new SceneSurfaceQuery(pose, 3, _ => false, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid body dimensions fail before a query can silently use default physical units.</summary>
    [Fact]
    public void BodyDimensionsRequireFinitePositiveFootprintAndOrderedHeight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneWalkBody(float.NaN, .4f, .3f, .2f, .01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneWalkBody(1.6f, 1.6f, .3f, .2f, .01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneWalkBody(1.6f, .4f, 0, .2f, .01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneWalkBody(1.6f, .4f, .3f, .2f, .4f));
        var body = new SceneWalkBody(1.6f, 0, .3f, 0, 0);
        Assert.Equal(0, body.ContactOffset);
    }

    /// <summary>Supplies explicit meter-like fixture dimensions, scaled only when the fixture geometry is scaled.</summary>
    private static SceneWalkBody Body(float scale = 1)
    {
        return new SceneWalkBody(1.6f * scale, .4f * scale, .3f * scale, .2f * scale, .01f * scale);
    }

    /// <summary>Runs the standard forward move with optional caller cancellation through the actual query.</summary>
    private static Vector3 Move(SceneSurfaceQuery query, ScenePoseWorkspace pose, CancellationToken? token = null)
    {
        return query.ResolveHorizontal(pose, new Vector3(0, 1.6f, 0), new Vector3(10, 0, 0), Vector3.UnitY, Body(),
            token ?? TestContext.Current.CancellationToken);
    }

    /// <summary>Creates one selected primitive domain without a collision-specific copy of the mesh.</summary>
    private static ModelDocument Document(IEnumerable<ScenePrimitive> primitives, Matrix4x4? transform = null)
    {
        return new ModelDocument("fixture", "walk", [new SceneDefinition("scene", [0])],
            [new SceneNode("surface", transform ?? Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", primitives)]);
    }

    /// <summary>Creates a zero-thickness vertical rectangle at the exact supplied source X coordinate.</summary>
    private static ScenePrimitive Wall(float x, float minimumY = 0, float maximumY = 4, float minimumZ = -10,
        float maximumZ = 10)
    {
        return Quad(new Vector3(x, minimumY, minimumZ), new Vector3(x, maximumY, minimumZ),
            new Vector3(x, maximumY, maximumZ),
            new Vector3(x, minimumY, maximumZ));
    }

    /// <summary>Preserves four literal corners as two original indexed triangles with a shared diagonal.</summary>
    private static ScenePrimitive Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        return new ScenePrimitive("surface", [Vertex(a), Vertex(b), Vertex(c), Vertex(d)], [0, 1, 2, 0, 2, 3]);
    }

    /// <summary>Computes a movement budget without Float32 squared-length overflow.</summary>
    private static double LengthSquared(Vector3 value)
    {
        return (double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z;
    }

    /// <summary>Compares independent geometry expectations using a tolerance proportional to document scale.</summary>
    private static void Near(Vector3 expected, Vector3 actual, float tolerance = .0001f)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, tolerance);
    }
}
