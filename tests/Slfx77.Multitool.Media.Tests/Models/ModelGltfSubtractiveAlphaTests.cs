// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Checks that the glTF material plan blocks Subtractive output, whether the mode is a legacy portable field or derived
///     from an exact reverse-subtraction blend, instead of writing BLEND or another fallback.
/// </summary>
public sealed class ModelGltfSubtractiveAlphaTests
{
    private const string Blocked = "material.subtractive-unrepresented";
    private static readonly Vector4 BaseFactor = new(.5f, .25f, .75f, .5f);

    /// <summary>A legacy material without source render state is blocked with the subtractive reason.</summary>
    [Fact]
    public void LegacySubtractiveIsBlocked()
    {
        var material = new SceneMaterial("subtract", BaseFactor, alphaMode: SceneAlphaMode.Subtractive);

        var plan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        var refusal = Assert.Single(plan.Limitations, row => row.FeatureId == "material/alpha");
        Assert.Equal(Blocked, refusal.ReasonCode);
        Assert.Contains("removes light", refusal.Description, StringComparison.Ordinal);
    }

    /// <summary>An exact SRC_ALPHA/ONE reverse subtraction with ZERO/ONE alpha is blocked with the same reason.</summary>
    [Fact]
    public void SourceStateSubtractiveIsBlocked()
    {
        var material = SceneMaterial.FromSource("subtract",
            new SceneMaterialSource(BaseFactor, false, SceneLightingModel.MetallicRoughness),
            new SceneRenderState(
                new SceneBlendState(
                    new SceneBlendEquation(SourceAlpha(), SceneBlendTerm.One, SceneBlendOperation.ReverseSubtract),
                    new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One)),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)));
        Assert.Equal(SceneAlphaMode.Subtractive, material.AlphaMode);

        var plan = ModelGltfMaterials.Plan(Document(material), 0, TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.Null(plan.BlendPlan);
        var refusal = Assert.Single(plan.Limitations, row => row.FeatureId == "material/alpha");
        Assert.Equal(Blocked, refusal.ReasonCode);
        Assert.Contains("removes light", refusal.Description, StringComparison.Ordinal);
    }

    /// <summary>Creates the SRC_ALPHA factor.</summary>
    /// <returns>A factor equal to source alpha in every component.</returns>
    private static SceneBlendTerm SourceAlpha()
    {
        return new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
    }

    /// <summary>Creates a drawn triangle in explicit meter units and glTF basis so coordinate normalization is neutral.</summary>
    /// <param name="material">The only material, used by the triangle.</param>
    /// <returns>An owned source document without images.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        return new ModelDocument("fixture", "subtractive alpha", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
