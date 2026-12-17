// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using SceneDrawOrder = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Exercises pass selection for display-blended and linear-light Additive and Subtractive draws.</summary>
public sealed class SceneDisplayBlendDrawOrderTests
{
    /// <summary>
    ///     Declared Additive and Subtractive draws interleave with Blend by depth; undeclared ones keep the separate
    ///     effect pass after Blend.
    /// </summary>
    [Fact]
    public void DeclaredEffectsJoinTheBlendPassByDepth()
    {
        var document = MixedDocument();
        var (_, pose) = Rest(document);
        var order = new SceneDrawOrder(pose, displayBlends: new NativeSceneDisplayBlends(document, 0, [0, 1, 4, 5]));

        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([2, 3, 0, 4, 5, 1, 6, 7], order.Indices.ToArray());
    }

    /// <summary>Without a declaration every Additive and Subtractive draw follows every Blend draw, sorted by depth.</summary>
    [Fact]
    public void UndeclaredEffectsFollowTheBlendPass()
    {
        var (_, pose) = Rest(MixedDocument());
        var order = new SceneDrawOrder(pose);

        order.Update(Parameters(Camera(0, Vector3.UnitZ)), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal([2, 3, 5, 1, 0, 6, 4, 7], order.Indices.ToArray());
    }

    /// <summary>A declaration bound to an equal but different document cannot order this pose.</summary>
    [Fact]
    public void DeclarationForAnotherDocumentRefuses()
    {
        var (_, pose) = Rest(MixedDocument());
        var declaration = new NativeSceneDisplayBlends(MixedDocument(), 0, [0]);

        Assert.Throws<ArgumentException>(() =>
            new SceneDrawOrder(pose, null, 64L * 1024 * 1024, null, declaration));
    }

    /// <summary>Each material policy, declaration and transmission factor selects exactly one pass.</summary>
    /// <param name="mode">The material alpha policy, or null for a draw without a material.</param>
    /// <param name="displayBlend">Whether the material is declared for display-encoded blending.</param>
    /// <param name="transmission">The material transmission factor.</param>
    /// <param name="expected">The selected pass.</param>
    [Theory]
    [InlineData(null, false, 0f, SceneDrawPasses.Opaque)]
    [InlineData(null, true, 0f, SceneDrawPasses.Opaque)]
    [InlineData(SceneAlphaMode.Opaque, false, 0f, SceneDrawPasses.Opaque)]
    [InlineData(SceneAlphaMode.Mask, true, 0f, SceneDrawPasses.Opaque)]
    [InlineData(SceneAlphaMode.Opaque, false, .5f, SceneDrawPasses.Transmission)]
    [InlineData(SceneAlphaMode.Mask, true, .5f, SceneDrawPasses.Transmission)]
    [InlineData(SceneAlphaMode.Blend, false, 0f, SceneDrawPasses.Blend)]
    [InlineData(SceneAlphaMode.Blend, true, .5f, SceneDrawPasses.Blend)]
    [InlineData(SceneAlphaMode.Additive, false, 0f, SceneDrawPasses.Effect)]
    [InlineData(SceneAlphaMode.Additive, true, 0f, SceneDrawPasses.Blend)]
    [InlineData(SceneAlphaMode.Subtractive, false, 0f, SceneDrawPasses.Effect)]
    [InlineData(SceneAlphaMode.Subtractive, true, 0f, SceneDrawPasses.Blend)]
    public void SelectPlacesEachDrawInOnePass(SceneAlphaMode? mode, bool displayBlend, float transmission,
        byte expected)
    {
        var material = mode is { } alpha
            ? new SceneMaterial("surface", Vector4.One, alphaMode: alpha) { TransmissionFactor = transmission }
            : null;

        Assert.Equal(expected, SceneDrawPasses.Select(material, displayBlend));
    }

    /// <summary>
    ///     Mixes every pass: effects at depth 90 and 85 (Additive) and 80 and 70 (Subtractive), Blend at 3 and 1, and
    ///     depth-writing surfaces at 50 and 2.
    /// </summary>
    /// <returns>An immutable scene with one material per draw, so a declaration can select single draws.</returns>
    private static ModelDocument MixedDocument()
    {
        return Document(
            (90, SceneAlphaMode.Additive),
            (1, SceneAlphaMode.Blend),
            (50, SceneAlphaMode.Mask),
            (2, SceneAlphaMode.Opaque),
            (80, SceneAlphaMode.Subtractive),
            (3, SceneAlphaMode.Blend),
            (85, SceneAlphaMode.Additive),
            (70, SceneAlphaMode.Subtractive));
    }

    /// <summary>Places one indexed triangle per source node, each with its own material.</summary>
    /// <param name="draws">Authored Z translations and alpha policies in original order.</param>
    /// <returns>An immutable scene whose positions must be produced by the normal pose evaluator.</returns>
    private static ModelDocument Document(params (float Z, SceneAlphaMode Alpha)[] draws)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var nodes = new List<SceneNode>();
        var meshes = new List<SceneMesh>();
        var materials = new List<SceneMaterial>();
        foreach (var (z, alpha) in draws)
        {
            var index = nodes.Count;
            nodes.Add(new SceneNode("same label", Matrix4x4.CreateTranslation(0, 0, z), meshIndex: index));
            meshes.Add(new SceneMesh("triangle", [new ScenePrimitive("surface", vertices, [0, 1, 2], index)]));
            materials.Add(new SceneMaterial("surface", new Vector4(1, 1, 1, 0.5f), alphaMode: alpha, unlit: true));
        }

        return new ModelDocument("fixture", "display blend order",
            [new SceneDefinition("scene", Enumerable.Range(0, nodes.Count))], nodes, meshes, materials);
    }

    /// <summary>Publishes actual rest positions using the shared evaluator.</summary>
    /// <param name="document">The immutable fixture.</param>
    /// <returns>The original evaluator and its complete workspace.</returns>
    private static (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) Rest(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        return (evaluator, pose);
    }

    /// <summary>Creates a coherent perspective camera with an exact axial eye and viewing direction.</summary>
    /// <param name="eyeZ">The world-space eye coordinate on Z.</param>
    /// <param name="forward">The unit direction toward the geometry.</param>
    /// <returns>The actual camera frame consumed by draw ordering.</returns>
    private static CameraFrame Camera(float eyeZ, Vector3 forward)
    {
        return new CameraFrame(
            new CameraPose(new Vector3(0, 0, eyeZ), forward, Vector3.UnitY),
            CameraLens.Perspective(MathF.PI / 3, 0.1f, 100), 1);
    }

    /// <summary>Supplies one coherent native camera sample with fixed finite lighting.</summary>
    /// <param name="camera">The frame whose eye and forward direction determine transparent depth.</param>
    /// <returns>The native render parameters, without reimplementing their depth calculation.</returns>
    private static SceneRenderParameters Parameters(CameraFrame camera)
    {
        return new SceneRenderParameters(camera, Vector3.Zero, Vector3.UnitZ, 1, Vector3.Zero);
    }
}
