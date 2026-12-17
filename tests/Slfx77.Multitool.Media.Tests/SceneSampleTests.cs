using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks complete paired publication through exact source identities and independently expected positions and
///     normals.
/// </summary>
public sealed class SceneSampleTests
{
    /// <summary>Allocation does not expose a pose without normals or invent an initial sample revision.</summary>
    [Fact]
    public void AllocationDoesNotPublishEitherComponent()
    {
        var source = SceneSampleTestScenes.Animated();
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        Assert.Same(source, sample.Document);
        Assert.Equal(0, sample.SceneIndex);
        Assert.False(sample.HasSample);
        Assert.Equal(0, sample.Revision);
        Assert.Throws<InvalidOperationException>(() => sample.Pose);
        Assert.Throws<InvalidOperationException>(() => sample.Normals);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        Assert.True(sample.HasSample);
        Assert.Equal(new Vector3(2, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[1]);
        Assert.Same(sample.Pose.Instances, sample.Normals.Instances);
    }

    /// <summary>
    ///     Alternating private pairs have equal local versions while the public revision uniquely identifies each
    ///     complete sample.
    /// </summary>
    [Fact]
    public void RevisionDoesNotAliasAlternatingPairVersions()
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(sample, 0, 0, TestContext.Current.CancellationToken);
        var firstPose = sample.Pose;
        var firstNormals = sample.Normals;
        Assert.Equal(1, sample.Revision);
        Assert.Equal(1, sample.Pose.Version);
        evaluator.EvaluateClip(sample, 0, 2, TestContext.Current.CancellationToken);
        Assert.NotSame(firstPose, sample.Pose);
        Assert.NotSame(firstNormals, sample.Normals);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(1, sample.Pose.Version);
        Assert.Equal(1, sample.Normals.PoseVersion);
        Assert.Equal(new Vector3(-2, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(-Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[1]);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        Assert.Same(firstPose, sample.Pose);
        Assert.Same(firstNormals, sample.Normals);
        Assert.Equal(3, sample.Revision);
        Assert.Equal(2, sample.Pose.Version);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.Null(sample.Pose.ClipIndex);
        Assert.Null(sample.Normals.AuthoredDurationSeconds);
    }

    /// <summary>
    ///     A finite authored scale that overflows actual deformation preserves every borrowed active value, then permits
    ///     recovery.
    /// </summary>
    [Fact]
    public void ArithmeticFailurePreservesTheCompleteActivePair()
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        var pose = sample.Pose;
        var normals = sample.Normals;
        var positions = pose.GetWorldPositions(0);
        var directions = normals.GetWorldNormals(0);
        var diagnostic = normals.GetDiagnostic(0);
        Assert.Throws<ArithmeticException>(() =>
            evaluator.EvaluateClip(sample, 1, 1, TestContext.Current.CancellationToken));
        Assert.Equal(1, sample.Revision);
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(1, pose.Version);
        Assert.Equal(1, normals.PoseVersion);
        Assert.Equal(new Vector3(2, 0, 0), positions.Span[1]);
        Assert.Equal(Vector3.UnitX, directions.Span[1]);
        Assert.Equal(diagnostic, normals.GetDiagnostic(0));
        evaluator.EvaluateClip(sample, 0, 2, TestContext.Current.CancellationToken);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(new Vector3(-2, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(-Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[1]);
    }

    /// <summary>
    ///     Valid transient zero scale publishes positions and a normal diagnostic, then restores defined normals at a
    ///     later absolute time.
    /// </summary>
    [Fact]
    public void SingularNormalDiagnosticIsACompleteSuccessfulSample()
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(sample, 0, 1, TestContext.Current.CancellationToken);
        Assert.Equal(1, sample.Revision);
        Assert.Equal(Vector3.Zero, sample.Pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(SceneNormalStatus.SingularMap, sample.Normals.GetStatus(0));
        Assert.Equal(Vector3.Zero, sample.Normals.GetWorldNormals(0).Span[1]);
        Assert.Equal(1f, sample.Normals.SampleTimeSeconds);
        Assert.Equal(9f, sample.Normals.AuthoredDurationSeconds);
        evaluator.EvaluateClip(sample, 0, 2, TestContext.Current.CancellationToken);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(SceneNormalStatus.Defined, sample.Normals.GetStatus(0));
        Assert.Equal(-Vector3.UnitX, sample.Normals.GetWorldNormals(0).Span[1]);
    }

    /// <summary>
    ///     Only the exact owner can write samples, and callers cannot mutate exposed components with newly constructed
    ///     evaluators.
    /// </summary>
    [Fact]
    public void ExactOwnerAndPrivateComponentEvaluatorsPreventIndependentWrites()
    {
        var source = SceneSampleTestScenes.Animated();
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var other = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() => other.EvaluateRest(sample, TestContext.Current.CancellationToken));
        var externalPose = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var externalNormals =
            new SceneNormalEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() =>
            externalPose.EvaluateRest(sample.Pose, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            externalNormals.Evaluate(sample.Pose, sample.Normals, TestContext.Current.CancellationToken));
        Assert.Equal(1, sample.Revision);
        Assert.Equal(1, sample.Pose.Version);
        Assert.Equal(1, sample.Normals.Version);
    }

    /// <summary>Selected scenes and repeated names preserve exact placement indices across pair switches.</summary>
    [Fact]
    public void SceneAndInstanceIdentityRemainExactAcrossPairs()
    {
        var template = SceneSampleTestScenes.Animated();
        var source = new ModelDocument("fixture", "same",
            [new SceneDefinition("same", [0]), new SceneDefinition("same", [1])],
            [
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(5, 0, 0), meshIndex: 0)
            ],
            template.Meshes, template.Materials);
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(1, TestContext.Current.CancellationToken);
        for (var index = 0; index < 3; index++)
        {
            evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
            Assert.Equal(1, sample.SceneIndex);
            Assert.Equal(new ScenePoseInstance(1, 0, 0, null), Assert.Single(sample.Pose.Instances));
            Assert.Same(sample.Pose.Instances, sample.Normals.Instances);
            Assert.Equal(new Vector3(7, 0, 0), sample.Pose.GetWorldPositions(0).Span[1]);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.CreateWorkspace(2, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     The combined limit counts both complete pairs, including the normal mask and reference payload but retaining
    ///     existing header exclusions.
    /// </summary>
    [Fact]
    public void BudgetReservesBothCompletePairs()
    {
        var evaluator = new SceneSampleEvaluator(SceneSampleTestScenes.Animated(),
            cancellationToken: TestContext.Current.CancellationToken);
        // Per pose: two nodes' matrix slots for one node, one TRS slot per bank, three float3 vertices per bank.
        var poseBytes = 2L * (2 * 64 + Unsafe.SizeOf<SceneTrs>()) + 2 * 3 * 12;
        // Each bank also retains two clip identities, five per-property weights and one node ownership byte.
        poseBytes += 2L * (2 * Unsafe.SizeOf<SceneAnimationLayer>() + 5 * sizeof(double) + sizeof(byte));
        // Per normal workspace: three float3 pairs and reference bytes, two six-Int32 diagnostics, three outer references.
        var normalBytes = 3 * (2 * 12 + 1) + 2 * 24 + 3L * IntPtr.Size;
        var total = 2 * (poseBytes + normalBytes);
        var sample = evaluator.CreateWorkspace(0, total, TestContext.Current.CancellationToken);
        Assert.Equal(total, sample.BufferByteCount);
        Assert.Equal(total,
            evaluator.CreateWorkspace(0, total + 1, TestContext.Current.CancellationToken).BufferByteCount);
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.CreateWorkspace(0, total - 1, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            evaluator.CreateWorkspace(0, total / 2, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.CreateWorkspace(0, -1, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid clip inputs and precancellation cannot change the complete active result or consume a revision.</summary>
    [Fact]
    public void InvalidInputsAndPrecancelPreservePublishedSample()
    {
        var source = SceneSampleTestScenes.Animated();
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        var pose = sample.Pose;
        var normals = sample.Normals;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(sample, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(sample, 0, 1, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => evaluator.CreateWorkspace(0, canceled.Token));
        Assert.Throws<OperationCanceledException>(() =>
            new SceneSampleEvaluator(source, cancellationToken: canceled.Token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.EvaluateClip(sample, -1, 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.EvaluateClip(sample, 0, float.NaN, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            evaluator.EvaluateClip(sample, 0, -1, TestContext.Current.CancellationToken));
        Assert.Same(pose, sample.Pose);
        Assert.Same(normals, sample.Normals);
        Assert.Equal(1, sample.Revision);
    }

    /// <summary>
    ///     Empty selected scenes still require and publish both complete metadata results, within an exact zero buffer
    ///     budget.
    /// </summary>
    [Fact]
    public void EmptyScenePublishesCoherentMetadata()
    {
        var source = new ModelDocument("fixture", "empty", [new SceneDefinition("same", [])], [], []);
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, 0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(sample, TestContext.Current.CancellationToken);
        Assert.Equal(0, sample.BufferByteCount);
        Assert.Equal(1, sample.Revision);
        Assert.True(sample.Pose.HasPose);
        Assert.True(sample.Normals.HasNormals);
        Assert.Empty(sample.Pose.Instances);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
    }

    /// <summary>Warm repeated samples add no managed allocations beyond the same direct pose and normal evaluation sequence.</summary>
    [Fact]
    public void OrdinarySamplingReusesAllComponentBanks()
    {
        var source = SceneSampleTestScenes.Animated();
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var sample = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        var token = TestContext.Current.CancellationToken;
        var poses = new ScenePoseEvaluator(source, token);
        var pose = poses.CreateWorkspace(0, token);
        var normals = new SceneNormalEvaluator(source, cancellationToken: token);
        var normal = normals.CreateWorkspace(pose, token);
        for (var index = 0; index < 32; index++)
        {
            poses.EvaluateClip(pose, 0, index % 3, token);
            normals.Evaluate(pose, normal, token);
        }

        for (var index = 0; index < 32; index++)
        {
            evaluator.EvaluateClip(sample, 0, index % 3, token);
        }

        var directBefore = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            poses.EvaluateClip(pose, 0, index % 3, token);
            normals.Evaluate(pose, normal, token);
        }

        var directBytes = GC.GetAllocatedBytesForCurrentThread() - directBefore;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 100; index++)
        {
            evaluator.EvaluateClip(sample, 0, index % 3, token);
        }

        Assert.Equal(directBytes, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(132, sample.Revision);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
    }
}
