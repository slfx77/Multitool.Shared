using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Real complete pose deformation and alternating-pair tests with independently authored hit locations.</summary>
public sealed class SceneTriangleInspectionPoseTests
{
    /// <summary>Queries the actual matrix-only child/parent output without applying either transform twice.</summary>
    [Fact]
    public void MatrixOnlyHierarchyAndSelectedOriginalNodeArePreserved()
    {
        var shear = Matrix4x4.Identity;
        shear.M12 = 1;
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [2])],
            [
                new SceneNode("same", shear, meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(3, 4, -2), [0])
            ],
            [new SceneMesh("same", [Triangle(0)])]);
        var (_, pose) = Rest(source);
        var before = pose.GetWorldPositions(0).ToArray();
        var provider = Provider(pose);
        var hit = Assert.Single(Query(provider, pose, Ray(3, 4)));
        Assert.Equal(new Vector3(3, 4, -2), hit.Position);
        Assert.Equal(2d, hit.Distance);
        Assert.Equal(0, provider.GetNodeIndex(hit.Target));
        Assert.Equal(0, source.Nodes[provider.GetNodeIndex(hit.Target)].MeshIndex);
        Assert.Equal(1, provider.Domain.TargetCount);
        Assert.Equal(1, pose.Version);
        Assert.Equal(before, pose.GetWorldPositions(0).ToArray());
    }

    /// <summary>The ninth influence moves the full triangle by two units; truncation or a second mesh transform misses.</summary>
    [Fact]
    public void CompleteInfluenceSetAndNonDrawnJointsDetermineTheActualHit()
    {
        float[] weights = [1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, .5f];
        var influences = Influences(Enumerable.Range(0, 9).ToArray(), weights);
        var nodes = Enumerable.Range(0, 9).Select(index => new SceneNode("same",
            index == 8 ? Matrix4x4.CreateTranslation(4, 0, 0) : Matrix4x4.Identity)).ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0, skinIndex: 0));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, Enumerable.Range(0, 9)));
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [9, 10])], nodes,
            [new SceneMesh("same", [Triangle(influences: influences)])],
            skins: [new SceneSkin("same", Enumerable.Range(0, 9), Enumerable.Repeat(Matrix4x4.Identity, 9))]);
        var (_, pose) = Rest(source);
        var provider = Provider(pose);
        var hit = Assert.Single(Query(provider, pose, Ray(2)));
        Assert.Equal(new Vector3(2, 0, -2), hit.Position);
        Assert.Equal(9, provider.GetNodeIndex(hit.Target));
        Assert.Equal(0, source.Nodes[provider.GetNodeIndex(hit.Target)].SkinIndex);
        Assert.Empty(Query(provider, pose, Ray()));
        Assert.Equal(1, pose.Version);
    }

    /// <summary>Opposite sixty-degree joints contract XY under LBS; a DQS identity blend would hit the outer point.</summary>
    [Fact]
    public void LinearSkinningContractionIsNotReplacedWithDualQuaternionGeometry()
    {
        const float sine = .8660254f;
        var plus = new Matrix4x4(.5f, sine, 0, 0, -sine, .5f, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var minus = new Matrix4x4(.5f, -sine, 0, 0, sine, .5f, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [2, 3])],
            [
                new SceneNode("same", plus), new SceneNode("same", minus),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, [0, 1])
            ],
            [new SceneMesh("same", [Triangle(influences: Influences([0, 1], [.5f, .5f]))])],
            skins: [new SceneSkin("same", [0, 1], [Matrix4x4.Identity, Matrix4x4.Identity])]);
        var (_, pose) = Rest(source);
        var provider = Provider(pose);
        Assert.Empty(Query(provider, pose, Ray(.75f, -.5f)));
        Assert.Equal(new Vector3(.25f, -.25f, -2), Assert.Single(Query(provider, pose, Ray(.25f, -.25f))).Position);
    }

    /// <summary>Morph displacement is scaled by skinning, independent rigid placements remain unchanged, and rest resets.</summary>
    [Fact]
    public void MorphBeforeSkinAndReturnToRestUseCurrentCompletePositions()
    {
        var morph = new SceneMorphTarget("same", [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]);
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0, 1, 2])],
            [
                new SceneNode("same", Matrix4x4.CreateScale(2, 3, 1)),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("same", Matrix4x4.CreateTranslation(10, 0, 0), meshIndex: 0)
            ],
            [new SceneMesh("same", [Triangle(influences: Influences([0], [1]), morphs: [morph])])],
            animations: [new SceneAnimation("same", [new SceneMorphTrack(1, 1, [0, 2], [0, 1])])],
            skins: [new SceneSkin("same", [0], [Matrix4x4.Identity])]);
        var (evaluator, pose) = Rest(source);
        var provider = Provider(pose);
        var ray = Ray(2.5f, -2);
        Assert.Empty(Query(provider, pose, ray));
        evaluator.EvaluateClip(pose, 0, 1, TestContext.Current.CancellationToken);
        var version = pose.Version;
        var owned = Assert.Single(Query(provider, pose, ray));
        Assert.Equal(new Vector3(2.5f, -2, -2), owned.Position);
        Assert.Equal(1, provider.GetNodeIndex(owned.Target));
        var rigid = Assert.Single(Query(provider, pose, Ray(10)));
        Assert.Equal(2, provider.GetNodeIndex(rigid.Target));
        Assert.Equal(new Vector3(10, 0, -2), rigid.Position);
        Assert.Equal(version, pose.Version);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Empty(Query(provider, pose, ray));
        Assert.Equal(new Vector3(2.5f, -2, -2), owned.Position);
        Assert.Equal(2d, owned.Distance);
    }

    /// <summary>
    ///     A prepared target domain admits alternate active pairs while local versions repeat; later reuse rejects stale
    ///     versions.
    /// </summary>
    [Fact]
    public void AlternatingRealSamplePairsKeepDomainAndOwnedEvidenceWithoutResampling()
    {
        var source = new ModelDocument("fixture", "same", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same", new SceneTrs(new Vector3(0, 0, -2), Quaternion.Identity, Vector3.One),
                    meshIndex: 0)
            ],
            [new SceneMesh("same", [Triangle(0)])], animations:
            [
                new SceneAnimation("same", [],
                    transformTracks:
                    [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, -2, 0, 0, -4])])
            ]);
        var evaluator = new SceneSampleEvaluator(source, cancellationToken: TestContext.Current.CancellationToken);
        var samples = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateClip(samples, 0, 0, TestContext.Current.CancellationToken);
        var firstPose = samples.Pose;
        var firstVersion = firstPose.Version;
        var provider = Provider(firstPose);
        var oldRequest = new SceneTriangleInspectionRequest(provider.Domain, firstPose, firstVersion, Ray(),
            InspectionTriangleFaces.Both);
        var first = Assert.Single(provider.Query(oldRequest, TestContext.Current.CancellationToken));
        Assert.Equal(2d, first.Distance);
        Assert.Equal(1, samples.Revision);
        evaluator.EvaluateClip(samples, 0, 1, TestContext.Current.CancellationToken);
        Assert.NotSame(firstPose, samples.Pose);
        Assert.Equal(firstVersion, samples.Pose.Version);
        var second = Assert.Single(Query(provider, samples.Pose));
        Assert.Equal(4d, second.Distance);
        Assert.Equal(first.Target, second.Target);
        Assert.Equal(2, samples.Revision);
        Assert.Equal(2d, first.Distance);
        Assert.Equal(new Vector3(0, 0, -2), first.Position);
        evaluator.EvaluateClip(samples, 0, 0, TestContext.Current.CancellationToken);
        Assert.Same(firstPose, samples.Pose);
        Assert.Throws<InvalidOperationException>(() =>
            provider.Query(oldRequest, TestContext.Current.CancellationToken));
        Assert.Equal(2d, Assert.Single(Query(provider, samples.Pose)).Distance);
        Assert.Equal(3, samples.Revision);
        // No query reads the inactive old pair after publication; a future native owner
        // must check this global revision and active pair before admitting its request.
    }
}
