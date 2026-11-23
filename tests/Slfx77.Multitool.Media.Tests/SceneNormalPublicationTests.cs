using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Media.Tests.SceneNormalTestScenes;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks source identity, reference-domain diagnostics and bounded transactional normal publication through
///     actual pose sampling.
/// </summary>
public sealed class SceneNormalPublicationTests
{
    /// <summary>
    ///     Zero-scale frames produce a draw diagnostic and recover at later absolute samples without poisoning pose or
    ///     normal state.
    /// </summary>
    [Fact]
    public void AbsoluteZeroScaleAndRecoveryPreservePoseMetadata()
    {
        var source = AnimatedScale();
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var normals = evaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        Assert.False(normals.HasNormals);
        Assert.Throws<InvalidOperationException>(() => normals.GetWorldNormals(0));
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken));
        Assert.Same(pose.Instances, normals.Instances);
        foreach (var time in new[] { 2f, 0f, 1f, 2f, 0f })
        {
            poseEvaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
            Assert.Equal(pose.Version, normals.PoseVersion);
            Assert.Equal(pose.Version, normals.Version);
            Assert.Equal(0, normals.ClipIndex);
            Assert.Equal(time, normals.SampleTimeSeconds);
            Assert.Equal(9f, normals.AuthoredDurationSeconds);
            if (time == 1)
            {
                Assert.Equal(SceneNormalStatus.SingularMap, normals.GetStatus(0));
                Assert.Equal(3, normals.GetDiagnostic(0).AffectedVertexCount);
                Assert.All(normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
            }
            else
            {
                Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(0));
                Assert.Equal(0, normals.GetDiagnostic(0).AffectedVertexCount);
                Assert.Equal(-1, normals.GetDiagnostic(0).FirstAffectedVertexIndex);
                Near(Vector3.Normalize(new Vector3(time == 2 ? -1 : 1, 1, 0)), normals.GetWorldNormals(0).Span[0]);
            }
        }

        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        Assert.Equal(5, normals.PoseVersion);
        Assert.Equal(6, normals.Version);
        poseEvaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        Assert.Null(normals.ClipIndex);
        Assert.Null(normals.AuthoredDurationSeconds);
        Assert.Equal(0, normals.SampleTimeSeconds);
    }

    /// <summary>Reference masks deduplicate repeated triangle indices and ignore an unused vertex's singular map.</summary>
    [Fact]
    public void UnusedSingularVertexDoesNotDisableTheLitDraw()
    {
        var result = Evaluate(ReferenceDomain(false));
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.Defined, 3, 0, 0, 0, -1),
            result.Normals.GetDiagnostic(0));
        Assert.Equal(4, result.Normals.GetWorldNormals(0).Length);
        Near(Vector3.UnitZ, result.Normals.GetWorldNormals(0).Span[0]);
        Assert.Equal(Vector3.Zero, result.Normals.GetWorldNormals(0).Span[3]);
        Assert.Equal(6, result.Pose.Document.Meshes[0].Primitives[0].Indices.Count);
    }

    /// <summary>One referenced invalid vertex zeros the entire lit draw, including earlier valid directions.</summary>
    [Fact]
    public void ReferencedFailureZerosTheCompleteDraw()
    {
        var result = Evaluate(ReferenceDomain(true));
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.SingularMap, 4, 1, 0, 0, 3),
            result.Normals.GetDiagnostic(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
    }

    /// <summary>Explicit unlit material bypasses the same singular map without fabricating a defined direction or failure.</summary>
    [Fact]
    public void UnlitBypassesSingularMapAdmission()
    {
        var result = Evaluate(Rigid(Matrix4x4.CreateScale(0), Vector3.UnitZ, true));
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.Unlit, 3, 0, 0, 0, -1),
            result.Normals.GetDiagnostic(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
    }

    /// <summary>
    ///     Distinct failures are counted once per referenced vertex and first-failure selection follows original vertex
    ///     order.
    /// </summary>
    [Fact]
    public void MixedReasonsRetainDeterministicCounts()
    {
        var template = Skinned(
            [Matrix4x4.Identity, Matrix4x4.CreateScale(0, 1, 1), Matrix4x4.CreateScale(1, 1, 1e-20f)],
            [0], [1], Vector3.UnitZ);
        var primitive = new ScenePrimitive("same", Vertices(Vector3.UnitZ), [2, 1, 0, 0, 1, 2], 0,
            skinInfluences: new SceneSkinInfluences(1, [0, 1, 2], [1, 1, 1]));
        var source = new ModelDocument("fixture", "mixed", template.Scenes, template.Nodes,
            [new SceneMesh("same", [primitive])], template.Materials, skins: template.Skins);
        var result = Evaluate(source);
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.SingularMap, 3, 1, 1, 0, 1),
            result.Normals.GetDiagnostic(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.Zero, value));
    }

    /// <summary>Position-only morphs change actual positions but do not invent authored normal deltas.</summary>
    [Fact]
    public void MorphPositionsDoNotReconstructNormals()
    {
        var primitive = new ScenePrimitive("same", Vertices(Vector3.UnitZ), [0, 1, 2], 0,
            morphTargets: [new SceneMorphTarget("same", [Vector3.Zero, new Vector3(0, 0, 50), Vector3.Zero])]);
        var source = new ModelDocument("fixture", "morph", [new SceneDefinition("same", [0])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("same", [primitive])],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var normals = evaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(1, 0, 50), pose.GetWorldPositions(0).Span[1]);
        Assert.All(normals.GetWorldNormals(0).ToArray(), value => Assert.Equal(Vector3.UnitZ, value));
    }

    /// <summary>The same source mesh instantiated with different skins retains distinct source-order normal outputs.</summary>
    [Fact]
    public void DifferentlySkinnedInstancesRemainIndependent()
    {
        var template = Skinned([Matrix4x4.CreateScale(2, 1, 1), Matrix4x4.CreateScale(1, 3, 1)],
            [0], [1], Vector3.Normalize(new Vector3(1, 1, 0)));
        var nodes = template.Nodes.ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 1));
        var source = new ModelDocument("fixture", "instances", [new SceneDefinition("same", [0, 3, 4])], nodes,
            template.Meshes, template.Materials,
            skins:
            [
                new SceneSkin("same", [1], [Matrix4x4.Identity]), new SceneSkin("same", [2], [Matrix4x4.Identity])
            ]);
        var result = Evaluate(source);
        Assert.Equal(new ScenePoseInstance(3, 0, 0, 0), result.Normals.Instances[0]);
        Assert.Equal(new ScenePoseInstance(4, 0, 0, 1), result.Normals.Instances[1]);
        Near(Vector3.Normalize(new Vector3(1, 2, 0)), result.Normals.GetWorldNormals(0).Span[0]);
        Near(Vector3.Normalize(new Vector3(3, 1, 0)), result.Normals.GetWorldNormals(1).Span[0]);
    }

    /// <summary>
    ///     Document equality by contents and a second workspace for the same document do not satisfy exact ownership
    ///     admission.
    /// </summary>
    [Fact]
    public void ExactEvaluatorAndPoseIdentityAreRequired()
    {
        var source = Rigid(Matrix4x4.Identity, Vector3.UnitZ);
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var otherPose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateRest(otherPose, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var normals = evaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() =>
            evaluator.Evaluate(otherPose, normals, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            new SceneNormalEvaluator(source).Evaluate(pose, normals, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => new SceneNormalEvaluator(Rigid(Matrix4x4.Identity, Vector3.UnitZ))
            .CreateWorkspace(pose, TestContext.Current.CancellationToken));
        Assert.Equal(1, normals.Version);
        Assert.Equal(1, normals.PoseVersion);
        Assert.Throws<ArgumentOutOfRangeException>(() => normals.GetWorldNormals(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => normals.GetDiagnostic(1));
    }

    /// <summary>
    ///     A budget one byte below the exact two-bank, reference-mask and diagnostic payload rejects before workspace
    ///     allocation.
    /// </summary>
    [Fact]
    public void ExactBudgetAccountsForEveryOwnedPayloadArray()
    {
        var source = Rigid(Matrix4x4.Identity, Vector3.UnitZ);
        var pose = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken)
            .CreateWorkspace(0, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        // Three float3 pairs and reference bytes, two six-Int32 diagnostics, and three outer-array references.
        var bytes = 3 * (2 * 12 + 1) + 2 * 24 + 3L * IntPtr.Size;
        Assert.Equal(24, Unsafe.SizeOf<SceneNormalDiagnostic>());
        Assert.Equal(bytes,
            evaluator.CreateWorkspace(pose, bytes, TestContext.Current.CancellationToken).BufferByteCount);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.CreateWorkspace(pose, bytes - 1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.CreateWorkspace(pose, -1, TestContext.Current.CancellationToken));
        var skinSource = Skinned([Matrix4x4.Identity, Matrix4x4.Identity], [0, 1], [.5f, .5f], Vector3.UnitZ);
        var skinPose = new ScenePoseEvaluator(skinSource, TestContext.Current.CancellationToken)
            .CreateWorkspace(0, TestContext.Current.CancellationToken);
        var skinEvaluator =
            new SceneNormalEvaluator(skinSource, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(bytes + 2 * 64 + IntPtr.Size,
            skinEvaluator.CreateWorkspace(skinPose, TestContext.Current.CancellationToken).BufferByteCount);
    }

    /// <summary>
    ///     Cancellation after a different pose sample preserves the previous normal views, diagnostic and exact sampled
    ///     version.
    /// </summary>
    [Fact]
    public void CancellationPreservesPublishedNormalsAndSampleMetadata()
    {
        var source = AnimatedScale();
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var normals = evaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        var borrowed = normals.GetWorldNormals(0);
        var diagnostic = normals.GetDiagnostic(0);
        poseEvaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.Evaluate(pose, normals, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(pose, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            new SceneNormalEvaluator(source, cancellationToken: canceled.Token));
        Assert.Equal(1, normals.Version);
        Assert.Equal(1, normals.PoseVersion);
        Assert.Equal(0, normals.SampleTimeSeconds);
        Assert.Equal(diagnostic, normals.GetDiagnostic(0));
        Near(Vector3.Normalize(new Vector3(1, 1, 0)), borrowed.Span[0]);
        evaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        Assert.Equal(2, normals.Version);
        Assert.Equal(2, normals.PoseVersion);
        Assert.Equal(SceneNormalStatus.SingularMap, normals.GetStatus(0));
    }

    /// <summary>
    ///     Repeated ordinary updates reuse their banks and palette scratch without managed allocation on the evaluating
    ///     thread.
    /// </summary>
    [Fact]
    public void OrdinaryUpdatesAllocateNoManagedArraysOrObjects()
    {
        var source = Skinned([Matrix4x4.CreateScale(2, 1, 1), Matrix4x4.CreateScale(1, 3, 1)],
            [0, 1], [.5f, .5f], Vector3.UnitZ);
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var normals = evaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        var token = TestContext.Current.CancellationToken;
        for (var index = 0; index < 32; index++)
        {
            evaluator.Evaluate(pose, normals, token);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            evaluator.Evaluate(pose, normals, token);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Equal(132, normals.Version);
        Assert.Equal(1, normals.PoseVersion);
    }

    /// <summary>Invalid numerical policies fail at evaluator admission rather than changing the source document's validity.</summary>
    /// <param name="threshold">The rejected condition threshold.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidConditionPolicyIsRejected(double threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneNormalEvaluator(Rigid(Matrix4x4.Identity, Vector3.UnitZ), threshold));
    }

    /// <summary>Creates a finite authored 1-to-zero-to-negative scale clip with an independently retained duration.</summary>
    /// <returns>A lit triangle whose X scale is zero at absolute time one.</returns>
    private static ModelDocument AnimatedScale()
    {
        return new ModelDocument("fixture", "recovery", [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [
                new SceneMesh("same",
                    [new ScenePrimitive("same", Vertices(Vector3.Normalize(new Vector3(1, 1, 0))), [0, 1, 2], 0)])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            animations:
            [
                new SceneAnimation("same", [], transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1, 2], [1, 1, 1, 0, 1, 1, -1, 1, 1])],
                    durationSeconds: 9)
            ]);
    }

    /// <summary>
    ///     Creates four vertices, with only the last bound to a singular joint and optional repeated references to that
    ///     vertex.
    /// </summary>
    /// <param name="referenceSingular">Whether source triangle indices include the singular fourth vertex.</param>
    /// <returns>A complete validated skin fixture with stable original vertex ordering.</returns>
    private static ModelDocument ReferenceDomain(bool referenceSingular)
    {
        var template = Skinned([Matrix4x4.Identity, Matrix4x4.CreateScale(0, 1, 1)], [0], [1], Vector3.UnitZ);
        var vertices = Vertices(Vector3.UnitZ)
            .Append(new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero));
        var primitive = new ScenePrimitive("same", vertices,
            referenceSingular ? [0, 1, 2, 0, 3, 2] : [0, 1, 2, 0, 2, 1], 0,
            skinInfluences: new SceneSkinInfluences(1, [0, 0, 0, 1], [1, 1, 1, 1]));
        return new ModelDocument("fixture", "references", template.Scenes, template.Nodes,
            [new SceneMesh("same", [primitive])], template.Materials, skins: template.Skins);
    }
}
