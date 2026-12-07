// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneDeclaredAlphaFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the declared blend cutoff: its domain, its derivation from a blend and test pair and its agreement.</summary>
public sealed class SceneBlendAlphaCutoffTests
{
    /// <summary>Undeclared materials test nothing, as before.</summary>
    [Fact]
    public void TheDefaultDeclaresNoCutoff()
    {
        Assert.Null(new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend).BlendAlphaCutoff);
    }

    /// <summary>Blend, Additive and Subtractive carry a cutoff at both ends of the unit range; Opaque and Mask refuse one.</summary>
    /// <param name="mode">The portable alpha mode.</param>
    /// <param name="cutoff">The declared cutoff.</param>
    /// <param name="accepted">Whether structural validation accepts the declaration.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Blend, 0f, true)]
    [InlineData(SceneAlphaMode.Blend, 1f, true)]
    [InlineData(SceneAlphaMode.Additive, .0627451f, true)]
    [InlineData(SceneAlphaMode.Subtractive, .0627451f, true)]
    [InlineData(SceneAlphaMode.Opaque, .5f, false)]
    [InlineData(SceneAlphaMode.Mask, .5f, false)]
    [InlineData(SceneAlphaMode.Blend, -.0001f, false)]
    [InlineData(SceneAlphaMode.Blend, 1.0001f, false)]
    [InlineData(SceneAlphaMode.Blend, float.NaN, false)]
    [InlineData(SceneAlphaMode.Additive, float.PositiveInfinity, false)]
    [InlineData(SceneAlphaMode.Subtractive, float.PositiveInfinity, false)]
    public void ValidationChecksTheCutoffBesideTheAlphaMode(SceneAlphaMode mode, float cutoff, bool accepted)
    {
        var material = new SceneMaterial("tested", Vector4.One, alphaMode: mode) { BlendAlphaCutoff = cutoff };
        var document = Document(material);
        var token = TestContext.Current.CancellationToken;
        if (accepted)
        {
            SceneValidation.ValidateStructure(document, token);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(document, token));
        }

        Assert.Equal(cutoff, material.BlendAlphaCutoff);
    }

    /// <summary>A source pair of exact source-over and an exact GreaterEqual test derives Blend with that cutoff and no issue.</summary>
    [Fact]
    public void TheSummaryProjectsAnExactPairAsABlendWithItsCutoff()
    {
        var state = new SceneRenderState(Over(), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));

        var summary = SceneMaterialSummary.Derive("tested", Source(), state);

        Assert.Equal(SceneAlphaMode.Blend, summary.Material.AlphaMode);
        Assert.Equal(.5f, summary.Material.BlendAlphaCutoff);
        Assert.Equal(.5f, summary.Material.AlphaCutoff);
        Assert.DoesNotContain(summary.Issues, issue => issue.Feature == "render-state/alpha");
        Assert.Null(summary.Alpha.Mode);
        Assert.Same(state, summary.Material.RenderState);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>A source pair of exact reverse subtraction and an exact GreaterEqual test derives Subtractive with that cutoff.</summary>
    [Fact]
    public void TheSummaryProjectsAnExactPairAsASubtractiveWithItsCutoff()
    {
        var state = new SceneRenderState(Subtract(), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .25));

        var summary = SceneMaterialSummary.Derive("tested", Source(), state);

        Assert.Equal(SceneAlphaMode.Subtractive, summary.Material.AlphaMode);
        Assert.Equal(.25f, summary.Material.BlendAlphaCutoff);
        Assert.DoesNotContain(summary.Issues, issue => issue.Feature == "render-state/alpha");
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>A converted test part still derives the cutoff and reports the conversion as an alpha issue.</summary>
    [Fact]
    public void AConvertedPairIsReportedAsAnAlphaIssue()
    {
        var state = new SceneRenderState(Add(), new SceneAlphaTest(SceneCompareFunction.Greater, 128 / 255d, 128));

        var summary = SceneMaterialSummary.Derive("tested", Source(), state);

        Assert.Equal(SceneAlphaMode.Additive, summary.Material.AlphaMode);
        Assert.Equal(SceneNativeAlphaRule.Derive(state).Cutoff, summary.Material.BlendAlphaCutoff);
        Assert.Contains(summary.Issues, issue => issue.Feature == "render-state/alpha");
    }

    /// <summary>A pair the rule cannot read keeps today's projection: Opaque, no cutoff and the summary's alpha issue.</summary>
    [Fact]
    public void AnUnreadablePairKeepsTodaysProjection()
    {
        var over = new SceneBlendEquation(SourceAlpha, InverseSourceAlpha);
        var state = new SceneRenderState(new SceneBlendState(over, over),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));

        var material = SceneMaterial.FromSource("tested", Source(), state);

        Assert.Equal(SceneAlphaMode.Opaque, material.AlphaMode);
        Assert.Null(material.BlendAlphaCutoff);
        Assert.Contains(SceneMaterialSummary.Derive("tested", Source(), state).Issues,
            issue => issue.Feature == "render-state/alpha" && issue.Description.Contains("both enabled",
                StringComparison.Ordinal));
    }

    /// <summary>Portable fields that disagree with the derived cutoff fail the source agreement check.</summary>
    [Fact]
    public void TheAgreementCheckIncludesTheCutoff()
    {
        var state = new SceneRenderState(Over(), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));
        var derived = SceneMaterial.FromSource("tested", Source(), state);
        var agreeing = Copy(derived, .5f);
        var missing = Copy(derived, null);
        var different = Copy(derived, .25f);
        var token = TestContext.Current.CancellationToken;

        Assert.True(SceneMaterialSummary.Matches(agreeing, derived));
        Assert.False(SceneMaterialSummary.Matches(missing, derived));
        Assert.False(SceneMaterialSummary.Matches(different, derived));
        SceneValidation.ValidateStructure(Document(agreeing), token);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(missing), token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(different), token));
    }

    /// <summary>Composition copies the declared cutoff with every other material declaration.</summary>
    [Fact]
    public void CompositionKeepsTheCutoff()
    {
        var material = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = .125f
        };

        var copy = ModelCompositionResources.Material(material, 0, 0, TestContext.Current.CancellationToken);

        Assert.Equal(.125f, copy.BlendAlphaCutoff);
        Assert.Equal(SceneAlphaMode.Blend, copy.AlphaMode);
    }
}
