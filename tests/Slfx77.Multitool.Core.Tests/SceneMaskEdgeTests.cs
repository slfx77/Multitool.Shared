// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneDeclaredAlphaFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the declared mask edge: its default, its Mask-only domain and that nothing infers it.</summary>
public sealed class SceneMaskEdgeTests
{
    /// <summary>Every material keeps today's smoothed edge unless the adapter declares otherwise.</summary>
    [Fact]
    public void TheDefaultIsSmoothed()
    {
        Assert.Equal(SceneMaskEdge.Smoothed, new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask).MaskEdge);
        Assert.Equal(0, (int)SceneMaskEdge.Smoothed);
    }

    /// <summary>An exact edge is valid only on Mask; Smoothed is valid everywhere.</summary>
    /// <param name="mode">The portable alpha mode.</param>
    /// <param name="edge">The declared edge.</param>
    /// <param name="accepted">Whether structural validation accepts the declaration.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Mask, SceneMaskEdge.Exact, true)]
    [InlineData(SceneAlphaMode.Mask, SceneMaskEdge.Smoothed, true)]
    [InlineData(SceneAlphaMode.Opaque, SceneMaskEdge.Smoothed, true)]
    [InlineData(SceneAlphaMode.Blend, SceneMaskEdge.Smoothed, true)]
    [InlineData(SceneAlphaMode.Opaque, SceneMaskEdge.Exact, false)]
    [InlineData(SceneAlphaMode.Blend, SceneMaskEdge.Exact, false)]
    [InlineData(SceneAlphaMode.Additive, SceneMaskEdge.Exact, false)]
    [InlineData(SceneAlphaMode.Mask, (SceneMaskEdge)2, false)]
    public void ValidationAdmitsExactOnlyOnMask(SceneAlphaMode mode, SceneMaskEdge edge, bool accepted)
    {
        var material = new SceneMaterial("tested", Vector4.One, alphaMode: mode, alphaCutoff: 200f / 255)
        {
            MaskEdge = edge
        };
        var document = Document(material);
        var token = TestContext.Current.CancellationToken;
        if (accepted)
        {
            SceneValidation.ValidateStructure(document, token);
            SceneValidation.Validate(document, token);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(document, token));
        }

        Assert.Equal(edge, material.MaskEdge);
    }

    /// <summary>A source GreaterEqual test derives a mask whose edge stays Smoothed; only the adapter declares Exact.</summary>
    /// <param name="compare">An enabled source compare that derives a mask.</param>
    [Theory]
    [InlineData(SceneCompareFunction.GreaterEqual)]
    [InlineData(SceneCompareFunction.Greater)]
    public void TheSummaryNeverInfersAnExactEdge(SceneCompareFunction compare)
    {
        var state = new SceneRenderState(Over(false), new SceneAlphaTest(compare, 200 / 255d, 200));

        var material = SceneMaterial.FromSource("park", Source(), state);

        Assert.Equal(SceneAlphaMode.Mask, material.AlphaMode);
        Assert.Equal(SceneMaskEdge.Smoothed, material.MaskEdge);
    }

    /// <summary>The source agreement check ignores the declared edge, so an adapter may declare it on a derived mask.</summary>
    [Fact]
    public void AnExactEdgeOnADerivedMaskPassesTheAgreementCheck()
    {
        var state = new SceneRenderState(Over(false), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5));
        var derived = SceneMaterial.FromSource("park", Source(), state);
        var exact = new SceneMaterial(derived.Name, derived.BaseColor, derived.Texture, derived.AlphaMode,
            derived.AlphaCutoff, derived.DoubleSided, derived.Unlit)
        {
            LightingModel = derived.LightingModel,
            Source = derived.Source,
            RenderState = derived.RenderState,
            MaskEdge = SceneMaskEdge.Exact
        };

        Assert.True(SceneMaterialSummary.Matches(exact, derived));
        SceneValidation.ValidateStructure(Document(exact), TestContext.Current.CancellationToken);
    }

    /// <summary>Composition copies the declared edge with every other material declaration.</summary>
    [Fact]
    public void CompositionKeepsTheEdge()
    {
        var material = new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask)
        {
            MaskEdge = SceneMaskEdge.Exact
        };

        var copy = ModelCompositionResources.Material(material, 0, 0, TestContext.Current.CancellationToken);

        Assert.Equal(SceneMaskEdge.Exact, copy.MaskEdge);
    }
}
