// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises typed billboard facing through real pose sampling and transactional camera presentation.</summary>
public sealed class SceneTypedBillboardPresentationTests
{
    /// <summary>Animation precedes facing, descendants inherit its result, and camera changes never accumulate into the pose.</summary>
    [Fact]
    public void SampledParentRotationAndCameraChangesRetainAbsoluteChildTransforms()
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        var source = Document([
                new SceneNode("parent", new SceneTrs(new Vector3(5, 0, 0), Quaternion.Identity, Vector3.One), [1])
                    { Billboard = Position(SceneBillboardRoll.NodeUp) },
                new SceneNode("child", Matrix4x4.CreateTranslation(1, 0, 0), meshIndex: 0)
            ],
            [
                new SceneAnimation("turn", [], transformTracks:
                [
                    new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1],
                        [0, 0, 0, 1, turn.X, turn.Y, turn.Z, turn.W])
                ])
            ]);
        var (evaluator, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var firstCamera = Frame(new Vector3(5, 0, 10), -Vector3.UnitZ, Vector3.UnitY);
        presentation.Update(pose, firstCamera, TestContext.Current.CancellationToken);
        Near(new Vector3(6, 0, 0), presentation.GetWorldTransform(1).Translation);

        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var sampledWorlds = pose.WorldMatrices.ToArray();
        var sampledPositions = pose.GetWorldPositions(0).ToArray();
        var poseVersion = pose.Version;
        presentation.Update(pose, firstCamera, TestContext.Current.CancellationToken);
        Near(new Vector3(5, 1, 0), presentation.GetWorldTransform(1).Translation);
        var firstWorld = presentation.GetWorldTransform(1);
        presentation.Update(pose, Frame(new Vector3(5, 10, 0), -Vector3.UnitY, Vector3.UnitZ),
            TestContext.Current.CancellationToken);
        Near(new Vector3(5, 0, -1), presentation.GetWorldTransform(1).Translation);
        presentation.Update(pose, firstCamera, TestContext.Current.CancellationToken);
        Assert.Equal(firstWorld, presentation.GetWorldTransform(1));
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(sampledWorlds, pose.WorldMatrices.ToArray());
        Assert.Equal(sampledPositions, pose.GetWorldPositions(0).ToArray());
        Assert.True(presentation.IsBillboard(1));

        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, firstCamera, TestContext.Current.CancellationToken);
        Near(new Vector3(6, 0, 0), presentation.GetWorldTransform(1).Translation);
        Assert.Equal(Matrix4x4.CreateTranslation(1, 0, 0), source.Nodes[1].LocalTransform);
    }

    /// <summary>Facing maps a local pivot to the document anchor and composes descendants after that placement.</summary>
    [Fact]
    public void PivotAnchorAndNonuniformScalePropagateToDescendants()
    {
        var pivot = new Vector3(1, 2, 3);
        var source = Document([
            new SceneNode("parent", Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateTranslation(10, 20, 30), [1])
                { Billboard = Plane(pivot, new Vector3(5, 6, 7)) },
            new SceneNode("at pivot", Matrix4x4.CreateTranslation(pivot), meshIndex: 0)
        ]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(10, 20, 60), -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);

        var world = presentation.GetWorldTransform(0);
        Near(new Vector3(13, 20, 25), world.Translation);
        Near(new Vector3(15, 26, 37), Vector3.Transform(pivot, world));
        Near(new Vector3(15, 26, 37), presentation.GetWorldTransform(1).Translation);
        Near(new Vector3(2, 0, 0), Vector3.TransformNormal(Vector3.UnitX, world));
        Near(new Vector3(0, 3, 0), Vector3.TransformNormal(Vector3.UnitY, world));
        Near(new Vector3(0, 0, 4), Vector3.TransformNormal(Vector3.UnitZ, world));
    }

    /// <summary>A local reflection reaches posed positions and normals without concealing the final drawn winding sign.</summary>
    [Fact]
    public void ReflectedCorrectionRetainsNormalAndWindingDistinction()
    {
        var faces = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.Authored);
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, Vector3.UnitX);
        var source = new ModelDocument("fixture", "reflected typed facing", [new SceneDefinition("scene", [0])],
            [new SceneNode("card", Matrix4x4.CreateScale(2, 3, 4), meshIndex: 0) { Billboard = billboard }],
            [new SceneMesh("mesh", [Triangle(0)])]) { ReflectedFaces = faces };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(source, TestContext.Current.CancellationToken));
        var (_, pose) = Rest(source);
        var positions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        var world = presentation.GetWorldTransform(0);
        var correction = presentation.GetWorldCorrection(0);
        var a = Vector3.Transform(positions[0], correction);
        var b = Vector3.Transform(positions[1], correction);
        var c = Vector3.Transform(positions[2], correction);

        Near(new Vector3(2, -3, 0), a);
        Near(new Vector3(-2, -3, 0), b);
        Near(new Vector3(0, 3, 0), c);
        Assert.True(world.GetDeterminant() < 0);
        Assert.InRange(correction.GetDeterminant(), -1.00001f, -.99999f);
        Assert.True(Matrix4x4.Invert(world, out var inverse));
        var normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, Matrix4x4.Transpose(inverse)));
        Near(Vector3.UnitZ, normal);
        Near(-Vector3.UnitZ, Vector3.Normalize(Vector3.Cross(b - a, c - a)));
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Same(faces, source.ReflectedFaces);
        Assert.Equal(SceneReflectedFaceRule.DrawnWinding, source.ReflectedFaces!.Rule);
    }

    /// <summary>A nested billboard aims from the origin produced by its faced parent, then moves its own descendants once.</summary>
    [Fact]
    public void NestedFacingUsesPresentedParentBeforeIndependentChildAim()
    {
        var source = Document([
            new SceneNode("parent", Matrix4x4.CreateTranslation(10, 0, 0), [1]) { Billboard = Plane() },
            new SceneNode("nested", Matrix4x4.CreateTranslation(2, 0, 0), [2])
                { Billboard = Position(SceneBillboardRoll.CameraSwung) },
            new SceneNode("tip", Matrix4x4.CreateTranslation(0, 0, 3), meshIndex: 0)
        ]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var camera = Frame(new Vector3(10, 0, 10), -Vector3.UnitZ, Vector3.UnitX);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var childOrigin = new Vector3(10, -2, 0);
        var childAim = Vector3.Normalize(new Vector3(0, 2, 10));
        Near(childOrigin, presentation.GetWorldTransform(1).Translation);
        Near(childAim, Vector3.TransformNormal(Vector3.UnitZ, presentation.GetWorldTransform(1)));
        Near(childOrigin + 3 * childAim, presentation.GetWorldTransform(2).Translation);
        var first = presentation.GetWorldTransform(2);
        presentation.Update(pose, Frame(new Vector3(10, 0, 10), -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(first, presentation.GetWorldTransform(2));
        Near(new Vector3(12, 0, 3), pose.WorldMatrices.Span[2].Translation);
    }

    /// <summary>Camera-independent framing contains offset nested pivots under different facing directions and camera roll.</summary>
    [Fact]
    public void PreviewBoundsConservativelyContainNestedPivotAndAnchorOffsets()
    {
        var source = Document([
            new SceneNode("outer", Matrix4x4.CreateTranslation(10, 0, 0), [1])
                { Billboard = Plane(new Vector3(2, 0, 0), new Vector3(3, 0, 0)) },
            new SceneNode("inner", Matrix4x4.CreateTranslation(4, 0, 0), [2])
                { Billboard = Plane(new Vector3(0, 1, 0), new Vector3(0, 5, 0)) },
            new SceneNode("geometry", Matrix4x4.CreateTranslation(0, 0, 2), meshIndex: 0)
        ]);
        var (_, pose) = Rest(source);
        var originalPositions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.False(presentation.HasFrameableGeometry);
        Assert.True(presentation.HasPreviewGeometry);
        Assert.Null(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken));
        var bounds =
            Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
        var eye = new Vector3(20, 15, 30);
        presentation.Update(pose, Frame(eye, -Vector3.UnitZ, Vector3.UnitY), TestContext.Current.CancellationToken);
        Near(new Vector3(15, 4, 2), presentation.GetWorldTransform(2).Translation);
        foreach (var camera in new[]
                 {
                     Frame(eye, -Vector3.UnitZ, Vector3.UnitY), Frame(eye, -Vector3.UnitZ, Vector3.UnitX),
                     Frame(eye, -Vector3.UnitX, Vector3.UnitY), Frame(eye, -Vector3.UnitY, Vector3.UnitZ)
                 })
        {
            presentation.Update(pose, camera, TestContext.Current.CancellationToken);
            var correction = presentation.GetWorldCorrection(2);
            foreach (var position in pose.GetWorldPositions(0).Span)
            {
                Inside(bounds, Vector3.Transform(position, correction));
            }
        }

        var repeated =
            Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
        Assert.Equal(bounds.Minimum, repeated.Minimum);
        Assert.Equal(bounds.Maximum, repeated.Maximum);
        Assert.Equal(originalPositions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Preview framing includes the unfaced source geometry even when its anchor is far from the local pivot.</summary>
    [Fact]
    public void PreviewBoundsContainBothNearCameraFallbackAndFacedAnchorPlacement()
    {
        var origin = new Vector3(3, 4, 5);
        var pivot = new Vector3(10, 0, 0);
        var offset = new Vector3(100, 0, 0);
        var transform = Matrix4x4.CreateTranslation(origin);
        var declaration = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, pivot, offset,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null, unfacedDistanceSquared: 1);
        var source = Document([new SceneNode("near-camera card", transform, meshIndex: 0) { Billboard = declaration }]);
        var (_, pose) = Rest(source);
        var sourcePositions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var bounds =
            Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
        var anchor = origin + offset;
        var near = Frame(anchor + .5f * Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY);

        presentation.Update(pose, near, TestContext.Current.CancellationToken);
        Assert.Equal(transform, presentation.GetWorldTransform(0));
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(0));
        foreach (var point in sourcePositions)
        {
            Inside(bounds, point);
        }

        presentation.Update(pose, Frame(anchor + 10 * Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitY),
            TestContext.Current.CancellationToken);
        Near(new Vector3(93, 4, 5), presentation.GetWorldTransform(0).Translation);
        Near(anchor, Vector3.Transform(pivot, presentation.GetWorldTransform(0)));
        foreach (var point in sourcePositions)
        {
            Inside(bounds, Vector3.Transform(point, presentation.GetWorldCorrection(0)));
        }

        presentation.Update(pose, near, TestContext.Current.CancellationToken);
        Assert.Equal(transform, presentation.GetWorldTransform(0));
        Assert.Equal(sourcePositions, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>
    ///     An unfaced rotated, nonuniform node keeps its exact sampled matrix and inherited correction through
    ///     descendants and reseeking.
    /// </summary>
    /// <param name="inheritedFacing">Whether an ancestor supplies a nonidentity presentation correction.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NearCameraFallbackPreservesExactWorldAndInheritedCorrection(bool inheritedFacing)
    {
        var rotation = Quaternion.CreateFromYawPitchRoll(.37f, -.42f, .18f);
        var anchorOffset = new Vector3(2, -3, 1);
        var source = Document([
                new SceneNode("ancestor", Matrix4x4.Identity, [1]) { Billboard = inheritedFacing ? Plane() : null },
                new SceneNode("near card", new SceneTrs(new Vector3(3, 4, 5), rotation, new Vector3(1.2f, 2.3f, .7f)),
                    [2])
                {
                    Billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true,
                        new Vector3(1, -2, .5f), anchorOffset,
                        null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.CameraSwung, null,
                        Vector3.UnitX, unfacedDistanceSquared: 1)
                },
                new SceneNode("descendant", Matrix4x4.CreateTranslation(1, 2, 3), meshIndex: 0)
            ],
            [
                new SceneAnimation("move", [], transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [3, 4, 5, 6, 7, 8])])
            ]);
        var (evaluator, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var inherited = inheritedFacing
            ? new Matrix4x4(0, -1, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1)
            : Matrix4x4.Identity;
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        var originalWorld = pose.WorldMatrices.Span[1] * inherited;
        var originalDescendant = pose.WorldMatrices.Span[2] * inherited;

        foreach (var time in new[] { 0f, 1f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var expected = pose.WorldMatrices.Span[1] * inherited;
            var descendant = pose.WorldMatrices.Span[2] * inherited;
            var sampledPositions = pose.GetWorldPositions(0).ToArray();
            var anchor = expected.Translation + anchorOffset;
            presentation.Update(pose, Frame(anchor + 10 * Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX),
                TestContext.Current.CancellationToken);
            presentation.Update(pose, Frame(anchor + .25f * Vector3.UnitZ, -Vector3.UnitZ, Vector3.UnitX),
                TestContext.Current.CancellationToken);

            Assert.Equal(expected, presentation.GetWorldTransform(1));
            Assert.Equal(inherited, presentation.GetWorldCorrection(1));
            Assert.Equal(descendant, presentation.GetWorldTransform(2));
            Assert.Equal(inherited, presentation.GetWorldCorrection(2));
            Assert.Equal(sampledPositions, pose.GetWorldPositions(0).ToArray());
        }

        Assert.Equal(originalWorld, presentation.GetWorldTransform(1));
        Assert.Equal(originalDescendant, presentation.GetWorldTransform(2));
    }

    /// <summary>Canceled and geometrically undefined camera changes retain the last complete publication.</summary>
    [Fact]
    public void CanceledAndDegenerateUpdatesKeepPriorPublication()
    {
        var source = Document([
            new SceneNode("card", Matrix4x4.Identity, meshIndex: 0)
                { Billboard = Position(SceneBillboardRoll.CameraSwung) }
        ]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var camera = Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var world = presentation.GetWorldTransform(0);
        var correction = presentation.GetWorldCorrection(0);
        var version = presentation.Version;

        Assert.Throws<OperationCanceledException>(() => presentation.Update(pose,
            Frame(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY), new CancellationToken(true)));
        Assert.Throws<NotSupportedException>(() => presentation.Update(pose,
            Frame(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY), TestContext.Current.CancellationToken));
        Assert.Equal(version, presentation.Version);
        Assert.Same(camera, presentation.Camera);
        Assert.Same(pose, presentation.Pose);
        Assert.Equal(world, presentation.GetWorldTransform(0));
        Assert.Equal(correction, presentation.GetWorldCorrection(0));
        Assert.True(presentation.IsVisible(0));
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(version + 1, presentation.Version);
        Assert.Equal(world, presentation.GetWorldTransform(0));
    }

    /// <summary>Pre-facing pose sampling retains an unknown typed rule, while presentation refuses to invent its semantics.</summary>
    [Fact]
    public void UnknownTypedFacingFailsClosedWithoutChangingPreFacingPose()
    {
        var declaration = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 987);
        var source = Document([
            new SceneNode("unknown", Matrix4x4.CreateTranslation(3, 4, 5), meshIndex: 0)
                { Billboard = declaration }
        ]);
        var (_, pose) = Rest(source);
        var positions = pose.GetWorldPositions(0).ToArray();
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
        Assert.Equal(new Vector3(3, 4, 5), pose.WorldMatrices.Span[0].Translation);
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Same(declaration, source.Nodes[0].Billboard);
    }

    /// <summary>Facing the skinned mesh itself remains unsupported; joint-facing deformation has separate coverage.</summary>
    [Fact]
    public void CameraAffectedSkinMeshRemainsExplicitlyUnsupported()
    {
        var source = new ModelDocument("fixture", "skin under typed facing",
            [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("facing ancestor", Matrix4x4.Identity, [2]) { Billboard = Plane() },
                new SceneNode("joint", Matrix4x4.Identity),
                new SceneNode("skin", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [Triangle(0, influences: Influences([0], [1]))])],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity])]);
        var (_, pose) = Rest(source);
        Assert.True(pose.HasPose);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Builds a one-root hierarchy with real indexed geometry and optional authored animation.</summary>
    /// <param name="nodes">Parent-before-child source nodes.</param>
    /// <param name="animations">Optional source channels.</param>
    /// <returns>An immutable document whose only scene starts at node zero.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "typed facing", [new SceneDefinition("scene", [0])], nodes,
            [new SceneMesh("mesh", [Triangle(0)])], animations: animations);
    }

    /// <summary>Declares source-neutral camera-plane facing with explicit local front and up.</summary>
    /// <param name="pivot">Local point mapped to the anchor.</param>
    /// <param name="anchor">Document offset from the sampled origin.</param>
    /// <returns>A complete typed plane-facing declaration.</returns>
    private static SceneBillboard Plane(Vector3 pivot = default, Vector3 anchor = default)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, pivot, anchor, front: Vector3.UnitZ,
            up: Vector3.UnitY, roll: SceneBillboardRoll.Camera);
    }

    /// <summary>Declares camera-position facing with a supplied established roll policy.</summary>
    /// <param name="roll">The typed roll behavior.</param>
    /// <returns>A complete source-neutral declaration.</returns>
    private static SceneBillboard Position(SceneBillboardRoll roll)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: roll);
    }

    /// <summary>Creates the actual immutable camera consumed by presentation.</summary>
    /// <param name="eye">Document eye position.</param>
    /// <param name="forward">Viewing direction.</param>
    /// <param name="up">Roll reference.</param>
    /// <returns>A perspective frame with positive clipping distances.</returns>
    private static CameraFrame Frame(Vector3 eye, Vector3 forward, Vector3 up)
    {
        return new CameraFrame(new CameraPose(eye, forward, up), CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Checks an independently expected vector with a small Float32 matrix-composition allowance.</summary>
    /// <param name="expected">Geometric expectation.</param>
    /// <param name="actual">Published transform or position.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .0001f);
    }

    /// <summary>Checks that a presented vertex stays within its conservative camera-independent bounds.</summary>
    /// <param name="bounds">Published preview envelope.</param>
    /// <param name="point">Actual presented vertex.</param>
    private static void Inside(Bounds3 bounds, Vector3 point)
    {
        Assert.InRange(point.X, bounds.Minimum.X - .0001f, bounds.Maximum.X + .0001f);
        Assert.InRange(point.Y, bounds.Minimum.Y - .0001f, bounds.Maximum.Y + .0001f);
        Assert.InRange(point.Z, bounds.Minimum.Z - .0001f, bounds.Maximum.Z + .0001f);
    }
}
