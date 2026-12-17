using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks that existing exporters cannot silently discard structurally valid source-only behavior.</summary>
public sealed class SceneSourceAdmissionTests
{
    private static readonly int[] TriangleIndices = [0, 1, 2];

    /// <summary>Every existing export intent and the additive preparation path reject source-only declarations.</summary>
    /// <param name="feature">The independently valid declaration that requires a future writer lowering step.</param>
    [Theory]
    [InlineData("render-state")]
    [InlineData("layer-set")]
    [InlineData("collision-node")]
    [InlineData("joint-local")]
    [InlineData("authored-weights")]
    [InlineData("material-source")]
    [InlineData("source-lighting")]
    public void LegacyWritersRejectSourceBehaviorBeforePreparingOutput(string feature)
    {
        var document = Source(feature);
        var cancellation = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(document, cancellation);

        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, cancellation));
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(document, GltfExportIntent.Viewer, cancellation));
        Assert.Throws<InvalidDataException>(() =>
            SceneGltfBuilder.Build(document, GltfExportIntent.InterchangeWithMatrixSidecar, cancellation));
        Assert.Throws<InvalidDataException>(() => SceneAdditiveInterchange.Prepare(document, cancellation));

        Assert.Equal(feature == "material-source" ? SceneAlphaMode.Opaque : SceneAlphaMode.Additive,
            Assert.Single(document.Materials).AlphaMode);
        Assert.Equal(TriangleIndices, document.Meshes[0].Primitives[0].Indices);
        SceneValidation.ValidateStructure(document, cancellation);
    }

    /// <summary>Creates one triangle with a single source declaration; the source remains valid without legacy lowering.</summary>
    /// <param name="feature">One of the cases supplied by the caller.</param>
    /// <returns>An owned document with unchanged additive material and vertex/index data.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The test case has no fixture.</exception>
    private static ModelDocument Source(string feature)
    {
        var skinned = feature is "joint-local" or "authored-weights";
        var material = feature == "material-source"
            ? SceneMaterial.FromSource("surface",
                new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert))
            : new SceneMaterial("surface", Vector4.One, alphaMode: SceneAlphaMode.Additive)
            {
                LightingModel = feature == "source-lighting" ? SceneLightingModel.Phong : SceneLightingModel.Lambert,
                RenderState = feature == "render-state"
                    ? new SceneRenderState(depth: new SceneDepthState(false, true, SceneCompareFunction.Always))
                    : null
            };
        var node = new SceneNode("placement", Matrix4x4.Identity, meshIndex: 0, skinIndex: skinned ? 0 : null)
        {
            Role = feature == "collision-node" ? SceneNodeRole.Collision : SceneNodeRole.Transform
        };
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var weight = feature == "authored-weights" ? .5f : 1f;
        var influences = skinned ? new SceneSkinInfluences(1, [0, 0, 0], [weight, weight, weight]) : null;
        var mesh = new SceneMesh("triangle", [
            new ScenePrimitive("part", vertices, [0, 1, 2],
                0, skinInfluences: influences)
        ]);
        var skins = skinned
            ? new[]
            {
                new SceneSkin("palette", [1], [Matrix4x4.Identity])
                {
                    BindMode = feature == "joint-local"
                        ? SceneSkinBindMode.JointLocalIdentity
                        : SceneSkinBindMode.InverseBind
                }
            }
            : [];
        var layers = feature == "layer-set"
            ? new[] { new SceneLayerSet("hidden", "Hidden alternative", [0], false, "fixture.hidden") }
            : [];
        if (feature is not ("render-state" or "layer-set" or "collision-node" or "joint-local" or "authored-weights" or
            "material-source" or "source-lighting"))
        {
            throw new ArgumentOutOfRangeException(nameof(feature));
        }

        return new ModelDocument("fixture", "source admission",
            [new SceneDefinition("scene", skinned ? [0, 1] : [0])],
            skinned ? [node, new SceneNode("joint", Matrix4x4.Identity)] : [node],
            [mesh], [material], skins: skins, layerSets: layers);
    }
}
