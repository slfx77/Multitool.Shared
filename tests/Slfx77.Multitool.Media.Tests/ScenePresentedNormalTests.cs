// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.SceneNormalTestScenes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Exercises camera-dependent joint normal palettes against independent affine expectations and actual pose
///     publication.
/// </summary>
public sealed class ScenePresentedNormalTests
{
    /// <summary>
    ///     Five authored slots and inverse binds contribute before normal inversion, while tangent vectors retain the
    ///     forward map.
    /// </summary>
    [Fact]
    public void CameraOnlyUpdatesUseCompletePresentedPaletteWithoutChangingBorrowedNormals()
    {
        var source = Document();
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var borrowed = evaluator.CreateWorkspace(pose, token);
        evaluator.Evaluate(pose, borrowed, token);
        var presented = evaluator.CreateWorkspace(pose, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        var skin = Instance(pose, 6);
        var rigid = Instance(pose, 7);
        var ordinarySkin = Instance(pose, 9);
        var oldNormals = borrowed.GetWorldNormals(skin).ToArray();
        var oldPositions = pose.GetWorldPositions(skin).ToArray();
        var oldWorlds = pose.WorldMatrices.ToArray();
        var poseVersion = pose.Version;
        // Weights [.5, .125, .125, .125, .125] select joints [4, 0, 3, 1, 2].
        // Their mean scale (3.75, 4.75, 5.75) follows the bind scale (2, 1, .5).
        var scale = new Vector3(7.5f, 4.75f, 2.875f);
        var localNormal = Vector3.Normalize(Vector3.One);
        var tangentScale = 1 / MathF.Sqrt(2);
        foreach (var side in new[] { false, true, false })
        {
            presentation.Update(pose, Camera(side), token);
            evaluator.EvaluatePresentation(pose, presented, presentation, token);
            var normal = Vector3.Normalize(Vector3.One / scale);
            var tangent = new Vector3(scale.X, -scale.Y, 0) * tangentScale;
            var bitangent = new Vector3(-scale.X, -scale.Y, 2 * scale.Z) * localNormal.X * tangentScale;
            Near(Turn(normal, side), presented.GetWorldNormals(skin).Span[0]);
            Close(Turn(tangent, side), presented.GetWorldTangents(skin).Span[0]);
            Close(Turn(bitangent, side), presented.GetWorldBitangents(skin).Span[0]);
            Assert.Equal(SceneNormalStatus.Defined, presented.GetStatus(skin));
            Assert.Equal(borrowed.GetWorldNormals(rigid).ToArray(), presented.GetWorldNormals(rigid).ToArray());
            Assert.Equal(borrowed.GetWorldTangents(rigid).ToArray(), presented.GetWorldTangents(rigid).ToArray());
            Assert.Equal(borrowed.GetWorldNormals(ordinarySkin).ToArray(),
                presented.GetWorldNormals(ordinarySkin).ToArray());
            Assert.Equal(borrowed.GetWorldTangents(ordinarySkin).ToArray(),
                presented.GetWorldTangents(ordinarySkin).ToArray());
            Assert.Same(presentation, presented.Presentation);
            Assert.Equal(presentation.Version, presented.PresentationVersion);
            Assert.Equal(poseVersion, presented.PoseVersion);
        }

        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(oldWorlds, pose.WorldMatrices.ToArray());
        Assert.Equal(oldPositions, pose.GetWorldPositions(skin).ToArray());
        Assert.Equal(oldNormals, borrowed.GetWorldNormals(skin).ToArray());
        Assert.Null(borrowed.Presentation);
        Assert.Equal(0, borrowed.PresentationVersion);
        evaluator.Evaluate(pose, presented, token);
        Assert.Equal(oldNormals, presented.GetWorldNormals(skin).ToArray());
        Assert.Null(presented.Presentation);
        Assert.Equal(0, presented.PresentationVersion);
    }

    /// <summary>Absolute morph directions precede the camera-dependent skin map, including the authored bitangent sign.</summary>
    [Fact]
    public void MorphedDirectionsReseekThroughPresentedJointsWithoutAccumulation()
    {
        var source = Document(true);
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        var skin = Instance(pose, 6);
        foreach (var time in new[] { 1f, 0f, 1f })
        {
            poseEvaluator.EvaluateClip(pose, 0, time, token);
            presentation.Update(pose, Camera(true), token);
            evaluator.EvaluatePresentation(pose, normals, presentation, token);
            if (time == 1)
            {
                Near(Vector3.UnitY, normals.GetWorldNormals(skin).Span[0]);
                Close(new Vector3(2.875f, 0, 0), normals.GetWorldTangents(skin).Span[0]);
                Close(new Vector3(0, 0, 7.5f), normals.GetWorldBitangents(skin).Span[0]);
            }
            else
            {
                Near(Vector3.Normalize(new Vector3(1 / 2.875f, 1 / 4.75f, -1 / 7.5f)),
                    normals.GetWorldNormals(skin).Span[0]);
                Close(new Vector3(0, -4.75f, -7.5f) / MathF.Sqrt(2), normals.GetWorldTangents(skin).Span[0]);
            }

            Assert.Equal(time, normals.SampleTimeSeconds);
            Assert.Equal(pose.Version, normals.PoseVersion);
            Assert.Equal(presentation.Version, normals.PresentationVersion);
        }
    }

    /// <summary>
    ///     Canceled work, stale presentation and another pose identity retain all published normal values and version
    ///     metadata.
    /// </summary>
    [Fact]
    public void CancellationAndStalePresentationPreservePreviousPublication()
    {
        var source = Document();
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.EvaluatePresentation(pose, normals, presentation, token));
        presentation.Update(pose, Camera(false), token);
        evaluator.EvaluatePresentation(pose, normals, presentation, token);
        var skin = Instance(pose, 6);
        var retained = normals.GetWorldNormals(skin);
        var expected = retained.ToArray();
        var diagnostic = normals.GetDiagnostic(skin);
        presentation.Update(pose, Camera(true), token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            evaluator.EvaluatePresentation(pose, normals, presentation, canceled.Token));
        poseEvaluator.EvaluateRest(pose, token);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.EvaluatePresentation(pose, normals, presentation, token));
        var otherPose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(otherPose, token);
        presentation.Update(otherPose, Camera(false), token);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.EvaluatePresentation(pose, normals, presentation, token));
        Assert.Equal(expected, retained.ToArray());
        Assert.Equal(expected, normals.GetWorldNormals(skin).ToArray());
        Assert.Equal(diagnostic, normals.GetDiagnostic(skin));
        Assert.Equal(1, normals.Version);
        Assert.Equal(1, normals.PoseVersion);
        Assert.Equal(1, normals.PresentationVersion);
        Assert.Same(presentation, normals.Presentation);
        presentation.Update(pose, Camera(true), token);
        evaluator.EvaluatePresentation(pose, normals, presentation, token);
        Assert.Equal(2, normals.Version);
        Assert.Equal(pose.Version, normals.PoseVersion);
        Assert.Equal(presentation.Version, normals.PresentationVersion);
    }

    /// <summary>
    ///     Foreign document identity is rejected even when it has identical source contents and matching local version
    ///     numbers.
    /// </summary>
    [Fact]
    public void PresentationRequiresExactDocumentIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        var foreign = Document();
        var otherEvaluator = new ScenePoseEvaluator(foreign, token);
        var otherPose = otherEvaluator.CreateWorkspace(0, token);
        otherEvaluator.EvaluateRest(otherPose, token);
        var otherPresentation = new ScenePresentationWorkspace(foreign, 0, token);
        otherPresentation.Update(otherPose, Camera(false), token);
        Assert.Throws<ArgumentException>(() => evaluator.EvaluatePresentation(pose, normals, otherPresentation, token));
        Assert.False(normals.HasNormals);
    }

    /// <summary>Repeated presented evaluations reuse the existing palette scratch and both normal banks without allocating.</summary>
    [Fact]
    public void PresentedEvaluationAllocatesNoManagedArraysOrObjects()
    {
        var source = Document();
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        presentation.Update(pose, Camera(true), token);
        for (var index = 0; index < 32; index++)
        {
            evaluator.EvaluatePresentation(pose, normals, presentation, token);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            evaluator.EvaluatePresentation(pose, normals, presentation, token);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Equal(132, normals.Version);
        Assert.Equal(1, normals.PresentationVersion);
    }

    /// <summary>Creates a five-slot skin under facing joints, a rigid faced draw and an ordinary one-joint skin.</summary>
    /// <param name="morph">Whether the affected skin includes an authored normal/tangent morph clip.</param>
    /// <returns>A lit three-draw scene with fixed topology and independently calculable diagonal palettes.</returns>
    private static ModelDocument Document(bool morph = false)
    {
        var normal = Vector3.Normalize(Vector3.One);
        var tangent = Vector3.Normalize(new Vector3(1, -1, 0));
        var basis = new SceneTangents(Enumerable.Repeat(new Vector4(tangent, -1), 3));
        var influences = new SceneSkinInfluences(5,
            Enumerable.Range(0, 3).SelectMany(_ => new[] { 4, 0, 3, 1, 2 }),
            Enumerable.Range(0, 3).SelectMany(_ => new[] { .5f, .125f, .125f, .125f, .125f }));
        var target = new SceneMorphTarget("directions", new Vector3[3],
            Enumerable.Repeat(Vector3.UnitY - normal, 3), Enumerable.Repeat(Vector3.UnitZ - tangent, 3));
        var nodes = new List<SceneNode>
        {
            new("facing", Matrix4x4.Identity, [1, 2, 3, 4, 5, 7])
            {
                Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                    front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera)
            }
        };
        for (var index = 1; index <= 5; index++)
        {
            nodes.Add(new SceneNode("joint", Matrix4x4.CreateScale(index, index + 1, index + 2)));
        }

        nodes.Add(new SceneNode("affected skin", Matrix4x4.CreateScale(7, 11, 13), meshIndex: 0, skinIndex: 0));
        nodes.Add(new SceneNode("rigid faced draw", Matrix4x4.CreateScale(2, 3, 4), meshIndex: 1));
        nodes.Add(new SceneNode("ordinary joint", Matrix4x4.CreateScale(2, 3, 4)));
        nodes.Add(new SceneNode("ordinary skin", Matrix4x4.Identity, meshIndex: 2, skinIndex: 1));
        return new ModelDocument("fixture", "presented normals", [new SceneDefinition("scene", [0, 6, 8, 9])], nodes,
            [
                new SceneMesh("affected", [
                    new ScenePrimitive("triangle", Vertices(normal), [0, 1, 2], 0,
                        morphTargets: morph ? [target] : [], skinInfluences: influences, tangents: basis)
                ]),
                new SceneMesh("rigid",
                    [new ScenePrimitive("triangle", Vertices(normal), [0, 1, 2], 0, tangents: basis)]),
                new SceneMesh("ordinary", [
                    new ScenePrimitive("triangle", Vertices(normal), [0, 1, 2], 0,
                        skinInfluences: new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]), tangents: basis)
                ])
            ],
            [new SceneMaterial("lit", Vector4.One, unlit: false)],
            skins:
            [
                new SceneSkin("five joints", [1, 2, 3, 4, 5], Enumerable.Repeat(Matrix4x4.CreateScale(2, 1, .5f), 5)),
                new SceneSkin("ordinary", [8], [Matrix4x4.Identity])
            ],
            animations: morph ? [new SceneAnimation("directions", [new SceneMorphTrack(6, 1, [0, 1], [0, 1])])] : []);
    }

    /// <summary>Finds the exact draw instance without assuming hierarchy traversal order.</summary>
    /// <param name="pose">The retained selected instance domain.</param>
    /// <param name="node">The original source node identity.</param>
    /// <returns>The unique draw's index.</returns>
    private static int Instance(ScenePoseWorkspace pose, int node)
    {
        return Enumerable.Range(0, pose.Instances.Count).Single(index => pose.Instances[index].NodeIndex == node);
    }

    /// <summary>Creates canonical front and side cameras with a known quarter-turn basis.</summary>
    /// <param name="side">Whether front becomes positive X instead of positive Z.</param>
    /// <returns>The actual presentation camera.</returns>
    private static CameraFrame Camera(bool side)
    {
        return new CameraFrame(
            new CameraPose(side ? new Vector3(10, 0, 0) : new Vector3(0, 0, 10), side ? -Vector3.UnitX : -Vector3.UnitZ,
                Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Applies the independently known row-vector quarter turn: X to negative Z and Z to X.</summary>
    /// <param name="value">The expected original vector.</param>
    /// <param name="side">Whether the quarter turn applies.</param>
    /// <returns>The analytic transformed vector.</returns>
    private static Vector3 Turn(Vector3 value, bool side)
    {
        return side ? new Vector3(value.Z, value.Y, -value.X) : value;
    }

    /// <summary>Compares raw tangent lengths and directions without incorrectly requiring unit output.</summary>
    /// <param name="expected">The analytic forward-transformed vector.</param>
    /// <param name="actual">The published raw vector.</param>
    private static void Close(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .00001f);
    }
}
