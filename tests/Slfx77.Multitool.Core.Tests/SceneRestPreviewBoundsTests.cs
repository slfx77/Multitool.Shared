using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded rest preparation through the same presentation owner used for sampled preview bounds.</summary>
public sealed class SceneRestPreviewBoundsTests
{
    /// <summary>Exact selected roots and referenced vertices determine bounds despite duplicate scene labels.</summary>
    [Fact]
    public void SelectedSceneUsesOnlyIndexedGeometry()
    {
        var token = TestContext.Current.CancellationToken;
        var primitive = new ScenePrimitive("triangle", [
            Vertex(-Vector3.UnitX), Vertex(Vector3.UnitX), Vertex(Vector3.UnitY), Vertex(new Vector3(9999))
        ], [0, 1, 2]);
        var document = new ModelDocument("fixture", "selected", [
            new SceneDefinition("same", [0]), new SceneDefinition("same", [1])
        ], [
            new SceneNode("same", Matrix4x4.CreateTranslation(1000, 0, 0), meshIndex: 0),
            new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30), meshIndex: 0)
        ], [new SceneMesh("triangle", [primitive])]);
        var presentation = new ScenePresentationWorkspace(document, 1, token);

        var bounds = presentation.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, token);

        Assert.NotNull(bounds);
        Assert.Equal(new Vector3(9, 20, 30), bounds.Minimum);
        Assert.Equal(new Vector3(11, 21, 30), bounds.Maximum);
        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
    }

    /// <summary>Scenes containing only sky or unselected mesh instances produce no framing target.</summary>
    /// <param name="sky">Whether the selected node has sky geometry instead of no mesh.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoSelectedNonSkyGeometryReturnsNull(bool sky)
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "empty", [new SceneDefinition("selected", [0])], [
            new SceneNode("selected", Matrix4x4.Identity, meshIndex: sky ? 0 : null,
                presentation: sky ? new SceneNodePresentation(true) : null),
            new SceneNode("unselected", Matrix4x4.Identity, meshIndex: 0)
        ], [new SceneMesh("triangle", [Triangle(0)])]);
        var presentation = new ScenePresentationWorkspace(document, 0, token);

        Assert.Null(presentation.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, token));
        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
    }

    /// <summary>The exact reported pose payload is admitted while a budget one byte smaller is refused.</summary>
    [Fact]
    public void PoseBudgetUsesTheExistingExactPayloadBoundary()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Scene([Triangle(0)]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var requiredBytes = evaluator.CreateWorkspace(0, token).BufferByteCount;
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        Assert.True(requiredBytes > 0);

        Assert.Throws<InvalidOperationException>(() => presentation.MeasureRestPreviewBounds(requiredBytes - 1, token));
        var bounds = presentation.MeasureRestPreviewBounds(requiredBytes, token);

        Assert.NotNull(bounds);
        Assert.Equal(new Vector3(-1, -1, 0), bounds.Minimum);
        Assert.Equal(new Vector3(1, 1, 0), bounds.Maximum);
        Assert.Throws<ArgumentOutOfRangeException>(() => presentation.MeasureRestPreviewBounds(-1, token));
        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
    }

    /// <summary>A canceled call publishes nothing and leaves a later measurement usable.</summary>
    [Fact]
    public void CancellationDoesNotChangePresentation()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Scene([Triangle(0)]);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            presentation.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, canceled.Token));
        Assert.Null(presentation.Pose);
        Assert.Equal(0, presentation.Version);
        Assert.NotNull(presentation.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, token));
    }

    /// <summary>Rest framing does not replace an animated pose or invalidate its current presentation.</summary>
    [Fact]
    public void RestMeasurementPreservesPublishedAnimatedPose()
    {
        var token = TestContext.Current.CancellationToken;
        var morph = new SceneMorphTarget("move", [Vector3.UnitX * 10, Vector3.UnitX * 10, Vector3.UnitX * 10]);
        var document = new ModelDocument("fixture", "animated", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("triangle", [Triangle(0, morphs: [morph])])],
            animations: [new SceneAnimation("move", [new SceneMorphTrack(0, 1, [0, 1], [0, 1])])]);
        var (evaluator, pose) = Rest(document);
        evaluator.EvaluateClip(pose, 0, 1, token);
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, null, token);
        var version = presentation.Version;
        var poseVersion = pose.Version;
        var positions = pose.GetWorldPositions(0).ToArray();

        var bounds = presentation.MeasureRestPreviewBounds(ScenePoseEvaluator.DefaultMaxBufferBytes, token);

        Assert.NotNull(bounds);
        Assert.Equal(new Vector3(-1, -1, 0), bounds.Minimum);
        Assert.Equal(new Vector3(1, 1, 0), bounds.Maximum);
        Assert.Same(pose, presentation.Pose);
        Assert.Equal(version, presentation.Version);
        Assert.Equal(poseVersion, presentation.PoseVersion);
        Assert.Equal(poseVersion, pose.Version);
        Assert.Equal(positions, presentation.GetWorldPositions(0).ToArray());
        Assert.Equal(new Vector3(9, -1, 0), presentation.MeasurePreviewBounds(pose, token)!.Minimum);
    }
}
