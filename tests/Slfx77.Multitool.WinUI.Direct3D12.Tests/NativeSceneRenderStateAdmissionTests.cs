// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using PaletteScenes = Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks which declared render-state members native admission accepts for the blend cutoff and back faces.</summary>
public sealed class NativeSceneRenderStateAdmissionTests
{
    private static readonly int[] TriangleIndices = [0, 1, 2];

    private static readonly SceneVertex[] TriangleVertices =
    [
        new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
        new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
    ];

    /// <summary>The SRC_ALPHA factor.</summary>
    private static SceneBlendTerm SourceAlpha => new(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);

    /// <summary>The INV_SRC_ALPHA factor.</summary>
    private static SceneBlendTerm InverseSourceAlpha => new(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);

    /// <summary>A portable blend whose declared pair the rule reads as its own mode and cutoff is admitted.</summary>
    /// <param name="compare">The source compare.</param>
    /// <param name="reference">The normalized reference.</param>
    [Theory]
    [InlineData(SceneCompareFunction.GreaterEqual, .5)]
    [InlineData(SceneCompareFunction.GreaterEqual, 16 / 255d)]
    [InlineData(SceneCompareFunction.Greater, 128 / 255d)]
    public void APortableBlendWithItsDeclaredTestIsAdmitted(SceneCompareFunction compare, double reference)
    {
        var state = new SceneRenderState(Over(), new SceneAlphaTest(compare, reference));
        var material = new SceneMaterial("tested", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = SceneNativeAlphaRule.Derive(state).Cutoff,
            RenderState = state
        };

        Assert.True(NativeSceneRenderStateAdmission.AdmitsPortable(material));
        NativeSceneMaterialAdmission.Validate(Document(material), 0, TestContext.Current.CancellationToken);
    }

    /// <summary>A missing or different cutoff, a different mode or an inexact blend part is refused.</summary>
    /// <param name="declaration">The disagreeing declaration.</param>
    [Theory]
    [InlineData("missing cutoff")]
    [InlineData("different cutoff")]
    [InlineData("additive mode")]
    [InlineData("inexact blend")]
    [InlineData("blend only")]
    public void DisagreeingPortableDeclarationsAreRefused(string declaration)
    {
        var over = new SceneBlendEquation(SourceAlpha, InverseSourceAlpha);
        var state = declaration switch
        {
            "inexact blend" => new SceneRenderState(new SceneBlendState(over, over),
                new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5)),
            "blend only" => new SceneRenderState(Over()),
            _ => new SceneRenderState(Over(), new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5))
        };
        var material = new SceneMaterial("tested", Vector4.One,
            alphaMode: declaration == "additive mode" ? SceneAlphaMode.Additive : SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = declaration switch
            {
                "missing cutoff" or "blend only" => null,
                "different cutoff" => .25f,
                _ => .5f
            },
            RenderState = state
        };

        Assert.False(NativeSceneRenderStateAdmission.AdmitsPortable(material));
        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Document(material), 0, TestContext.Current.CancellationToken));
        Assert.Contains("source render state requires explicit native interpretation", failure.Message,
            StringComparison.Ordinal);
    }

    /// <summary>A portable blend cutoff with no render state needs no declaration and is admitted.</summary>
    [Fact]
    public void APortableCutoffWithoutRenderStateIsAdmitted()
    {
        var material = new SceneMaterial("tested", Vector4.One, alphaMode: SceneAlphaMode.Additive)
        {
            BlendAlphaCutoff = 32f / 255
        };

        NativeSceneMaterialAdmission.Validate(Document(material), 0, TestContext.Current.CancellationToken);
    }

    /// <summary>A source pair the rule reads exactly is admitted; a converted one stays refused, as a converted mask is.</summary>
    /// <param name="exact">Whether the test reference is exactly representable.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASourcePairIsAdmittedOnlyWhenExact(bool exact)
    {
        var state = new SceneRenderState(Over(), exact
            ? new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5)
            : new SceneAlphaTest(SceneCompareFunction.Greater, 128 / 255d, 128));
        var material = SceneMaterial.FromSource("tested", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert), state);
        var document = Document(material);

        Assert.Equal(exact, NativeSceneRenderStateAdmission.HasExactAlpha(state));
        Assert.Equal(SceneAlphaMode.Blend, material.AlphaMode);
        if (exact)
        {
            NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken);
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                NativeSceneMaterialAdmission.Validate(document, 0, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Presentation-only portable states keep their admission; back-face lighting joins them.</summary>
    /// <param name="lighting">The declared rule.</param>
    [Theory]
    [InlineData(SceneBackFaceLighting.ReversedNormal)]
    [InlineData(SceneBackFaceLighting.AuthoredNormal)]
    public void BackFaceLightingIsAdmittedOnPortableAndSourceMaterials(SceneBackFaceLighting lighting)
    {
        var portable = new SceneMaterial("portable", Vector4.One, doubleSided: true, unlit: false)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(2), backFaceLighting: lighting)
        };
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var source = SceneMaterial.FromSource("source", new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.Lambert),
            new SceneRenderState(new SceneBlendState(replace, replace, false),
                new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false), cull: SceneCullMode.None,
                backFaceLighting: lighting));
        var token = TestContext.Current.CancellationToken;

        Assert.True(NativeSceneRenderStateAdmission.AdmitsPortable(portable));
        Assert.True(NativeSceneRenderStateAdmission.AdmitsPortable(
            new SceneMaterial("lighting only", Vector4.One, unlit: false)
            {
                RenderState = new SceneRenderState(backFaceLighting: lighting)
            }));
        NativeSceneMaterialAdmission.Validate(Document(portable), 0, token);
        NativeSceneMaterialAdmission.Validate(Document(source), 0, token);
    }

    /// <summary>The authored rule has no direction on a primitive whose normals are derived from each posed triangle.</summary>
    [Fact]
    public void AuthoredLightingOnDerivedNormalsIsRefused()
    {
        var material = new SceneMaterial("flat", Vector4.One, doubleSided: true, unlit: false)
        {
            RenderState = new SceneRenderState(backFaceLighting: SceneBackFaceLighting.AuthoredNormal)
        };
        var reversed = new SceneMaterial("flat", Vector4.One, doubleSided: true, unlit: false)
        {
            RenderState = new SceneRenderState(backFaceLighting: SceneBackFaceLighting.ReversedNormal)
        };
        var token = TestContext.Current.CancellationToken;

        var failure = Assert.Throws<NotSupportedException>(() =>
            NativeSceneMaterialAdmission.Validate(Document(material, SceneNormalMode.Flat), 0, token));
        Assert.Contains("authored back-face lighting", failure.Message, StringComparison.Ordinal);
        NativeSceneMaterialAdmission.Validate(Document(reversed, SceneNormalMode.Flat), 0, token);
        NativeSceneMaterialAdmission.Validate(Document(material), 0, token);
    }

    /// <summary>The palette light program lights both sides alike, so only the authored rule is admitted on it.</summary>
    /// <param name="lighting">The declared rule.</param>
    /// <param name="accepted">Whether admission accepts it.</param>
    [Theory]
    [InlineData(SceneBackFaceLighting.AuthoredNormal, true)]
    [InlineData(SceneBackFaceLighting.ReversedNormal, false)]
    public void PaletteLightAdmitsOnlyTheAuthoredRule(SceneBackFaceLighting lighting, bool accepted)
    {
        var (png, _, digest) = PaletteScenes.Png(2, 2, static (_, _) => 0);
        var factory = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0),
            PaletteScenes.Constant(digest, ScenePaletteLightValue.Zero), true);
        var declared = factory.RenderState!;
        var material = SceneMaterial.FromSource("lit", factory.Source!, new SceneRenderState(declared.Blend,
            declared.AlphaTest, cull: declared.Cull, frontFace: declared.FrontFace, backFaceLighting: lighting));
        var document = PaletteScenes.Document([material], [png], [PaletteScenes.Quad(0)]);
        var token = TestContext.Current.CancellationToken;
        NativeSceneMaterialAdmission.Validate(
            PaletteScenes.Document([factory], [png], [PaletteScenes.Quad(0)]), 0, token);

        if (accepted)
        {
            NativeSceneMaterialAdmission.Validate(document, 0, token);
        }
        else
        {
            var failure = Assert.Throws<NotSupportedException>(() =>
                NativeSceneMaterialAdmission.Validate(document, 0, token));
            Assert.Contains("palette light", failure.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>Exact source-over with the portable Blend profile's alpha equation.</summary>
    /// <returns>The enabled blend state.</returns>
    private static SceneBlendState Over()
    {
        return new SceneBlendState(new SceneBlendEquation(SourceAlpha, InverseSourceAlpha),
            new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha));
    }

    /// <summary>One triangle using material zero.</summary>
    /// <param name="material">The only material.</param>
    /// <param name="normalMode">The primitive's normal mode.</param>
    /// <returns>A structurally valid document.</returns>
    private static ModelDocument Document(SceneMaterial material, SceneNormalMode normalMode = SceneNormalMode.Vertex)
    {
        return new ModelDocument("test", "native render-state admission", [new SceneDefinition("world", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", TriangleVertices, TriangleIndices, 0,
                normalMode: normalMode)])],
            [material], [], []);
    }
}
