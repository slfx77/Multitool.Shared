using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks surface-derived normal publication against real morphed and skinned positions and retained pose
///     lifetimes.
/// </summary>
public sealed class SceneFlatNormalTests
{
    /// <summary>Singular skin matrices do not reject flat surfaces; posed geometry and reference identities remain unchanged.</summary>
    /// <param name="unlit">Whether the material also bypasses lighting.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SurfaceDerivedPublicationRetainsDeformationAndIgnoresAuthoredDirections(bool unlit)
    {
        var source = SceneFlatNormalTestScenes.Create(unlit: unlit);
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        foreach (var time in new[] { 0f, 1f, .5f, 0f })
        {
            poseEvaluator.EvaluateClip(pose, 0, time, token);
            evaluator.Evaluate(pose, normals, token);
            Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.SurfaceDerived, 3, 0, 0, 0, -1),
                normals.GetDiagnostic(0));
            Assert.Equal(pose.Version, normals.PoseVersion);
            Assert.Equal(pose.Version, normals.Version);
            Assert.Equal(0, normals.ClipIndex);
            Assert.Equal(time, normals.SampleTimeSeconds);
            Assert.Equal(2f, normals.AuthoredDurationSeconds);
            Assert.Equal(4, normals.GetWorldNormals(0).Length);
            Assert.Equal(4, normals.GetWorldTangents(0).Length);
            Assert.Equal(4, normals.GetWorldBitangents(0).Length);
            Assert.All(normals.GetWorldNormals(0).ToArray(), static value => Assert.Equal(Vector3.Zero, value));
            Assert.All(normals.GetWorldTangents(0).ToArray(), static value => Assert.Equal(Vector3.Zero, value));
            Assert.All(normals.GetWorldBitangents(0).ToArray(), static value => Assert.Equal(Vector3.Zero, value));
            var positions = pose.GetWorldPositions(0).Span;
            Assert.Equal(Vector3.Zero, positions[0]);
            Assert.Equal(new Vector3(1, 0, 2), positions[1]);
            Assert.Equal(new Vector3(0, 1, 3 * time), positions[2]);
            var face = Vector3.Normalize(Vector3.Cross(positions[1] - positions[0], positions[2] - positions[0]));
            SceneNormalTestScenes.Near(Vector3.Normalize(new Vector3(-2, -3 * time, 1)), face);
        }

        Assert.Equal(new ScenePoseInstance(3, 0, 0, 0), Assert.Single(normals.Instances));
        Assert.Equal(6, source.Meshes[0].Primitives[0].Indices.Count);
        Assert.All(source.Meshes[0].Primitives[0].Vertices,
            static vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
        Assert.All(source.Meshes[0].Primitives[0].Tangents!.Values,
            static tangent => Assert.Equal(new Vector4(0, 1, 0, -1), tangent));
    }

    /// <summary>
    ///     The same singular skin and authored normal data retain the existing explicit diagnostic for vertex-normal
    ///     mode.
    /// </summary>
    [Fact]
    public void AuthoredNormalsStillRejectTheSameSingularSkinMap()
    {
        var result = SceneNormalTestScenes.Evaluate(SceneFlatNormalTestScenes.Create(SceneNormalMode.Vertex));
        Assert.Equal(SceneNormalStatus.SingularMap, result.Normals.GetStatus(0));
        Assert.Equal(2, result.Normals.GetDiagnostic(0).SingularVertexCount);
    }

    /// <summary>The paired sampling owner publishes surface-derived status and deformed geometry under one coherent revision.</summary>
    [Fact]
    public void PairedSamplingAdmitsSurfaceDerivedNormalsWithoutAnAggregateFailure()
    {
        var source = SceneFlatNormalTestScenes.Create();
        var token = TestContext.Current.CancellationToken;
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: token);
        var sample = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(sample, 0, 1, token);
        Assert.Equal(1, sample.Revision);
        Assert.Equal(SceneNormalStatus.SurfaceDerived, sample.Normals.GetStatus(0));
        Assert.Equal(0, sample.Normals.GetDiagnostic(0).AffectedVertexCount);
        Assert.Equal(sample.Pose.Version, sample.Normals.PoseVersion);
        Assert.Equal(new Vector3(0, 1, 3), sample.Pose.GetWorldPositions(0).Span[2]);
        evaluator.EvaluateRest(sample, token);
        Assert.Equal(2, sample.Revision);
        Assert.Equal(SceneNormalStatus.SurfaceDerived, sample.Normals.GetStatus(0));
        Assert.Equal(Vector3.UnitY, sample.Pose.GetWorldPositions(0).Span[2]);
    }

    /// <summary>
    ///     A canceled flat evaluation preserves the last published buffers and metadata until a complete newer pose is
    ///     evaluated.
    /// </summary>
    [Fact]
    public void CanceledPublicationRetainsThePreviousSurfacePose()
    {
        var source = SceneFlatNormalTestScenes.Create();
        var token = TestContext.Current.CancellationToken;
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        poseEvaluator.EvaluateClip(pose, 0, 0, token);
        evaluator.Evaluate(pose, normals, token);
        var borrowed = normals.GetWorldNormals(0);
        poseEvaluator.EvaluateClip(pose, 0, 1, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.Evaluate(pose, normals, canceled.Token));
        Assert.Equal(1, normals.PoseVersion);
        Assert.Equal(1, normals.Version);
        Assert.Equal(0, normals.SampleTimeSeconds);
        Assert.Equal(borrowed, normals.GetWorldNormals(0));
        evaluator.Evaluate(pose, normals, token);
        Assert.Equal(2, normals.PoseVersion);
        Assert.Equal(2, normals.Version);
        Assert.Equal(1, normals.SampleTimeSeconds);
        Assert.Equal(SceneNormalStatus.SurfaceDerived, normals.GetStatus(0));
    }
}
