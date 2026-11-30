// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks the GLB writer's rows for a declared blend cutoff and back-face lighting rule: each says what glTF draws,
///     none blocks the write and the source document keeps the declaration.
/// </summary>
public sealed class ModelGltfDeclaredRasterRowTests
{
    /// <summary>A blended material's cutoff is reported as unrepresented, without blocking and without a MASK cutoff.</summary>
    [Fact]
    public void ABlendCutoffIsDegradedWithoutBlocking()
    {
        var material = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = 16f / 255
        };
        var document = Document(material);

        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);

        var row = Assert.Single(plan.Fidelity, static row => row.FeatureId == "material/blend-alpha-cutoff");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal("material.blend-cutoff-unrepresented", row.ReasonCode);
        Assert.True(plan.IsSupported);
        Assert.DoesNotContain(plan.Limitations, limitation => limitation.FeatureId == row.FeatureId);
        Assert.Contains(plan.Fidelity, static alpha => alpha.ReasonCode == "material.ordinary-alpha-retained");
        Assert.Equal(16f / 255, document.Materials[0].BlendAlphaCutoff);
    }

    /// <summary>An undeclared material gets neither row.</summary>
    [Fact]
    public void UndeclaredMaterialsGetNoDeclaredRasterRows()
    {
        var plan = ModelGltfMaterials.Plan(Document(new SceneMaterial("blend", Vector4.One,
            alphaMode: SceneAlphaMode.Blend)
        {
            RenderState = new SceneRenderState(cull: SceneCullMode.None)
        }), 0, TestContext.Current.CancellationToken);

        Assert.DoesNotContain(plan.Fidelity, static row => row.FeatureId is "material/blend-alpha-cutoff" or
            "render-state/back-face-lighting");
    }

    /// <summary>
    ///     The reversed rule is glTF's own; the authored rule is unused without a lit back face, and degraded on a lit
    ///     double-sided output, never blocking.
    /// </summary>
    /// <param name="lighting">The declared rule.</param>
    /// <param name="cull">The declared culling, which decides the output's sidedness.</param>
    /// <param name="unlit">Whether the material is unlit.</param>
    /// <param name="outcome">The expected outcome.</param>
    /// <param name="reason">The expected reason code.</param>
    [Theory]
    [InlineData(SceneBackFaceLighting.ReversedNormal, SceneCullMode.None, false, ModelFidelityOutcome.Exact,
        "material.back-face-lighting-retained")]
    [InlineData(SceneBackFaceLighting.AuthoredNormal, SceneCullMode.Back, false, ModelFidelityOutcome.Exact,
        "material.back-face-lighting-unused")]
    [InlineData(SceneBackFaceLighting.AuthoredNormal, SceneCullMode.None, true, ModelFidelityOutcome.Exact,
        "material.back-face-lighting-unused")]
    [InlineData(SceneBackFaceLighting.AuthoredNormal, SceneCullMode.None, false, ModelFidelityOutcome.Degraded,
        "material.back-face-normal-reversed")]
    public void BackFaceLightingRowsFollowTheOutputSidedness(SceneBackFaceLighting lighting, SceneCullMode cull,
        bool unlit, ModelFidelityOutcome outcome, string reason)
    {
        var state = new SceneRenderState(cull: cull,
            frontFace: cull == SceneCullMode.Back ? SceneFaceWinding.CounterClockwise : null,
            backFaceLighting: lighting);
        var document = Document(new SceneMaterial("sided", Vector4.One, unlit: unlit) { RenderState = state });

        var plan = ModelGltfMaterials.Plan(document, 0, TestContext.Current.CancellationToken);

        var row = Assert.Single(plan.Fidelity, static row => row.FeatureId == "render-state/back-face-lighting");
        Assert.Equal(outcome, row.Outcome);
        Assert.Equal(reason, row.ReasonCode);
        Assert.True(plan.IsSupported);
        Assert.DoesNotContain(plan.Limitations, static limitation =>
            limitation.FeatureId == "render-state/back-face-lighting");
        Assert.Same(state, document.Materials[0].RenderState);
    }

    /// <summary>A document with one material and no geometry.</summary>
    /// <param name="material">The material.</param>
    /// <returns>The document.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "declared raster", [new SceneDefinition("scene", [])], [], [], [material],
            [], []);
    }
}
