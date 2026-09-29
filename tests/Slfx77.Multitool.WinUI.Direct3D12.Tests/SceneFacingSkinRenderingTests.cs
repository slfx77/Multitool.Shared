using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks camera-dependent directions and transparent ordering without substituting for native GPU evidence.</summary>
public sealed class SceneFacingSkinRenderingTests
{
    private static readonly int[] ExpectedDrawOrder = [1, 0];

    /// <summary>Facing moves a mixed-joint surface in front of an ordinary transparent surface.</summary>
    [Fact]
    public void TransparentOrderUsesPresentedSkinPositions()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var camera = Camera();
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(pose, camera, token);
        var order = new SceneDrawOrder(pose, presentation);
        order.Update(new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero), presentation,
            TestContext.Current.CancellationToken);
        Assert.Equal(ExpectedDrawOrder, order.Indices.ToArray());
    }

    /// <summary>Camera-only updates own their directions and retain both fixed sample pairs without mutating borrowed normals.</summary>
    [Fact]
    public void PresentedNormalCacheRetainsBothPoseIdentitiesAndSourceNormals()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var evaluator = new SceneSampleEvaluator(document, cancellationToken: token);
        var samples = evaluator.CreateWorkspace(0, 1024 * 1024, token);
        evaluator.EvaluateRest(samples, token);
        var original = samples.Normals.GetWorldNormals(0).ToArray();
        var presentation = new ScenePresentationWorkspace(document, 0, token);
        presentation.Update(samples.Pose, Camera(), token);
        var cache = new ScenePresentationNormals(samples.Pose, samples.Normals.MinimumReciprocalCondition, 1024 * 1024);
        var first = cache.Evaluate(samples.Pose, presentation, token);
        Assert.NotSame(samples.Normals, first);
        Assert.Equal(presentation.Version, first.PresentationVersion);
        Assert.Equal(Vector3.UnitZ, first.GetWorldNormals(0).Span[0]);
        Assert.Equal(original, samples.Normals.GetWorldNormals(0).ToArray());
        evaluator.EvaluateRest(samples, token);
        presentation.Update(samples.Pose, Camera(), token);
        var second = cache.Evaluate(samples.Pose, presentation, token);
        Assert.NotSame(first, second);
        evaluator.EvaluateRest(samples, token);
        presentation.Update(samples.Pose, Camera(), token);
        Assert.Same(first, cache.Evaluate(samples.Pose, presentation, token));
        Assert.Throws<InvalidOperationException>(() => new ScenePresentationNormals(samples.Pose,
            samples.Normals.MinimumReciprocalCondition, 0));
    }

    /// <summary>Builds two transparent placements with independently known pre-facing and presented depths.</summary>
    private static ModelDocument Document()
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(2, 0, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(new Vector3(1, 1, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var skin = new ScenePrimitive("skin", vertices, [0, 1, 2], 0,
            skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1], [0.75f, 0.25f, 0.75f, 0.25f, 0.75f, 0.25f]));
        var rigid = new ScenePrimitive("rigid", vertices, [0, 1, 2], 0);
        var facing = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            null, Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera, null);
        return new ModelDocument("fixture", "facing skin", [new SceneDefinition("scene", [0, 1, 4])],
            [
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
                new SceneNode("rigid", Matrix4x4.CreateTranslation(0, 0, -0.2f), meshIndex: 1),
                new SceneNode("faced joint", new Matrix4x4(0, 0, -1, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1))
                    { Billboard = facing },
                new SceneNode("ordinary joint", Matrix4x4.Identity),
                new SceneNode("skeleton", Matrix4x4.Identity, [2, 3])
            ],
            [new SceneMesh("skin", [skin]), new SceneMesh("rigid", [rigid])],
            [new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend, unlit: false)],
            skins: [new SceneSkin("palette", [2, 3], [Matrix4x4.Identity, Matrix4x4.Identity])]);
    }

    /// <summary>Returns a fixed camera-plane basis matching the source XY plane.</summary>
    private static CameraFrame Camera()
    {
        return new CameraFrame(new CameraPose(new Vector3(0, 0, 4), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, 0.1f, 10), 1);
    }
}
