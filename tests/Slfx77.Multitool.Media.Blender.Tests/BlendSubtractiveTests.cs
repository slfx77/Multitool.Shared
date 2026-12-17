// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks that the writer refuses portable Subtractive alpha before staging Blender, and admits a Subtractive material
///     whose declared render-state blend is disabled or affine.
/// </summary>
public sealed class BlendSubtractiveTests
{
    /// <summary>A portable Subtractive material is refused with the text the importer shares.</summary>
    [Fact]
    public void PortableSubtractiveIsRefused()
    {
        var material = new SceneMaterial("m", Vector4.One, alphaMode: SceneAlphaMode.Subtractive);

        Assert.Equal(BlendSubtractive.Message, BlendSubtractive.Limitation(material));
        var error = Assert.Throws<NotSupportedException>(() =>
            BlendSubtractive.RequireSupported(Single(materials: [material]), TestContext.Current.CancellationToken));
        Assert.Equal("Material 0: " + BlendSubtractive.Message, error.Message);
    }

    /// <summary>
    ///     SRC_ALPHA/ONE reverse subtraction with ZERO/ONE alpha is affine, so it draws through its own display graph and
    ///     no material check refuses it.
    /// </summary>
    [Fact]
    public void AffineReverseSubtractionIsAdmitted()
    {
        var material = Subtractive(true);
        var document = Single(materials: [material]);
        var token = TestContext.Current.CancellationToken;

        Assert.Null(BlendSubtractive.Limitation(material));
        Assert.Null(BlendTransmission.Limitation(material));
        Assert.Null(BlendClearcoat.Limitation(material));
        BlendSubtractive.RequireSupported(document, token);
        BlendTransmission.RequireSupported(document, token);
        BlendClearcoat.RequireSupported(document, token);
    }

    /// <summary>A disabled render-state blend draws opaque, so the Subtractive mode is not refused.</summary>
    [Fact]
    public void DisabledBlendIsAdmitted()
    {
        var material = Subtractive(false);

        Assert.Null(BlendSubtractive.Limitation(material));
        BlendSubtractive.RequireSupported(Single(materials: [material]), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     A Max blend is not affine, so the importer falls back to the portable mode. The writer refuses the material,
    ///     and the plan shows that refusal beside the non-affine blend row.
    /// </summary>
    [Fact]
    public void NonAffineBlendFallsBackAndThePlanShowsTheRefusal()
    {
        var material = Subtractive(true, SceneBlendOperation.Max);
        var document = Single(materials: [material]);

        Assert.Equal(BlendSubtractive.Message, BlendSubtractive.Limitation(material));
        Assert.Throws<NotSupportedException>(() =>
            BlendSubtractive.RequireSupported(document, TestContext.Current.CancellationToken));
        var plan = Plan(document);
        var blend = Row(plan, SceneElementKind.Material, "renderState/blend");
        Assert.Equal(BlendReasonCodes.BlendNonAffine, blend.ReasonCode);
        var alphaMode = Row(plan, SceneElementKind.Material, "alphaMode");
        Assert.Equal(ModelFidelityOutcome.Degraded, alphaMode.Outcome);
        Assert.Equal(BlendReasonCodes.AlphaSubtractiveUnsupported, alphaMode.ReasonCode);
    }

    /// <summary>An affine reverse subtraction draws its own graph, so the plan has no alpha-mode row.</summary>
    [Fact]
    public void AffineBlendPlanHasNoAlphaModeRow()
    {
        var plan = Plan(Single(materials: [Subtractive(true)]));

        Assert.DoesNotContain(plan.Fidelity.Rows, row => row.FeatureId == "alphaMode");
    }

    /// <summary>Clearcoat and ordinary transmission refuse portable Subtractive alpha as they refuse Blend and Additive.</summary>
    [Fact]
    public void ClearcoatAndTransmissionRefusePortableSubtractive()
    {
        var coat = new SceneMaterial("coat", Vector4.One, alphaMode: SceneAlphaMode.Subtractive, unlit: false)
            { ClearcoatFactor = .5f, LightingModel = SceneLightingModel.MetallicRoughness };
        var transmissive = new SceneMaterial("transmissive", Vector4.One, alphaMode: SceneAlphaMode.Subtractive,
            unlit: false) { TransmissionFactor = .5f, LightingModel = SceneLightingModel.MetallicRoughness };

        Assert.NotNull(BlendClearcoat.Limitation(coat));
        Assert.NotNull(BlendTransmission.Limitation(transmissive));
    }

    /// <summary>Other portable modes are never refused by the Subtractive check.</summary>
    /// <param name="mode">A portable alpha mode other than Subtractive.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque)]
    [InlineData(SceneAlphaMode.Mask)]
    [InlineData(SceneAlphaMode.Blend)]
    [InlineData(SceneAlphaMode.Additive)]
    public void OtherModesAreNotRefused(SceneAlphaMode mode)
    {
        Assert.Null(BlendSubtractive.Limitation(new SceneMaterial("m", Vector4.One, alphaMode: mode)));
    }

    /// <summary>Creates a portable Subtractive material with a declared SRC_ALPHA/ONE color blend.</summary>
    /// <param name="enabled">Whether the declared blend is enabled.</param>
    /// <param name="operation">The color operation; reverse subtraction is affine and Max is not.</param>
    /// <returns>A Subtractive material that also declares a render-state blend.</returns>
    private static SceneMaterial Subtractive(bool enabled,
        SceneBlendOperation operation = SceneBlendOperation.ReverseSubtract)
    {
        var blend = new SceneBlendState(
            new SceneBlendEquation(Term(0, 1, SceneBlendInput.SourceAlpha), Term(1, 0, SceneBlendInput.Zero),
                operation, clamp: true),
            new SceneBlendEquation(Term(0, 0, SceneBlendInput.Zero), Term(1, 0, SceneBlendInput.Zero), clamp: true),
            enabled);
        return new SceneMaterial("effect", Vector4.One, alphaMode: SceneAlphaMode.Subtractive)
        {
            RenderState = new SceneRenderState(blend)
        };
    }
}
