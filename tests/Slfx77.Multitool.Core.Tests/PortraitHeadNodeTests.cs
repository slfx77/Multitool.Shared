// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks head-node portraits on a two-part figure whose body and head carry whole, rigid skin weights.</summary>
public sealed class PortraitHeadNodeTests
{
    private const int Body = 0;
    private const int Head = 1;
    private const int Skinned = 2;
    private const int Jaw = 3;
    private static readonly Vector3 HeadPivot = new(0, 10, 0);
    private static readonly Vector3 HeadCenter = new(0, 12, .5f);
    private static readonly Vector3 HeadMinimum = new(-1, 10.5f, -.5f);
    private static readonly Vector3 HeadMaximum = new(1, 13.5f, 1.5f);
    private static readonly Vector3 Nose = new(0, 12, 2.5f);

    // Derived from the character camera axes (30 degrees azimuth, 10 degrees elevation), not from the code: the box
    // head spans h = 2 (sin 10 sin 30 + 1.5 cos 10 + sin 10 cos 30) = 3.428839 along the camera's up and
    // w = 2 (cos 30 + sin 30) = 2.732051 along its right, whatever its turn about up. A crop h / 0.69 = 4.969332 tall
    // with the crown 0.07 below its top puts the anchor h / 2 - 0.43 * 4.969332 = -0.422393 along up from the head's
    // center: (0, 12, 0.5) - 0.422393 (sin 10 sin 30, cos 10, -sin 10 cos 30) at rest. On a square tile the head
    // reaches w * 0.69 / h = 0.549782 of the half-width.
    private const float TurnedDrop = -.422393f;
    private const double SquareHalfWidth = .549782;
    private static readonly Vector3 RestAnchor = new(-.0366739f, 11.584024f, .5635211f);

    /// <summary>At rest the anchor is on the head's portrait vertical axis, below its center, in a region holding it.</summary>
    [Fact]
    public void RestAnchorLiesBelowTheHeadCenterAndTheRegionContainsEveryHeadVertex()
    {
        var pose = Evaluate(Figure(Quaternion.Identity, Quaternion.Identity), clip: false);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        Near(Vector3.UnitZ, facing);
        Near(RestAnchor, region.FaceAnchor);
        AssertBelowOnAxis(Frame(pose, region, facing, 1), region.FaceAnchor, HeadCenter, TurnedDrop);
        var bounds = region.HeadAndShouldersBounds;
        Assert.Equal(bounds.Minimum, Vector3.Min(bounds.Minimum, HeadMinimum));
        Assert.Equal(bounds.Maximum, Vector3.Max(bounds.Maximum, HeadMaximum));
        AssertFramed(pose, region, facing, HeadVertices(pose));
    }

    /// <summary>
    ///     The head alone hangs from 0.07 below the top edge, centered across, turned or not. While its height sets the
    ///     crop it takes 0.69 of the tile height, as the box does on square, 16:9 and 3:4 tiles; where its padded width
    ///     sets the crop, as for the box on a 1:2 tile or a wide flat head on a square one, it fills 1 / 1.1 of the
    ///     width and takes less of the height.
    /// </summary>
    /// <param name="turnDegrees">The head turn about up, in degrees.</param>
    /// <param name="width">The head box's size along the figure's right.</param>
    /// <param name="height">The head box's size along up.</param>
    /// <param name="depth">The head box's size along the rest front.</param>
    /// <param name="aspect">The tile's width divided by its height.</param>
    /// <param name="bottom">The derived lowest head point, as a share of the image height below its top edge.</param>
    /// <param name="halfWidth">The derived head half-width in clip units.</param>
    [Theory]
    [InlineData(0f, 2f, 3f, 2f, 1f, .76, SquareHalfWidth)]
    [InlineData(20f, 2f, 3f, 2f, 1f, .76, SquareHalfWidth)]
    [InlineData(0f, 2f, 3f, 2f, 16f / 9, .76, .309252)]
    [InlineData(20f, 2f, 3f, 2f, 16f / 9, .76, .309252)]
    [InlineData(0f, 2f, 3f, 2f, .75f, .76, .733043)]
    [InlineData(20f, 2f, 3f, 2f, .75f, .76, .733043)]
    [InlineData(0f, 2f, 3f, 2f, .5f, .640474, 1 / 1.1)]
    [InlineData(20f, 2f, 3f, 2f, .5f, .640474, 1 / 1.1)]
    [InlineData(0f, 5f, 1.2f, 1.5f, 1f, .399531, 1 / 1.1)]
    [InlineData(20f, 5f, 1.2f, 1.5f, 1f, .399531, 1 / 1.1)]
    public void HeadAloneHangsFromSevenHundredthsBelowTheTopEdge(float turnDegrees, float width, float height,
        float depth, float aspect, double bottom, double halfWidth)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(turnDegrees));
        var pose = Evaluate(Figure(Quaternion.Identity, turn, new Vector3(width, height, depth)), clip: true);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, aspect, null,
            out var region, out var facing, TestContext.Current.CancellationToken));

        // The crop is the larger of h / 0.69 and 2.2 (w / 2) / aspect: 4.969332 for the box while its w / h = 0.797
        // stays under 1.3175 aspect, giving 0.549782 / aspect across, and 2.2 * 2.732051 = 6.010512 at 1:2. The flat
        // head, w = 2 (2.5 cos 30 + 0.75 sin 30) = 5.080127 and h = 2 (2.5 sin 10 sin 30 + 0.6 cos 10 + 0.75 sin 10
        // cos 30) = 1.841465, needs 1.1 w = 5.588140. The lowest point lands 0.07 + h / crop below the top edge.
        AssertPlaced(Frame(pose, region, facing, aspect), HeadVertices(pose), .07, bottom, halfWidth);
        AssertFramed(pose, region, facing, HeadVertices(pose));
    }

    /// <summary>A 20 degree head turn about up turns the facing 20 degrees, whatever the head's bind rotation.</summary>
    /// <param name="bindYaw">Bind rotation about up, in degrees.</param>
    /// <param name="bindPitch">Bind rotation about the side axis, in degrees.</param>
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(35f, 15f)]
    public void TurningTheHeadTwentyDegreesAboutUpTurnsTheFacingTwentyDegrees(float bindYaw, float bindPitch)
    {
        var bind = Quaternion.CreateFromYawPitchRoll(Radians(bindYaw), Radians(bindPitch), 0);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(20));
        var pose = Evaluate(Figure(bind, Quaternion.Concatenate(bind, turn)), clip: true);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        var degrees = Math.Acos(Math.Clamp(Vector3.Dot(facing, Vector3.UnitZ), -1, 1)) * 180 / Math.PI;
        Assert.InRange(degrees, 19.999, 20.001);
        Near(Vector3.Transform(Vector3.UnitZ, turn), facing);
        AssertBelowOnAxis(Frame(pose, region, facing, 1), region.FaceAnchor,
            HeadPivot + Vector3.Transform(HeadCenter - HeadPivot, turn), TurnedDrop);
        AssertFramed(pose, region, facing, HeadVertices(pose));
    }

    /// <summary>A nod tilts the turned front, but the facing is flattened against up to the turn alone.</summary>
    /// <param name="bindYaw">Bind rotation about up, in degrees.</param>
    /// <param name="bindPitch">Bind rotation about the side axis, in degrees.</param>
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(35f, 15f)]
    public void NoddingTheHeadDoesNotTiltTheFacing(float bindYaw, float bindPitch)
    {
        var bind = Quaternion.CreateFromYawPitchRoll(Radians(bindYaw), Radians(bindPitch), 0);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(20));
        var nodAndTurn = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, Radians(30)), turn);
        var pose = Evaluate(Figure(bind, Quaternion.Concatenate(bind, nodAndTurn)), clip: true);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        Assert.True(Vector3.Transform(Vector3.UnitZ, nodAndTurn).Y < -.4f);
        Near(Vector3.Transform(Vector3.UnitZ, turn), facing);
        // Nodded 30 degrees, the box spans h = 2 (sin 10 sin 30 + 1.5 (cos 30 cos 10 - sin 30 sin 10 cos 30) +
        // sin 30 cos 10 + cos 30 sin 10 cos 30) = 3.75196 along the camera's up and w = 2 (cos 30 + 1.5 sin 30 sin 30 +
        // cos 30 sin 30) = 3.348076 along its right: the anchor drops 0.462198, the head reaches 0.615725 across.
        var frame = Frame(pose, region, facing, 1);
        AssertBelowOnAxis(frame, region.FaceAnchor,
            HeadPivot + Vector3.Transform(HeadCenter - HeadPivot, nodAndTurn), -.462198f);
        AssertPlaced(frame, HeadVertices(pose), .07, .76, .615725);
        AssertFramed(pose, region, facing, HeadVertices(pose));
    }

    /// <summary>A rotated bind with an unposed head keeps the rest front, although the joint's world rotation differs.</summary>
    [Fact]
    public void BindRotationWithAnUnposedHeadLeavesTheFacingAtTheRestFront()
    {
        var bind = Quaternion.CreateFromYawPitchRoll(Radians(35), Radians(15), 0);
        var pose = Evaluate(Figure(bind, bind), clip: false);
        var worldTurned = Vector3.TransformNormal(Vector3.UnitZ, pose.WorldMatrices.Span[Head]);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        Assert.True(Vector3.Distance(worldTurned, Vector3.UnitZ) > .5f);
        Near(Vector3.UnitZ, facing);
        Near(RestAnchor, region.FaceAnchor);
        AssertFramed(pose, region, facing, HeadVertices(pose));
    }

    /// <summary>A rigid head part turns its facing by its own world rotation and keeps its anchor on its geometry.</summary>
    [Fact]
    public void RigidHeadPartTurnsWithItsNode()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(20));
        var pose = Evaluate(RigidFigure(turn, nose: false), clip: true);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        Near(Vector3.Transform(Vector3.UnitZ, turn), facing);
        AssertBelowOnAxis(Frame(pose, region, facing, 1), region.FaceAnchor,
            HeadPivot + Vector3.Transform(HeadCenter - HeadPivot, turn), TurnedDrop);
        AssertFramed(pose, region, facing, pose.GetWorldPositions(1).ToArray());
    }

    /// <summary>
    ///     On a head with a nose the crop centers the head's portrait-oriented extent across the tile and keeps the
    ///     head-high rule; an anchor axis through the head's world box center or vertex centroid would be off center.
    /// </summary>
    /// <param name="turnDegrees">The head turn about up, in degrees.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(20f)]
    public void AsymmetricHeadIsCenteredAcrossTheTileOnItsPortraitExtent(float turnDegrees)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(turnDegrees));
        var pose = Evaluate(RigidFigure(turn, nose: true), clip: true);

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var region,
            out var facing, TestContext.Current.CancellationToken));

        // From the box's center the nose lies 1 along the camera's right and 0.3 down its up, inside the box's 1.366
        // and 1.714, so h and w stay as for the plain box. The head's world box center lies 0.25 (0 degrees) or
        // 0.052 (20 degrees) off the anchor's axis along the camera's right, the vertex centroid 0.111.
        var head = pose.GetWorldPositions(1).ToArray();
        var frame = Frame(pose, region, facing, 1);
        var worldCenter = (head.Aggregate(Vector3.Min) + head.Aggregate(Vector3.Max)) / 2;
        var centroid = head.Aggregate(Vector3.Add) / head.Length;
        Assert.True(Math.Abs(Vector3.Dot(region.FaceAnchor - worldCenter, frame.Pose.Right)) > .04f);
        Assert.True(Math.Abs(Vector3.Dot(region.FaceAnchor - centroid, frame.Pose.Right)) > .04f);
        AssertPlaced(frame, head, .07, .76, SquareHalfWidth);
        AssertFramed(pose, region, facing, head);
    }

    /// <summary>
    ///     Further region nodes keep the measurement as is: the anchor at the head's center and every node whole.
    ///     Naming only the head again still selects the head-high crop.
    /// </summary>
    [Fact]
    public void FurtherRegionNodesKeepTheHeadCenterAnchorAndMeasureTheirWholeGeometry()
    {
        var pose = Evaluate(Figure(Quaternion.Identity, Quaternion.Identity), clip: false);
        var fullBounds = new Bounds3(new Vector3(-100), new Vector3(100));
        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, null, out var head,
            out var facing, TestContext.Current.CancellationToken));
        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, [Head, Head],
            out var alone, out _, TestContext.Current.CancellationToken));

        Assert.True(PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ, Vector3.UnitY, 1, [Body, Head, Body],
            out var region, out var widened, TestContext.Current.CancellationToken));

        Assert.Equal(head.FaceAnchor, alone.FaceAnchor);
        Assert.Equal(facing, widened);
        Near(HeadCenter, region.FaceAnchor);
        Near(new Vector3(-2, 0, -1), region.HeadAndShouldersBounds.Minimum);
        Near(new Vector3(2, 13.5f, 1.5f), region.HeadAndShouldersBounds.Maximum);
        AssertFramed(pose, region, facing, pose.GetWorldPositions(0).ToArray());
        Assert.True(PortraitFraming.Create(fullBounds, facing, Vector3.UnitY, 1, .01, region).Lens.VerticalExtent >
                    PortraitFraming.Create(fullBounds, facing, Vector3.UnitY, 1, .01, head).Lens.VerticalExtent);
    }

    /// <summary>Nodes without positively weighted or rigid geometry, and invalid inputs, are not measured.</summary>
    [Fact]
    public void HeadWithoutVerticesAndInvalidInputsAreNotMeasured()
    {
        var pose = Evaluate(Figure(Quaternion.Identity, Quaternion.Identity), clip: false);

        AssertNotMeasured(pose, Jaw, Vector3.UnitZ, Vector3.UnitY, null);
        AssertNotMeasured(pose, Skinned, Vector3.UnitZ, Vector3.UnitY, null);
        AssertNotMeasured(pose, -1, Vector3.UnitZ, Vector3.UnitY, null);
        AssertNotMeasured(pose, pose.Document.Nodes.Count, Vector3.UnitZ, Vector3.UnitY, null);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, [Body, pose.Document.Nodes.Count]);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, [Body, -1]);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, Enumerable.Repeat(Body, 5).ToArray());
        AssertNotMeasured(pose, Head, new Vector3(float.NaN, 0, 1), Vector3.UnitY, null);
        AssertNotMeasured(pose, Head, Vector3.Zero, Vector3.UnitY, null);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.Zero, null);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, new Vector3(0, float.PositiveInfinity, 0), null);
        AssertNotMeasured(pose, Head, Vector3.UnitY, Vector3.UnitY, null);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, null, 0);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, [Body], -1);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, null, float.NaN);
        AssertNotMeasured(pose, Head, Vector3.UnitZ, Vector3.UnitY, null, float.PositiveInfinity);
    }

    /// <summary>A missing or unpublished pose is a caller error, not an unmeasured head.</summary>
    [Fact]
    public void MissingOrUnpublishedPoseIsRejected()
    {
        var pose = new ScenePoseEvaluator(Figure(Quaternion.Identity, Quaternion.Identity))
            .CreateWorkspace(0, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<ArgumentNullException>(() => PortraitHeadNode.TryMeasure(null!, Head, Vector3.UnitZ,
            Vector3.UnitY, 1, null, out _, out _, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => PortraitHeadNode.TryMeasure(pose, Head, Vector3.UnitZ,
            Vector3.UnitY, 1, null, out _, out _, TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() => PortraitHeadNode.TryMeasure(
            Evaluate(Figure(Quaternion.Identity, Quaternion.Identity), clip: false), Head, Vector3.UnitZ,
            Vector3.UnitY, 1, null, out _, out _, canceled.Token));
        Assert.False(pose.HasPose);
    }

    /// <summary>Checks one rejected measurement and its cleared results.</summary>
    /// <param name="pose">The published figure pose.</param>
    /// <param name="head">The candidate head node.</param>
    /// <param name="front">The candidate rest front.</param>
    /// <param name="up">The candidate figure up.</param>
    /// <param name="further">Candidate further region nodes.</param>
    /// <param name="aspect">The candidate tile width divided by its height.</param>
    private static void AssertNotMeasured(ScenePoseWorkspace pose, int head, Vector3 front, Vector3 up,
        IReadOnlyCollection<int>? further, float aspect = 1)
    {
        Assert.False(PortraitHeadNode.TryMeasure(pose, head, front, up, aspect, further, out var region,
            out var facing, TestContext.Current.CancellationToken));
        Assert.Null(region);
        Assert.Equal(Vector3.Zero, facing);
    }

    /// <summary>Checks where the head's posed vertices fall in a tile image.</summary>
    /// <param name="frame">The tile frame.</param>
    /// <param name="head">The posed head vertices.</param>
    /// <param name="top">The expected crown, as a share of the image height below its top edge.</param>
    /// <param name="bottom">The expected lowest head point, as a share of the image height below its top edge.</param>
    /// <param name="halfWidth">The expected largest head offset right of center, in clip units.</param>
    private static void AssertPlaced(CameraFrame frame, Vector3[] head, double top, double bottom, double halfWidth)
    {
        var projected = head.Select(point => Vector4.Transform(new Vector4(point, 1), frame.ViewProjection)).ToArray();
        // Clip Y is +1 at the top edge and -1 at the bottom edge.
        Assert.InRange((1 - (double)projected.Max(point => point.Y)) / 2, top - .001, top + .001);
        Assert.InRange((1 - (double)projected.Min(point => point.Y)) / 2, bottom - .001, bottom + .001);
        Assert.InRange((double)projected.Max(point => point.X), halfWidth - .001, halfWidth + .001);
        Assert.InRange(Math.Abs(projected.Max(point => point.X) + projected.Min(point => point.X)), 0, .00001f);
    }

    /// <summary>Checks that the anchor lies on the head's portrait vertical axis, a derived distance below its center.</summary>
    /// <param name="frame">A tile frame, whose axes are the portrait orientation's.</param>
    /// <param name="anchor">The measured face anchor.</param>
    /// <param name="center">The head's center on the portrait axes.</param>
    /// <param name="drop">The derived signed distance from the center to the anchor along the frame's up.</param>
    private static void AssertBelowOnAxis(CameraFrame frame, Vector3 anchor, Vector3 center, float drop)
    {
        var offset = anchor - center;
        Assert.InRange(Vector3.Dot(offset, frame.Pose.Right), -.0001f, .0001f);
        Assert.InRange(Vector3.Dot(offset, frame.Pose.Forward), -.0001f, .0001f);
        Assert.InRange(Vector3.Dot(offset, frame.Pose.Up), drop - .0001f, drop + .0001f);
    }

    /// <summary>Frames the region as a character tile does, over the figure's complete posed bounds.</summary>
    /// <param name="pose">The measured pose.</param>
    /// <param name="region">The measured region.</param>
    /// <param name="facing">The measured facing.</param>
    /// <param name="aspect">The tile's width divided by its height.</param>
    /// <returns>The shared portrait frame.</returns>
    private static CameraFrame Frame(ScenePoseWorkspace pose, PortraitRegion region, Vector3 facing, float aspect)
    {
        return PortraitFraming.Create(FullBounds(pose), facing, Vector3.UnitY, aspect, .01, region);
    }

    /// <summary>Frames the region with the shared portrait camera and checks centering and containment.</summary>
    /// <param name="pose">The measured pose.</param>
    /// <param name="region">The measured region.</param>
    /// <param name="facing">The measured facing.</param>
    /// <param name="contained">Posed points the region and the image must both contain.</param>
    private static void AssertFramed(ScenePoseWorkspace pose, PortraitRegion region, Vector3 facing,
        Vector3[] contained)
    {
        var frame = Frame(pose, region, facing, 1);
        var face = Vector4.Transform(new Vector4(region.FaceAnchor, 1), frame.ViewProjection);
        Assert.InRange(Math.Abs(face.X), 0, .00001f);
        Assert.InRange(Math.Abs(face.Y), 0, .00001f);
        var origin = region.FramingCorner(0);
        Vector3[] edges =
        [
            region.FramingCorner(1) - origin, region.FramingCorner(2) - origin, region.FramingCorner(4) - origin
        ];
        foreach (var point in contained)
        {
            var projected = Vector4.Transform(new Vector4(point, 1), frame.ViewProjection);
            Assert.InRange(projected.X, -1, 1);
            Assert.InRange(projected.Y, -1, 1);
            Assert.InRange(projected.Z, 0, 1);
            foreach (var edge in edges)
            {
                Assert.InRange(Vector3.Dot(point - origin, edge) / edge.LengthSquared(), -.0001f, 1.0001f);
            }
        }
    }

    /// <summary>Bounds every posed vertex of every instance, as a tile measures its complete figure.</summary>
    /// <param name="pose">A published figure pose.</param>
    /// <returns>The complete posed bounds.</returns>
    private static Bounds3 FullBounds(ScenePoseWorkspace pose)
    {
        var all = Enumerable.Range(0, pose.Instances.Count)
            .SelectMany(instance => pose.GetWorldPositions(instance).ToArray()).ToArray();
        return new Bounds3(all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
    }

    /// <summary>Reads the head's eight posed vertices from the figure's single skinned instance.</summary>
    /// <param name="pose">A published figure pose.</param>
    /// <returns>Copied head positions.</returns>
    private static Vector3[] HeadVertices(ScenePoseWorkspace pose)
    {
        return pose.GetWorldPositions(0).Span[8..].ToArray();
    }

    /// <summary>Builds a body box weighted wholly to the body joint and a head box weighted wholly to the head joint.</summary>
    /// <param name="bind">The head's rest rotation, which its inverse bind matrix also records.</param>
    /// <param name="posed">The head rotation sampled by the clip at one second.</param>
    /// <param name="size">The head box's size about <see cref="HeadCenter" />, or null for the 2 x 3 x 2 box.</param>
    /// <returns>A figure whose jaw joint is in the palette with zero weight on every vertex.</returns>
    private static ModelDocument Figure(Quaternion bind, Quaternion posed, Vector3? size = null)
    {
        var headWorld = Matrix4x4.CreateFromQuaternion(bind) * Matrix4x4.CreateTranslation(HeadPivot);
        var jawWorld = Matrix4x4.CreateTranslation(Vector3.UnitY) * headWorld;
        // Skin validation requires an exactly affine homogeneous column, which Matrix4x4.Invert may round away.
        Assert.True(SceneAffineTransform.TryInvert(headWorld, out var headInverse));
        Assert.True(SceneAffineTransform.TryInvert(jawWorld, out var jawInverse));
        var influences = new SceneSkinInfluences(2,
            Enumerable.Range(0, 16).SelectMany(vertex => new[] { vertex < 8 ? 0 : 1, 2 }),
            Enumerable.Range(0, 16).SelectMany(_ => new[] { 1f, 0f }));
        var half = (size ?? HeadMaximum - HeadMinimum) / 2;
        var mesh = Mesh(Box(new Vector3(-2, 0, -1), new Vector3(2, 9, 1)).Concat(Box(HeadCenter - half,
            HeadCenter + half)), influences);
        SceneNode[] nodes =
        [
            new("body", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [Head]),
            new("head", new SceneTrs(HeadPivot, bind, Vector3.One), [Jaw]),
            new("skinned", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
            new("jaw", new SceneTrs(Vector3.UnitY, Quaternion.Identity, Vector3.One))
        ];
        return new ModelDocument("fixture", "figure", [new SceneDefinition("figure", [Body, Skinned])], nodes,
            [mesh], animations: [Turn(bind, posed)],
            skins: [new SceneSkin("figure", [Body, Head, Jaw], [Matrix4x4.Identity, headInverse, jawInverse])]);
    }

    /// <summary>Builds the same figure from two rigid parts: a body node and a head node drawing its own box.</summary>
    /// <param name="posed">The head rotation sampled by the clip at one second.</param>
    /// <param name="nose">Whether the head adds one nose vertex in front of its box, joined by one extra triangle.</param>
    /// <returns>A rigid figure whose head geometry is authored in the head node's frame.</returns>
    private static ModelDocument RigidFigure(Quaternion posed, bool nose)
    {
        SceneNode[] nodes =
        [
            new("body", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [Head], 0),
            new("head", new SceneTrs(HeadPivot, Quaternion.Identity, Vector3.One), meshIndex: 1)
        ];
        var head = Box(HeadMinimum - HeadPivot, HeadMaximum - HeadPivot);
        return new ModelDocument("fixture", "figure", [new SceneDefinition("figure", [Body])], nodes,
            [
                Mesh(Box(new Vector3(-2, 0, -1), new Vector3(2, 9, 1))),
                nose ? Mesh(head.Append(Nose - HeadPivot), extraIndices: [8, 0, 1]) : Mesh(head)
            ], animations: [Turn(Quaternion.Identity, posed)]);
    }

    /// <summary>Creates a one-second clip that rotates only the head node.</summary>
    /// <param name="start">The rotation at zero seconds.</param>
    /// <param name="end">The rotation at one second.</param>
    /// <returns>A linear rotation clip.</returns>
    private static SceneAnimation Turn(Quaternion start, Quaternion end)
    {
        return new SceneAnimation("turn", [], transformTracks:
        [
            new SceneTransformTrack(Head, SceneTransformProperty.Rotation, [0, 1],
                [start.X, start.Y, start.Z, start.W, end.X, end.Y, end.Z, end.W])
        ]);
    }

    /// <summary>Creates one primitive whose indices reference every vertex of each consecutive eight-vertex box.</summary>
    /// <param name="points">Box corners, eight per box, then any further vertices.</param>
    /// <param name="influences">Optional complete skin influences.</param>
    /// <param name="extraIndices">Optional further triangles appended after the boxes' indices.</param>
    /// <returns>A single-primitive mesh.</returns>
    private static SceneMesh Mesh(IEnumerable<Vector3> points, SceneSkinInfluences? influences = null,
        IEnumerable<int>? extraIndices = null)
    {
        var vertices = points.Select(point => new SceneVertex(point, Vector3.UnitZ, Vector4.One, Vector2.Zero))
            .ToArray();
        int[] box = [0, 1, 2, 3, 4, 5, 6, 7, 0];
        var indices = Enumerable.Range(0, vertices.Length / 8)
            .SelectMany(first => box.Select(index => first * 8 + index)).Concat(extraIndices ?? []);
        return new SceneMesh("same", [new ScenePrimitive("same", vertices, indices, skinInfluences: influences)]);
    }

    /// <summary>Lists a box's eight corners by x, y and z minimum/maximum bits.</summary>
    /// <param name="minimum">Lower corner.</param>
    /// <param name="maximum">Upper corner.</param>
    /// <returns>Eight corners.</returns>
    private static IEnumerable<Vector3> Box(Vector3 minimum, Vector3 maximum)
    {
        return Enumerable.Range(0, 8).Select(index => new Vector3((index & 1) == 0 ? minimum.X : maximum.X,
            (index & 2) == 0 ? minimum.Y : maximum.Y, (index & 4) == 0 ? minimum.Z : maximum.Z));
    }

    /// <summary>Publishes the rest pose or the clip's one-second sample.</summary>
    /// <param name="source">The fixture document.</param>
    /// <param name="clip">Whether to sample the turn clip instead of rest.</param>
    /// <returns>A published pose.</returns>
    private static ScenePoseWorkspace Evaluate(ModelDocument source, bool clip)
    {
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        if (clip)
        {
            evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        }
        else
        {
            evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        }

        return pose;
    }

    /// <summary>Converts degrees to radians.</summary>
    /// <param name="degrees">An angle in degrees.</param>
    /// <returns>The angle in radians.</returns>
    private static float Radians(float degrees)
    {
        return degrees * MathF.PI / 180;
    }
}
