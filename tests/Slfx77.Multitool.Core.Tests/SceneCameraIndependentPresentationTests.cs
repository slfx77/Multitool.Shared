// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks camera-independent visibility and publication through actual evaluated scene poses.</summary>
public sealed class SceneCameraIndependentPresentationTests
{
    /// <summary>Animated hidden ancestors suppress descendants without a camera or changes to posed geometry.</summary>
    [Fact]
    public void VisibilityTracksPublishInheritedVisibilityWithoutCamera()
    {
        var token = TestContext.Current.CancellationToken;
        var source = VisibilityDocument();
        var (evaluator, pose) = Rest(source);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.False(pose.IsNodeVisible(0));
        Assert.True(pose.IsNodeVisible(1));
        Assert.True(pose.IsNodeVisible(2));
        var worlds = pose.WorldMatrices.ToArray();
        var positions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.False(presentation.RequiresCamera);
        Assert.Throws<InvalidOperationException>(() => presentation.IsVisible(0));
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldTransform(0));

        presentation.Update(pose, null, token);

        Assert.Equal(1, presentation.Version);
        Assert.Equal(pose.Version, presentation.PoseVersion);
        Assert.Same(pose, presentation.Pose);
        Assert.Null(presentation.Camera);
        Assert.Equal([3], Visible(presentation));
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            Assert.Equal(worlds[index], presentation.GetWorldTransform(index));
            Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(index));
        }

        Assert.Equal(worlds, pose.WorldMatrices.ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());

        evaluator.EvaluateClip(pose, 0, 0, token);
        Assert.Throws<InvalidOperationException>(() => presentation.IsVisible(1));
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldTransform(1));
        Assert.Throws<InvalidOperationException>(() => presentation.GetWorldCorrection(1));
        presentation.Update(pose, null, token);
        Assert.Equal([0, 1, 2, 3], Visible(presentation));
        Assert.Equal(2, presentation.Version);
        Assert.Equal(pose.Version, presentation.PoseVersion);
        Assert.Null(presentation.Camera);
    }

    /// <summary>Numeric visibility publication retains unresolved source materials and their exact ordered layer program.</summary>
    [Fact]
    public void SourceMaterialVisibilityPublishesWithoutLoweringLayersOrPreparation()
    {
        var token = TestContext.Current.CancellationToken;
        var hierarchy = VisibilityDocument();
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var firstBinding = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(3, 4), new Vector2(2, -1), .25f) };
        var secondBinding = new SceneTextureBinding(0, 0)
            { Transform = new SceneTextureTransform(new Vector2(5, 6), new Vector2(-2, 3), -.5f) };
        var firstLayer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, firstBinding,
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        var secondLayer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, secondBinding,
            SceneTextureSwizzle.Identity, equation, equation, Vector4.One, Vector4.One);
        var requirement =
            new SceneMaterialPreparationRequirement("fixture.unresolved", "Texture choice remains unresolved.");
        var materialSource = new SceneMaterialSource(new Vector4(.2f, .3f, .4f, .6f), true, SceneLightingModel.Lambert,
            [firstLayer, secondLayer], requiredPreparation: requirement);
        var material = SceneMaterial.FromSource("source material", materialSource);
        var source = new ModelDocument("fixture", "source visibility", hierarchy.Scenes, hierarchy.Nodes,
            [new SceneMesh("triangle", [Triangle(0, material: 0)])], [material],
            [
                new SceneImage("texture",
                    new SceneImageSource("fixture", new SceneTextureDescriptor(), null,
                        missingReason: "Numeric fixture."))
            ],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], hierarchy.Animations);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(source, token));
        var (evaluator, pose) = Rest(source);
        evaluator.EvaluateClip(pose, 0, 1, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.False(presentation.RequiresCamera);

        presentation.Update(pose, null, token);

        Assert.Equal([3], Visible(presentation));
        Assert.Null(presentation.Camera);
        Assert.Same(source, presentation.Document);
        Assert.Same(material, source.Materials[0]);
        Assert.Same(materialSource, source.Materials[0].Source);
        Assert.Same(requirement, materialSource.RequiredPreparation);
        Assert.Equal(2, material.Layers.Count);
        Assert.Same(firstLayer, material.Layers[0]);
        Assert.Same(secondLayer, material.Layers[1]);
        Assert.Equal(materialSource.BaseColor, pose.GetMaterial(0).BaseColor);
        Assert.Equal(firstBinding.Transform!.Value, pose.GetTextureLayerTransform(0, 0));
        Assert.Equal(secondBinding.Transform!.Value, pose.GetTextureLayerTransform(0, 1));
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(source, token));
    }

    /// <summary>Sky and billboard nodes in another scene do not impose a camera requirement on the selected scene.</summary>
    /// <param name="billboard">The unselected camera-facing effect.</param>
    [Theory]
    [InlineData(SceneBillboardMode.CameraPlane)]
    [InlineData(SceneBillboardMode.AxialY)]
    public void UnselectedCameraEffectsDoNotRequireCamera(SceneBillboardMode billboard)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new ModelDocument("fixture", "scene selection",
            [new SceneDefinition("ordinary", [0]), new SceneDefinition("effects", [2, 3])],
            [
                new SceneNode("parent", Matrix4x4.CreateTranslation(2, 0, 0), [1]),
                new SceneNode("ordinary", Matrix4x4.CreateTranslation(0, 3, 0), meshIndex: 0),
                new SceneNode("sky", Matrix4x4.Identity, meshIndex: 0, presentation: new SceneNodePresentation(true)),
                new SceneNode("billboard", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: billboard))
            ],
            [new SceneMesh("triangle", [Triangle(0)])]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.False(presentation.RequiresCamera);
        Assert.False(presentation.IsSky(2));
        Assert.False(presentation.IsBillboard(3));

        presentation.Update(pose, null, token);

        Assert.Equal([0, 1], Visible(presentation));
        Assert.Null(presentation.Camera);
        Assert.Equal(new Vector3(2, 3, 0), presentation.GetWorldTransform(1).Translation);
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(1));
        var selectedEffects = new ScenePresentationWorkspace(source, 1, token);
        Assert.True(selectedEffects.RequiresCamera);
        Assert.True(selectedEffects.IsSky(2));
        Assert.True(selectedEffects.IsBillboard(3));
    }

    /// <summary>Flipbook members and their descendants follow absolute presentation time without any camera frame.</summary>
    [Fact]
    public void FlipbookUsesPresentationTimeWithoutCamera()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([
                new SceneNode("frame0", Matrix4x4.Identity, [1],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 0, 2, 2))),
                new SceneNode("child0", Matrix4x4.CreateTranslation(0, 0, -1), meshIndex: 0),
                new SceneNode("frame1", Matrix4x4.Identity, [3],
                    presentation: new SceneNodePresentation(flipbook: new SceneFlipbookFrame("frames", 1, 2, 2))),
                new SceneNode("child1", Matrix4x4.CreateTranslation(0, 0, -2), meshIndex: 0)
            ], [0, 2],
            [new SceneAnimation("clock", [], durationSeconds: 2)]);
        var (evaluator, pose) = Rest(source);
        var positions = pose.GetWorldPositions(0).ToArray();
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.False(presentation.RequiresCamera);

        presentation.Update(pose, null, token);
        Assert.Equal([0, 1], Visible(presentation));
        evaluator.EvaluateClip(pose, 0, 0, 1d, token);
        presentation.Update(pose, null, token);
        Assert.Equal(0f, pose.SampleTimeSeconds);
        Assert.Equal(1d, pose.PresentationTimeSeconds);
        Assert.Equal([2, 3], Visible(presentation));
        Assert.True(presentation.IsFlipbook(1));
        Assert.True(presentation.IsFlipbook(3));
        Assert.Null(presentation.Camera);
        Assert.Equal(new Vector3(0, 0, -2), presentation.GetWorldTransform(3).Translation);
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(3));
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());

        evaluator.EvaluateClip(pose, 0, 0, 2d, token);
        presentation.Update(pose, null, token);
        Assert.Equal([0, 1], Visible(presentation));
        evaluator.EvaluateClip(pose, 0, 0, 1d, token);
        presentation.Update(pose, null, token);
        Assert.Equal([2, 3], Visible(presentation));
        Assert.Equal(4, presentation.Version);
    }

    /// <summary>A canceled camera-free update cannot replace a current publication with another sampled pose bank.</summary>
    [Fact]
    public void CanceledCameraIndependentUpdatePreservesPriorPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var source = VisibilityDocument();
        var (evaluator, publishedPose) = Rest(source);
        var nextPose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(nextPose, 0, 1, token);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        presentation.Update(publishedPose, null, token);
        var version = presentation.Version;
        var poseVersion = presentation.PoseVersion;
        var world = presentation.GetWorldTransform(2);

        Assert.Throws<OperationCanceledException>(() =>
            presentation.Update(nextPose, null, new CancellationToken(true)));

        Assert.Equal(version, presentation.Version);
        Assert.Equal(poseVersion, presentation.PoseVersion);
        Assert.Same(publishedPose, presentation.Pose);
        Assert.Null(presentation.Camera);
        Assert.Equal([0, 1, 2, 3], Visible(presentation));
        Assert.Equal(world, presentation.GetWorldTransform(2));
        Assert.Equal(Matrix4x4.Identity, presentation.GetWorldCorrection(2));
        presentation.Update(nextPose, null, token);
        Assert.Same(nextPose, presentation.Pose);
        Assert.Equal(version + 1, presentation.Version);
        Assert.Equal([3], Visible(presentation));
    }

    /// <summary>
    ///     Selected camera effects reject missing cameras and preserve the prior publication on rejection or
    ///     cancellation.
    /// </summary>
    /// <param name="isSky">Whether the selected node is a sky root.</param>
    /// <param name="billboard">The selected billboard mode, if any.</param>
    [Theory]
    [InlineData(true, SceneBillboardMode.None)]
    [InlineData(false, SceneBillboardMode.CameraPlane)]
    [InlineData(false, SceneBillboardMode.AxialY)]
    public void SelectedCameraEffectsRejectNullAndPreservePublication(bool isSky, SceneBillboardMode billboard)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document([
            new SceneNode("effect", Matrix4x4.CreateTranslation(1, 2, 3), [1],
                presentation: new SceneNodePresentation(isSky, billboard)),
            new SceneNode("child", Matrix4x4.CreateTranslation(0, 1, 0), meshIndex: 0)
        ], [0]);
        var (_, pose) = Rest(source);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        Assert.True(presentation.RequiresCamera);
        Assert.Throws<ArgumentNullException>(() => presentation.Update(pose, null, token));
        Assert.Equal(0, presentation.Version);
        Assert.Null(presentation.Pose);
        Assert.Null(presentation.Camera);
        Assert.Throws<InvalidOperationException>(() => presentation.IsVisible(1));

        var camera = Camera(new Vector3(10, 5, 8));
        presentation.Update(pose, camera, token);
        var version = presentation.Version;
        var poseVersion = presentation.PoseVersion;
        var world = presentation.GetWorldTransform(1);
        var correction = presentation.GetWorldCorrection(1);
        Assert.Throws<ArgumentNullException>(() => presentation.Update(pose, null, token));
        Assert.Equal(version, presentation.Version);
        Assert.Equal(poseVersion, presentation.PoseVersion);
        Assert.Same(pose, presentation.Pose);
        Assert.Same(camera, presentation.Camera);
        Assert.Equal(world, presentation.GetWorldTransform(1));
        Assert.Equal(correction, presentation.GetWorldCorrection(1));
        Assert.Equal([0, 1], Visible(presentation));

        Assert.Throws<OperationCanceledException>(() => presentation.Update(pose, Camera(new Vector3(-4, 9, 12)),
            new CancellationToken(true)));
        Assert.Equal(version, presentation.Version);
        Assert.Equal(poseVersion, presentation.PoseVersion);
        Assert.Same(pose, presentation.Pose);
        Assert.Same(camera, presentation.Camera);
        Assert.Equal(world, presentation.GetWorldTransform(1));
        Assert.Equal(correction, presentation.GetWorldCorrection(1));
        Assert.Equal([0, 1], Visible(presentation));
    }

    /// <summary>Creates a visibility-driven ancestor, two descendant levels and an unaffected sibling root.</summary>
    /// <returns>A real hierarchical scene with a STEP visibility property channel.</returns>
    private static ModelDocument VisibilityDocument()
    {
        return Document([
                new SceneNode("parent", Matrix4x4.CreateTranslation(2, 0, 0), [1]),
                new SceneNode("child", Matrix4x4.CreateTranslation(0, 3, 0), [2]),
                new SceneNode("grandchild", Matrix4x4.CreateTranslation(0, 0, -4), meshIndex: 0),
                new SceneNode("sibling", Matrix4x4.CreateTranslation(0, 0, -6), meshIndex: 0)
            ], [0, 3],
            [
                new SceneAnimation("visibility", [], propertyTracks:
                [
                    new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                        new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
                ])
            ]);
    }

    /// <summary>Creates one selected hierarchy with a reusable indexed triangle and optional authored channels.</summary>
    /// <param name="nodes">Exact source nodes.</param>
    /// <param name="roots">Selected source roots.</param>
    /// <param name="animations">Optional immutable clips.</param>
    /// <returns>The original fixture document.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<int> roots,
        IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "camera independent",
            [new SceneDefinition("scene", roots)], nodes, [new SceneMesh("triangle", [Triangle(0)])],
            animations: animations);
    }

    /// <summary>Creates a real immutable camera for the effects which require one.</summary>
    /// <param name="eye">World eye position.</param>
    /// <returns>A finite perspective camera.</returns>
    private static CameraFrame Camera(Vector3 eye)
    {
        return new CameraFrame(new CameraPose(eye, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, .1f, 100), 1);
    }

    /// <summary>Reads published visibility in original source-node order.</summary>
    /// <param name="presentation">A current complete publication.</param>
    /// <returns>The visible source indices.</returns>
    private static int[] Visible(ScenePresentationWorkspace presentation)
    {
        return Enumerable.Range(0, presentation.Document.Nodes.Count).Where(presentation.IsVisible).ToArray();
    }
}
