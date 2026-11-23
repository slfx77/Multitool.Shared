using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that source-coordinate presentation and collision share exact geometry without weakening admission.</summary>
public sealed class ScenePresentationSourceCoordinatesTests
{
    /// <summary>Pose-based presentation carries unit and basis policy into effects, bounds and filtered collision.</summary>
    /// <param name="units">Whether the source declares centimeters.</param>
    /// <param name="basis">Whether the source declares a nonlegacy basis.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void PresentationAndCollisionRetainSourceCoordinates(bool units, bool basis)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(units, basis);
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(source, token));
        Assert.Throws<InvalidDataException>(() => new ScenePresentationWorkspace(source, 0, token));
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, token);
        evaluator.EvaluateRest(pose, token);
        var originalPositions = pose.GetWorldPositions(0).ToArray();
        var frame = new CameraFrame(new CameraPose(new Vector3(10, 20, 60), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 1);
        presentation.Update(pose, frame, token);

        Assert.Same(source, presentation.Document);
        Assert.Same(source.Units, presentation.Document.Units);
        Assert.Same(source.SourceBasis, presentation.Document.SourceBasis);
        Assert.Same(pose, presentation.Pose);
        Assert.Same(frame, presentation.Camera);
        Assert.True(presentation.IsBillboard(1));
        Assert.Equal(new Vector3(10, 20, 30), presentation.GetWorldTransform(1).Translation);
        Assert.Equal(originalPositions, pose.GetWorldPositions(0).ToArray());
        var bounds = Assert.IsType<Bounds3>(presentation.MeasurePreviewBounds(pose, token));
        Assert.Equal(new Vector3(10, 20, 30), bounds.Minimum);
        Assert.Equal(new Vector3(12, 20, 32), bounds.Maximum);
        var restBounds = Assert.IsType<Bounds3>(presentation.MeasureRestPreviewBounds(pose.BufferByteCount, token));
        Assert.Equal(bounds.Minimum, restBounds.Minimum);
        Assert.Equal(bounds.Maximum, restBounds.Maximum);
        Assert.Same(pose, presentation.Pose);
        Assert.Same(frame, presentation.Camera);

        var query = new SceneSurfaceQuery(pose, 2,
            node => !presentation.IsBillboard(node), token);
        Assert.Equal(new Vector3(10.5f, 20, 30.5f), query.Nearest(pose,
            new Vector3(10.5f, 25, 30.5f), -Vector3.UnitY, 10, token));
    }

    /// <summary>Broader numerical source sampling cannot smuggle unsupported bind interpretation into presentation.</summary>
    [Fact]
    public void PoseBasedPresentationRetainsJointLocalBindRejection()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(true, true, true);
        Assert.Throws<InvalidDataException>(() => ScenePoseEvaluator.CreateInSourceCoordinates(source, token));
        var broaderEvaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var broaderPose = broaderEvaluator.CreateWorkspace(0, token);
        Assert.Throws<InvalidDataException>(() => ScenePresentationWorkspace.CreateForPose(broaderPose, token));
    }

    /// <summary>The pose route preserves the ordinary presentation budget, cancellation and source-domain checks.</summary>
    [Fact]
    public void PoseBasedPresentationRetainsPreparationGuards()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document(true, true);
        var evaluator = ScenePoseEvaluator.CreateInSourceCoordinates(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        var presentation = ScenePresentationWorkspace.CreateForPose(pose, token);
        Assert.Throws<InvalidOperationException>(() =>
            ScenePresentationWorkspace.CreateForPose(pose, presentation.BufferByteCount - 1, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScenePresentationWorkspace.CreateForPose(pose, canceled.Token));
        Assert.Throws<ArgumentNullException>(() => ScenePresentationWorkspace.CreateForPose(null!, token));
        var otherEvaluator = ScenePoseEvaluator.CreateInSourceCoordinates(Document(true, true), token);
        var otherPose = otherEvaluator.CreateWorkspace(0, token);
        otherEvaluator.EvaluateRest(otherPose, token);
        Assert.Throws<ArgumentException>(() => presentation.MeasurePreviewBounds(otherPose, token));
    }

    /// <summary>Creates one floor and one camera-facing occurrence in literal source coordinates.</summary>
    /// <param name="units">Whether to attach non-meter units.</param>
    /// <param name="basis">Whether to attach nonlegacy source directions.</param>
    /// <param name="jointLocal">Whether to include a palette requiring broader numerical-only admission.</param>
    /// <returns>An immutable two-occurrence scene with independently known bounds.</returns>
    private static ModelDocument Document(bool units, bool basis, bool jointLocal = false)
    {
        var translation = Matrix4x4.CreateTranslation(10, 20, 30);
        return new ModelDocument("fixture", "source coordinates", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("floor", translation, meshIndex: 0),
                new SceneNode("card", translation, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("surface",
                    [
                        new SceneVertex(Vector3.Zero, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(2 * Vector3.UnitX, Vector3.UnitY, Vector4.One, Vector2.Zero),
                        new SceneVertex(2 * Vector3.UnitZ, Vector3.UnitY, Vector4.One, Vector2.Zero)
                    ], [0, 1, 2])
                ])
            ],
            skins: jointLocal
                ? [new SceneSkin("joint local", [0], [], 0) { BindMode = SceneSkinBindMode.JointLocalIdentity }]
                : null,
            units: units ? new SceneUnits(.01, SceneValueProvenance.Authored) : null,
            sourceBasis: basis ? new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.LeftHanded) : null);
    }
}
