// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises complete joint-facing skin deformation through real pose, camera, inspection and selection owners.</summary>
public sealed class ScenePresentedSkinTests
{
    private static readonly Vector3[] TurnedPositions = [new(-1.5f, 0, .25f), new(-.5f, 0, -1.25f), new(-1, 3, -.5f)];
    private static readonly Vector3[] StraightPositions = [new(-.75f, 0, -2), new(1.75f, 0, -2), new(.5f, 3, -2)];

    /// <summary>Each authored inverse bind composes with its independently faced joint; mesh placement is not applied again.</summary>
    [Fact]
    public void DifferentlyFacedJointsUsePresentedPaletteWithoutMeshTransform()
    {
        var source = TwoJointScene();
        var (_, pose) = Rest(source);
        var sourcePositions = pose.GetWorldPositions(0).ToArray();
        var sourceWorlds = pose.WorldMatrices.ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.True(presentation.HasCameraAffectedSkins);
        Assert.True(presentation.IsCameraAffectedSkin(3));
        Assert.False(presentation.IsCameraAffectedSkin(1));
        Assert.False(presentation.IsCameraAffectedSkin(4));
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldPositions(0));

        presentation.Update(pose, TurnedCamera(), TestContext.Current.CancellationToken);

        Near(TurnedPositions, presentation.GetWorldPositions(0).Span);
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(3));
        Assert.Equal(new Vector3(100, 200, 300), presentation.GetWorldTransform(3).Translation);
        Assert.Equal(sourcePositions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(sourceWorlds, pose.WorldMatrices.ToArray());
        Assert.Equal(1, pose.Version);
        // Rigid data still requires its separate presentation correction; this API must not secretly apply it.
        Assert.Equal(pose.GetWorldPositions(1), presentation.GetWorldPositions(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => presentation.GetWorldPositions(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => presentation.IsCameraAffectedSkin(5));
    }

    /// <summary>Camera-only changes recompute the palette absolutely and returning to the same camera reproduces exact bits.</summary>
    [Fact]
    public void CameraOnlyUpdatesDoNotAccumulateOrChangePoseBuffers()
    {
        var source = TwoJointScene();
        var (_, pose) = Rest(source);
        var original = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.False(presentation.HasFrameableGeometry);
        Assert.Null(presentation.MeasureBounds(pose, TestContext.Current.CancellationToken));
        var envelope =
            Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, TestContext.Current.CancellationToken));
        var turned = TurnedCamera();
        presentation.Update(pose, turned, TestContext.Current.CancellationToken);
        var first = presentation.GetWorldPositions(0).ToArray();
        foreach (var point in first)
        {
            Inside(envelope, point);
        }

        presentation.Update(pose, StraightCamera(), TestContext.Current.CancellationToken);
        Near(StraightPositions, presentation.GetWorldPositions(0).Span);
        foreach (var point in presentation.GetWorldPositions(0).Span)
        {
            Inside(envelope, point);
        }

        presentation.Update(pose, turned, TestContext.Current.CancellationToken);

        Assert.Equal(first, presentation.GetWorldPositions(0).ToArray());
        Assert.Equal(3, presentation.Version);
        Assert.Equal(1, pose.Version);
        Assert.Equal(original, pose.GetWorldPositions(0).ToArray());
        presentation.Update(pose, Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitX),
            TestContext.Current.CancellationToken);
        Assert.NotEqual(Matrix4x4.Identity, presentation.GetWorldCorrection(4));
        Assert.Equal(pose.GetWorldPositions(1), presentation.GetWorldPositions(1));
    }

    /// <summary>Morph displacement passes through both faced joint matrices before blending and resets exactly on reseek.</summary>
    [Fact]
    public void MorphRunsBeforeFacingSkinAndRepeatedSamplingResets()
    {
        var source = TwoJointScene(true);
        var (evaluator, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var camera = TurnedCamera();
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var rest = presentation.GetWorldPositions(0).ToArray();
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldPositions(0));
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);

        Near(TurnedPositions.Select(point => point + new Vector3(.5f, 0, -.75f)).ToArray(),
            presentation.GetWorldPositions(0).Span);
        var morphed = presentation.GetWorldPositions(0).ToArray();
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(rest, presentation.GetWorldPositions(0).ToArray());
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(morphed, presentation.GetWorldPositions(0).ToArray());
        Assert.Equal(Vector3.UnitX, source.Meshes[0].Primitives[0].MorphTargets[0].PositionDeltas[0]);
    }

    /// <summary>The ninth normalized influence has independent facing and retains half of the authored contribution.</summary>
    [Fact]
    public void CompleteNineInfluencePaletteRetainsLateFacingJoint()
    {
        var source = NineJointScene();
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitX),
            TestContext.Current.CancellationToken);

        Near([new Vector3(1, 0, -2), new Vector3(2, -1, -2), new Vector3(2.5f, .5f, -2)],
            presentation.GetWorldPositions(0).Span);
        Assert.Equal(9, source.Meshes[0].Primitives[0].SkinInfluences!.InfluencesPerVertex);
        Assert.Equal(.5f, source.Meshes[0].Primitives[0].SkinInfluences!.Weights[8]);
        Assert.True(presentation.IsCameraAffectedSkin(10));
    }

    /// <summary>
    ///     Signed source weights remain explicit unsupported pose inputs rather than being clamped or normalized during
    ///     facing.
    /// </summary>
    [Fact]
    public void SignedWeightsKeepExistingPoseAdmissionBoundary()
    {
        var source = NineJointScene(true);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(source, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken));
        Assert.Equal(-.0625f, source.Meshes[0].Primitives[0].SkinInfluences!.Weights[0]);
    }

    /// <summary>A reflected joint changes skin geometry and winding while the mesh's separate correction stays identity.</summary>
    [Fact]
    public void JointReflectionChangesVerticesAndTriangleWinding()
    {
        var source = new ModelDocument("fixture", "reflected joint", [new SceneDefinition("scene", [0, 2])],
            [
                new SceneNode("skeleton", Matrix4x4.Identity, [1]),
                new SceneNode("joint", Matrix4x4.Identity) { Billboard = Plane(Vector3.UnitX) },
                new SceneNode("skin", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [Triangle(influences: Influences([0], [1]))])],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.Identity], 0)])
        {
            ReflectedFaces = new SceneReflectedFaces(SceneReflectedFaceRule.DrawnWinding, SceneValueProvenance.Authored)
        };
        var (_, pose) = Rest(source);
        var original = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, StraightCamera(), TestContext.Current.CancellationToken);
        var vertices = presentation.GetWorldPositions(0).ToArray();

        Near([new Vector3(1, -1, -2), new Vector3(-1, -1, -2), new Vector3(0, 1, -2)], vertices);
        Near(-Vector3.UnitZ, Vector3.Normalize(Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0])));
        Assert.True(presentation.GetWorldTransform(1).GetDeterminant() < 0);
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(2));
        Assert.Equal(original, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>Canceled requests and undefined joint facing preserve the complete previously published skin and matrices.</summary>
    [Fact]
    public void CanceledAndFailedUpdatesRetainSkinPublication()
    {
        var source = TwoJointScene();
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var camera = TurnedCamera();
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        var positions = presentation.GetWorldPositions(0).ToArray();
        var world = presentation.GetWorldTransform(1);
        var version = presentation.Version;

        Assert.Throws<OperationCanceledException>(() =>
            presentation.Update(pose, StraightCamera(), new CancellationToken(true)));
        Assert.Throws<NotSupportedException>(() => presentation.Update(pose,
            Frame(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitX), TestContext.Current.CancellationToken));

        Assert.Equal(version, presentation.Version);
        Assert.Equal(positions, presentation.GetWorldPositions(0).ToArray());
        Assert.Equal(world, presentation.GetWorldTransform(1));
        Assert.Same(camera, presentation.Camera);
        Assert.Same(pose, presentation.Pose);
        Assert.True(presentation.IsVisible(3));
        presentation.Update(pose, camera, TestContext.Current.CancellationToken);
        Assert.Equal(positions, presentation.GetWorldPositions(0).ToArray());
    }

    /// <summary>Selected position double buffers and palette work count against the constructor's admission budget.</summary>
    [Fact]
    public void AffectedSkinStorageIsBudgetedBeforePublication()
    {
        var source = TwoJointScene();
        var admitted = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        Assert.True(admitted.BufferByteCount >= 384L * source.Nodes.Count + 2 * 3 * 12);
        Assert.Throws<InvalidOperationException>(() => new ScenePresentationWorkspace(source, 0,
            admitted.BufferByteCount - 1, TestContext.Current.CancellationToken));
        var exact = new ScenePresentationWorkspace(source, 0, admitted.BufferByteCount,
            TestContext.Current.CancellationToken);
        Assert.Equal(admitted.BufferByteCount, exact.BufferByteCount);
        Assert.True(exact.HasCameraAffectedSkins);
        Assert.Null(exact.Pose);
    }

    /// <summary>
    ///     Picking and selection edges follow the same joint-presented vertices, and camera-only changes invalidate old
    ///     requests.
    /// </summary>
    [Fact]
    public void TriangleInspectionAndSelectionBoundsUseCurrentPresentedSkin()
    {
        var source = TwoJointScene();
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, TestContext.Current.CancellationToken);
        var provider = Provider(pose);
        Assert.Throws<InvalidOperationException>(() => SceneSelectionGeometry.TryGetBounds(pose, 3, null,
            out _, TestContext.Current.CancellationToken));
        presentation.Update(pose, TurnedCamera(), TestContext.Current.CancellationToken);
        var request = new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            Ray(-1, 1, .1f), InspectionTriangleFaces.Both, presentation, true);
        var hit = Assert.Single(provider.Query(request, TestContext.Current.CancellationToken));
        Assert.Equal(3, provider.GetNodeIndex(hit.Target));
        Near(new Vector3(-1, 1, -.5f), Assert.IsType<Vector3>(hit.Position));
        Assert.InRange(Assert.IsType<double>(hit.Distance), .49999, .50001);
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 3, presentation, out var bounds,
            TestContext.Current.CancellationToken));
        Assert.All(TurnedPositions, point => Assert.True(bounds.ContainsWorldPoint(point)));
        Assert.False(bounds.ContainsWorldPoint(new Vector3(100, 200, 300)));
        Span<Vector3> edges = stackalloc Vector3[SceneSelectionGeometry.EdgeVertexCount];
        SceneSelectionGeometry.WriteEdges(bounds, edges);
        Near(new Vector3(-1.5f, 0, -1.25f), edges.ToArray().Aggregate(Vector3.Min));
        Near(new Vector3(-.5f, 3, .25f), edges.ToArray().Aggregate(Vector3.Max));

        presentation.Update(pose, StraightCamera(), TestContext.Current.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => provider.Query(request, TestContext.Current.CancellationToken));
        Assert.Empty(provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, Ray(-1, 1),
            InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
        var next = Assert.Single(provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
            Ray(.5f, 1),
            InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
        Near(new Vector3(.5f, 1, -2), Assert.IsType<Vector3>(next.Position));
        Assert.True(SceneSelectionGeometry.TryGetBounds(pose, 3, presentation, out var nextBounds,
            TestContext.Current.CancellationToken));
        Assert.All(StraightPositions, point => Assert.True(nextBounds.ContainsWorldPoint(point)));
        Assert.Equal(hit.Target, next.Target);
        Assert.True(bounds.ContainsWorldPoint(new Vector3(-1, 1, -.5f)));
    }

    /// <summary>Creates a scaled plane-facing joint and independently position-facing joint with nonidentity inverse binds.</summary>
    /// <param name="animatedMorph">Whether the skin has a relative X morph sampled from zero to one.</param>
    /// <returns>A complete scene whose unrelated mesh transform would make any double application obvious.</returns>
    private static ModelDocument TwoJointScene(bool animatedMorph = false)
    {
        SceneMorphTarget[] targets = animatedMorph
            ? [new SceneMorphTarget("move", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX])]
            : [];
        SceneAnimation[] animations =
            animatedMorph ? [new SceneAnimation("morph", [new SceneMorphTrack(3, 1, [0, 1], [0, 1])])] : [];
        return new ModelDocument("fixture", "presented skin", [new SceneDefinition("scene", [0, 3, 4])],
            [
                new SceneNode("skeleton", Matrix4x4.Identity, [1, 2]),
                new SceneNode("plane joint", Matrix4x4.CreateScale(2, 3, 1)) { Billboard = Plane() },
                new SceneNode("position joint", Matrix4x4.Identity)
                {
                    Billboard = new SceneBillboard(SceneBillboardAim.CameraPosition, null, true, Vector3.Zero,
                        Vector3.Zero,
                        front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.NodeUp)
                },
                new SceneNode("skin", Matrix4x4.CreateTranslation(100, 200, 300), meshIndex: 0, skinIndex: 0),
                new SceneNode("rigid card", Matrix4x4.CreateTranslation(20, 0, 0), meshIndex: 1) { Billboard = Plane() }
            ],
            [
                new SceneMesh("skin mesh", [Triangle(influences: Influences([0, 1], [.25f, .75f]), morphs: targets)]),
                new SceneMesh("rigid mesh", [Triangle()])
            ], animations: animations,
            skins:
            [
                new SceneSkin("palette", [1, 2],
                    [Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateTranslation(0, 2, 0)], 0)
            ]);
    }

    /// <summary>Authors nine distinct slots with one late camera-facing joint and no implicit weight normalization.</summary>
    /// <param name="signed">Whether to retain a deliberately unsupported negative source lane.</param>
    /// <returns>An immutable full-slot scene with a conspicuous unused mesh transform.</returns>
    private static ModelDocument NineJointScene(bool signed = false)
    {
        var nodes = new List<SceneNode> { new("skeleton", Matrix4x4.Identity, Enumerable.Range(1, 9)) };
        for (var index = 1; index <= 9; index++)
        {
            nodes.Add(new SceneNode("joint", index == 9 ? Matrix4x4.CreateTranslation(4, 0, 0) : Matrix4x4.Identity)
                { Billboard = index == 9 ? Plane() : null });
        }

        nodes.Add(new SceneNode("skin", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0));
        float[] weights = [signed ? -.0625f : .0625f, .0625f, .0625f, .0625f, .0625f, .0625f, .0625f, .0625f, .5f];
        return new ModelDocument("fixture", "complete slots", [new SceneDefinition("scene", [0, 10])], nodes,
            [new SceneMesh("mesh", [Triangle(influences: Influences(Enumerable.Range(0, 9).ToArray(), weights))])],
            skins: [new SceneSkin("skin", Enumerable.Range(1, 9), Enumerable.Repeat(Matrix4x4.Identity, 9), 0)]);
    }

    /// <summary>Declares plane facing with an optional explicit local reflection.</summary>
    /// <param name="reflection">Optional plane normal for reflected local coordinates.</param>
    /// <returns>A fully specified source-neutral camera-plane rule.</returns>
    private static SceneBillboard Plane(Vector3? reflection = null)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null, reflection);
    }

    /// <summary>Separates camera position from plane aim so the two authored facing modes produce different joint matrices.</summary>
    /// <returns>A camera with X-directed position aim and Z-directed plane aim.</returns>
    private static CameraFrame TurnedCamera()
    {
        return Frame(new Vector3(10, 0, 0), -Vector3.UnitZ, Vector3.UnitY);
    }

    /// <summary>Aligns both joint facing modes with their original positive-Z fronts.</summary>
    /// <returns>A complete camera frame without authored roll.</returns>
    private static CameraFrame StraightCamera()
    {
        return Frame(new Vector3(0, 0, 10), -Vector3.UnitZ, Vector3.UnitY);
    }

    /// <summary>Creates an actual immutable camera with bounded positive clip distances.</summary>
    /// <param name="eye">The document-space eye.</param>
    /// <param name="forward">The view direction.</param>
    /// <param name="up">The roll reference.</param>
    /// <returns>The portable camera consumed by joint presentation.</returns>
    private static CameraFrame Frame(Vector3 eye, Vector3 forward, Vector3 up)
    {
        return new CameraFrame(new CameraPose(eye, forward, up), CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Compares independently authored expected geometry with the real presented buffer.</summary>
    /// <param name="expected">Expected vertices in original source order.</param>
    /// <param name="actual">Borrowed current output.</param>
    private static void Near(Vector3[] expected, ReadOnlySpan<Vector3> actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (var index = 0; index < expected.Length; index++)
        {
            Near(expected[index], actual[index]);
        }
    }

    /// <summary>Checks the independently presented position against the finite camera-independent framing envelope.</summary>
    /// <param name="bounds">The conservative source-pose envelope.</param>
    /// <param name="point">An actual camera-presented vertex.</param>
    private static void Inside(Bounds3 bounds, Vector3 point)
    {
        Assert.InRange(point.X, bounds.Minimum.X - .0001f, bounds.Maximum.X + .0001f);
        Assert.InRange(point.Y, bounds.Minimum.Y - .0001f, bounds.Maximum.Y + .0001f);
        Assert.InRange(point.Z, bounds.Minimum.Z - .0001f, bounds.Maximum.Z + .0001f);
    }

    /// <summary>Allows only the small Float32 error introduced by camera basis and matrix composition.</summary>
    /// <param name="expected">Independent expected coordinate.</param>
    /// <param name="actual">Actual published coordinate.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .0001f);
    }
}
