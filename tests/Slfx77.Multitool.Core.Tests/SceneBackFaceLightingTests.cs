// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;
using static Slfx77.Multitool.Core.Tests.SceneDeclaredAlphaFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the declared back-face lighting rule and that the model dump writes the three declared members only when
///     a document declares them.
/// </summary>
public sealed class SceneBackFaceLightingTests
{
    /// <summary>The rule is undeclared by default and retained exactly when declared.</summary>
    /// <param name="lighting">A defined rule.</param>
    [Theory]
    [InlineData(SceneBackFaceLighting.ReversedNormal)]
    [InlineData(SceneBackFaceLighting.AuthoredNormal)]
    public void TheRuleIsRetainedOnlyWhenDeclared(SceneBackFaceLighting lighting)
    {
        Assert.Null(new SceneRenderState().BackFaceLighting);
        var state = new SceneRenderState(cull: SceneCullMode.None, backFaceLighting: lighting);
        Assert.Equal(lighting, state.BackFaceLighting);
        Assert.Equal(SceneCullMode.None, state.Cull);
        var material = new SceneMaterial("two-sided", Vector4.One, doubleSided: true, unlit: false)
        {
            RenderState = state
        };
        SceneValidation.ValidateStructure(Document(material), TestContext.Current.CancellationToken);
        Assert.Same(state, material.RenderState);
    }

    /// <summary>An undefined rule is refused like any other undefined render-state enum.</summary>
    [Fact]
    public void AnUndefinedRuleIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>("backFaceLighting",
            () => new SceneRenderState(backFaceLighting: (SceneBackFaceLighting)2));
    }

    /// <summary>A document that declares none of the three members dumps none of them.</summary>
    [Fact]
    public void UndeclaredMembersAreNotDumped()
    {
        var blend = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(1))
        };
        var mask = new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask);

        using var json = Dump(Document(blend, mask));

        var materials = json.RootElement.GetProperty("document").GetProperty("materials");
        foreach (var material in materials.EnumerateArray())
        {
            Assert.False(material.TryGetProperty("blendAlphaCutoff", out _));
            Assert.False(material.TryGetProperty("maskEdge", out _));
        }

        Assert.False(materials[0].GetProperty("renderState").TryGetProperty("backFaceLighting", out _));
        Assert.Equal(JsonValueKind.Object, materials[0].GetProperty("renderState").GetProperty("drawOrder").ValueKind);
    }

    /// <summary>Declared members dump by value and member name, the cutoff right after the mask cutoff.</summary>
    [Fact]
    public void DeclaredMembersAreDumped()
    {
        var blend = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = .125f,
            RenderState = new SceneRenderState(backFaceLighting: SceneBackFaceLighting.AuthoredNormal)
        };
        var mask = new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask)
        {
            MaskEdge = SceneMaskEdge.Exact
        };

        using var json = Dump(Document(blend, mask));

        var materials = json.RootElement.GetProperty("document").GetProperty("materials");
        Assert.Equal(.125f, materials[0].GetProperty("blendAlphaCutoff").GetSingle());
        var names = materials[0].EnumerateObject().Select(static property => property.Name).ToList();
        Assert.Equal(names.IndexOf("alphaCutoff") + 1, names.IndexOf("blendAlphaCutoff"));
        Assert.Equal("AuthoredNormal",
            materials[0].GetProperty("renderState").GetProperty("backFaceLighting").GetString());
        Assert.Equal("Exact", materials[1].GetProperty("maskEdge").GetString());
        Assert.False(materials[1].TryGetProperty("blendAlphaCutoff", out _));
    }
}
