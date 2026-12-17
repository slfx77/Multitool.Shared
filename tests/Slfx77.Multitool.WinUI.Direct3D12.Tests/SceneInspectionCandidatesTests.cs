using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks conservative preselection without promoting placed bounds to selectable evidence.</summary>
public sealed class SceneInspectionCandidatesTests
{
    /// <summary>Offscreen placements are omitted while original target and complete primitive ranges survive.</summary>
    [Fact]
    public void OffscreenBoundsReduceQueriesWithoutRenumberingOccurrences()
    {
        var token = TestContext.Current.CancellationToken;
        var (pose, provider) = Fixture();
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, .1f, 100), 1);
        var candidates = SceneInspectionCandidates.Create(provider, pose, null, camera,
            new SceneInspectionLocation(new Vector2(.5f), 100, 100), token);
        var candidate = Assert.Single(candidates);
        Assert.Equal(new SceneInspectionCandidate(1, 1, 2, 2, false), candidate);
        Assert.Equal(2, provider.Domain.TargetCount);
    }

    /// <summary>A box crossing the eye plane remains a candidate instead of being culled by divided corner coordinates.</summary>
    [Fact]
    public void EyePlaneCrossingRemainsConservative()
    {
        var (pose, provider) = Fixture();
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, .25f), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 2, .1f, 100), 1);
        var candidates = SceneInspectionCandidates.Create(provider, pose, null, camera,
            new SceneInspectionLocation(new Vector2(.9f), 100, 100), TestContext.Current.CancellationToken);
        var center = Assert.Single(candidates, candidate => candidate.NodeIndex == 1);
        Assert.True(center.EnclosesOrigin);
    }

    /// <summary>Cancellation publishes no partial candidate list or source mutation.</summary>
    [Fact]
    public void CanceledQueriesKeepTheSourceMappingReusable()
    {
        var (pose, provider) = Fixture();
        var camera = new CameraFrame(new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, .1f, 100), 1);
        var location = new SceneInspectionLocation(new Vector2(.5f), 100, 100);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            SceneInspectionCandidates.Create(provider, pose, null, camera, location, canceled.Token));
        Assert.Single(SceneInspectionCandidates.Create(provider, pose, null, camera, location,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates two original placements with two primitive instances each and finite depth extent.</summary>
    /// <returns>A complete rest pose and its exact source-domain mapping.</returns>
    private static (ScenePoseWorkspace Pose, SceneTriangleInspectionProvider Provider) Fixture()
    {
        var token = TestContext.Current.CancellationToken;
        SceneVertex[] vertices =
        [
            new(new Vector3(-1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, -1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(0, 1, 1), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var primitive = new ScenePrimitive("surface", vertices, [0, 1, 2]);
        var document = new ModelDocument("fixture", "bounds", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(100, 0, 0), meshIndex: 0),
                new SceneNode("same", Matrix4x4.Identity, meshIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive, primitive])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return (pose, new SceneTriangleInspectionProvider(new object(), 7, pose,
            new SceneTriangleInspectionLimits(2, 4, 4, 2), token));
    }
}
