using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks framing against analytic geometry and actual evaluated poses.</summary>
public sealed class SceneFramingTests
{
    /// <summary>Bounds include distinct placements and the current morph, excluding unused vertices and another scene.</summary>
    [Fact]
    public void BoundsUseSelectedIndexedPosedGeometryAndRemainOwned()
    {
        var token = TestContext.Current.CancellationToken;
        var vertices = ScenePoseTestScenes.Vertices()
            .Append(new SceneVertex(new Vector3(1000), Vector3.UnitZ, Vector4.One, Vector2.Zero));
        var mesh = new SceneMesh("same", [
            new ScenePrimitive("same", vertices, [0, 1, 2],
                morphTargets:
                [new SceneMorphTarget("same", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.Zero])])
        ]);
        var source = new ModelDocument("test", "same",
            [new SceneDefinition("same", [0, 1]), new SceneDefinition("same", [2])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(5, 0, 0), meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(10000, 0, 0), meshIndex: 0)
            ], [mesh],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 4])])]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        var bounds = Assert.IsType<Bounds3>(ScenePoseBounds.Measure(pose, token));
        Assert.Equal(Vector3.Zero, bounds.Minimum);
        Assert.Equal(new Vector3(6, 1, 2), bounds.Maximum);
        Assert.Equal(1, pose.Version);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new Vector3(6, 1, 0), ScenePoseBounds.Measure(pose, token)!.Maximum);
        Assert.Equal(new Vector3(6, 1, 2), bounds.Maximum);
    }

    /// <summary>Skinned bounds use evaluated world positions rather than the mesh placement or bind vertices.</summary>
    [Fact]
    public void BoundsIncludeSkinDeformation()
    {
        var token = TestContext.Current.CancellationToken;
        var mesh = ScenePoseTestScenes.Triangle(ScenePoseTestScenes.Influences([0], [1]));
        var source = new ModelDocument("test", "same", [new SceneDefinition("same", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(3, 4, 5))
            ], [mesh],
            skins: [new SceneSkin("same", [1], [Matrix4x4.Identity])]);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var bounds = Assert.IsType<Bounds3>(ScenePoseBounds.Measure(pose, token));
        Assert.Equal(new Vector3(3, 4, 5), bounds.Minimum);
        Assert.Equal(new Vector3(4, 5, 5), bounds.Maximum);
    }

    /// <summary>Unpublished, empty and canceled workspaces have distinct outcomes.</summary>
    [Fact]
    public void BoundsRejectUnpublishedOrCanceledWorkAndRepresentEmptyScenes()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("test", "empty", [new SceneDefinition("empty", [])], [], []);
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        Assert.Throws<InvalidOperationException>(() => ScenePoseBounds.Measure(pose, token));
        evaluator.EvaluateRest(pose, token);
        Assert.Null(ScenePoseBounds.Measure(pose, token));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePoseBounds.Measure(pose, cancellation.Token));
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Bounds retain finite large endpoints and account for midpoint rounding.</summary>
    [Fact]
    public void BoundsDoNotOverflowEndpointDifferences()
    {
        var huge = new Bounds3(new Vector3(-float.MaxValue), new Vector3(float.MaxValue));
        Assert.Equal(Vector3.Zero, huge.Center);
        Assert.True(double.IsFinite(huge.Radius));
        Assert.True(huge.Radius > float.MaxValue);
        var rounded = new Bounds3(Vector3.One, new Vector3(float.BitIncrement(1), 1, 1));
        Assert.True(rounded.Radius >= (double)float.BitIncrement(1) - rounded.Center.X);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Bounds3(Vector3.One, Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Bounds3(new Vector3(float.NaN), Vector3.One));
    }

    /// <summary>Wide and portrait windows contain each requested sphere and actual corner projection.</summary>
    /// <param name="aspect">Viewport width divided by height.</param>
    [Theory]
    [InlineData(.25f)]
    [InlineData(1f)]
    [InlineData(4f)]
    public void PerspectiveFitsTheNarrowerDimension(float aspect)
    {
        var bounds = new Bounds3(new Vector3(-2, -1, -3), new Vector3(2, 1, 3));
        var frame = CameraFraming.Perspective(bounds, new Vector3(.45f, .28f, -.85f), Vector3.UnitY, 1, aspect, .0001);
        var distance = Vector3.Distance(frame.Pose.Position, bounds.Center);
        var angle = Math.Asin(bounds.Radius / distance);
        Assert.True(angle < .5);
        Assert.True(Math.Tan(angle) < Math.Tan(.5) * aspect);
        Assert.True(frame.Pose.Position.Z < 0);
        CheckCorners(bounds, frame);
    }

    /// <summary>Orthographic fitting supports explicit top views without introducing an artificial axis offset.</summary>
    /// <param name="aspect">Viewport width divided by height.</param>
    [Theory]
    [InlineData(.25f)]
    [InlineData(1f)]
    [InlineData(4f)]
    public void OrthographicTopViewFitsWithoutChangingUnits(float aspect)
    {
        var bounds = new Bounds3(new Vector3(1, 2, 3), new Vector3(7, 4, 9));
        var frame = CameraFraming.Orthographic(bounds, Vector3.UnitY, -Vector3.UnitZ, aspect, .0001);
        Assert.Equal(-Vector3.UnitY, frame.Pose.Forward);
        Assert.Equal(-Vector3.UnitZ, frame.Pose.Up);
        Assert.Equal(bounds.Center.X, frame.Pose.Position.X);
        Assert.Equal(bounds.Center.Z, frame.Pose.Position.Z);
        Assert.True(frame.Lens.VerticalExtent > 2 * bounds.Radius);
        Assert.True(frame.Lens.VerticalExtent * aspect > 2 * bounds.Radius);
        CheckCorners(bounds, frame);
    }

    /// <summary>The explicit minimum frames a point and scales with application units.</summary>
    [Fact]
    public void PointMinimumAndUnitScalingAreExplicit()
    {
        var point = new Bounds3(Vector3.Zero, Vector3.Zero);
        var small = CameraFraming.Perspective(point, -Vector3.UnitZ, Vector3.UnitY, 1, 1, .001);
        var large = CameraFraming.Perspective(point, -Vector3.UnitZ, Vector3.UnitY, 1, 1, 1);
        Assert.InRange(large.Pose.Position.Z / small.Pose.Position.Z, 999.999f, 1000.001f);
        CheckCorners(point, small);
        CheckCorners(point, large);
    }

    /// <summary>Invalid and unrepresentable framing fails instead of producing a camera that loses the model.</summary>
    [Fact]
    public void InvalidOrUnrepresentableFramingIsRejected()
    {
        var unit = new Bounds3(-Vector3.One, Vector3.One);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraFraming.Perspective(unit, Vector3.UnitZ, Vector3.UnitY, 0, 1, .1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraFraming.Orthographic(unit, Vector3.UnitZ, Vector3.UnitY, 0, .1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraFraming.Orthographic(unit, Vector3.UnitZ, Vector3.UnitY, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraFraming.Orthographic(unit, Vector3.UnitZ, Vector3.UnitY, 1, .1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CameraFraming.Orthographic(unit, Vector3.UnitY, Vector3.UnitY, 1, .1));
        var huge = new Bounds3(new Vector3(-float.MaxValue), new Vector3(float.MaxValue));
        Assert.Throws<ArithmeticException>(() =>
            CameraFraming.Perspective(huge, Vector3.UnitZ, Vector3.UnitY, 1, 1, .1));
        var remote = new Bounds3(new Vector3(1e30f), new Vector3(1e30f));
        Assert.Throws<ArithmeticException>(() =>
            CameraFraming.Perspective(remote, Vector3.UnitZ, Vector3.UnitY, 1, 1, .1));
    }

    /// <summary>Uses independent double dot products against the actual Float32 matrix to check clip containment.</summary>
    /// <param name="bounds">Source endpoints.</param>
    /// <param name="frame">Actual shared camera result.</param>
    private static void CheckCorners(Bounds3 bounds, CameraFrame frame)
    {
        var m = frame.ViewProjection;
        foreach (double x in new[] { bounds.Minimum.X, bounds.Maximum.X })
        foreach (double y in new[] { bounds.Minimum.Y, bounds.Maximum.Y })
        foreach (double z in new[] { bounds.Minimum.Z, bounds.Maximum.Z })
        {
            var cx = x * m.M11 + y * m.M21 + z * m.M31 + m.M41;
            var cy = x * m.M12 + y * m.M22 + z * m.M32 + m.M42;
            var cz = x * m.M13 + y * m.M23 + z * m.M33 + m.M43;
            var cw = x * m.M14 + y * m.M24 + z * m.M34 + m.M44;
            Assert.True(cw > 0);
            Assert.InRange(cx / cw, -1, 1);
            Assert.InRange(cy / cw, -1, 1);
            Assert.InRange(cz / cw, 0, 1);
        }
    }
}
