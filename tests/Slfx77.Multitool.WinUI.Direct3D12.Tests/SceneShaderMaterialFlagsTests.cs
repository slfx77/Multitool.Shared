// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Pins how the declared blend cutoff, mask edge and back-face rule enter the existing constant lanes, and that an
///     undeclared material's lanes keep their previous values.
/// </summary>
public sealed class SceneShaderMaterialFlagsTests
{
    /// <summary>Normal policy three marks only defined authored normals that light both sides.</summary>
    /// <param name="status">A normal sample outcome.</param>
    /// <param name="lighting">The declared rule, or null.</param>
    /// <param name="expected">The shader policy value.</param>
    [Theory]
    [InlineData(SceneNormalStatus.Defined, SceneBackFaceLighting.AuthoredNormal, 3f)]
    [InlineData(SceneNormalStatus.Defined, SceneBackFaceLighting.ReversedNormal, 0f)]
    [InlineData(SceneNormalStatus.Defined, null, 0f)]
    [InlineData(SceneNormalStatus.Unlit, SceneBackFaceLighting.AuthoredNormal, 0f)]
    [InlineData(SceneNormalStatus.SurfaceDerived, SceneBackFaceLighting.AuthoredNormal, 2f)]
    [InlineData(SceneNormalStatus.SingularMap, SceneBackFaceLighting.AuthoredNormal, 1f)]
    [InlineData(SceneNormalStatus.UndefinedNormalVector, SceneBackFaceLighting.ReversedNormal, 1f)]
    public void TheBackFaceRuleSelectsPolicyThreeOnlyForDefinedNormals(SceneNormalStatus status,
        SceneBackFaceLighting? lighting, float expected)
    {
        Assert.Equal(expected, SceneShaderConstants.CreateNormalFlag(status, lighting));
        if (lighting != SceneBackFaceLighting.AuthoredNormal)
        {
            Assert.Equal(SceneShaderConstants.CreateNormalFlag(status), SceneShaderConstants.CreateNormalFlag(status,
                lighting));
        }
    }

    /// <summary>A declared blend cutoff replaces the cutoff lane; every undeclared draw keeps the mask cutoff it had.</summary>
    [Fact]
    public void OnlyADeclaredBlendCutoffChangesTheCutoffLane()
    {
        var declared = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend, alphaCutoff: .75f)
        {
            BlendAlphaCutoff = 16f / 255
        };
        var additive = new SceneMaterial("add", Vector4.One, alphaMode: SceneAlphaMode.Additive)
        {
            BlendAlphaCutoff = 0
        };

        Assert.Equal(16f / 255, SceneShaderConstants.CreateCutoffFlag(declared));
        Assert.Equal(0f, SceneShaderConstants.CreateCutoffFlag(additive));
        Assert.Equal(.75f, SceneShaderConstants.CreateCutoffFlag(
            new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend, alphaCutoff: .75f)));
        Assert.Equal(.25f, SceneShaderConstants.CreateCutoffFlag(
            new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask, alphaCutoff: .25f)));
        Assert.Equal(.5f, SceneShaderConstants.CreateCutoffFlag(null));
    }

    /// <summary>The draw bits keep the point mask and add exactly the declared alpha bits.</summary>
    [Fact]
    public void DrawBitsAddOnlyDeclaredAlphaBits()
    {
        const uint points = 0x7ffu;
        var exactMask = new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask)
        {
            MaskEdge = SceneMaskEdge.Exact
        };
        var cutoff = new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)
        {
            BlendAlphaCutoff = .5f
        };

        Assert.Equal(1u << 16, SceneShaderConstants.ExactMaskEdgeBit);
        Assert.Equal(1u << 17, SceneShaderConstants.BlendAlphaCutoffBit);
        Assert.Equal(0u, points & (SceneShaderConstants.ExactMaskEdgeBit | SceneShaderConstants.BlendAlphaCutoffBit));
        Assert.Equal(points | SceneShaderConstants.ExactMaskEdgeBit,
            SceneShaderConstants.CreateDrawBits(points, exactMask));
        Assert.Equal(points | SceneShaderConstants.BlendAlphaCutoffBit,
            SceneShaderConstants.CreateDrawBits(points, cutoff));
        Assert.Equal(points, SceneShaderConstants.CreateDrawBits(points,
            new SceneMaterial("mask", Vector4.One, alphaMode: SceneAlphaMode.Mask)));
        Assert.Equal(points, SceneShaderConstants.CreateDrawBits(points,
            new SceneMaterial("blend", Vector4.One, alphaMode: SceneAlphaMode.Blend)));
        Assert.Equal(5u, SceneShaderConstants.CreateDrawBits(5u, null));
    }

    /// <summary>
    ///     Every alpha mode except Subtractive keeps its enum value in the alpha lane; Subtractive takes a blended lane
    ///     apart from the internal opaque-only and soft-only fragment modes.
    /// </summary>
    /// <param name="mode">The authored alpha mode.</param>
    /// <param name="expected">The shader alpha lane.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, 0f)]
    [InlineData(SceneAlphaMode.Mask, 1f)]
    [InlineData(SceneAlphaMode.Blend, 2f)]
    [InlineData(SceneAlphaMode.Additive, 3f)]
    [InlineData(SceneAlphaMode.Subtractive, 6f)]
    public void TheAlphaLaneKeepsEveryModeApartFromTheFragmentModes(SceneAlphaMode mode, float expected)
    {
        var flag = SceneShaderConstants.CreateAlphaFlag(mode);

        Assert.Equal(expected, flag);
        Assert.NotEqual(SceneBlendFragmentPolicy.OpaqueOnlyShaderMode, flag);
        Assert.NotEqual(SceneBlendFragmentPolicy.SoftOnlyShaderMode, flag);
    }

    /// <summary>The Subtractive lane is its named constant and lies in the blended range the shader tests.</summary>
    [Fact]
    public void TheSubtractiveLaneIsABlendedMode()
    {
        var flag = SceneShaderConstants.CreateAlphaFlag(SceneAlphaMode.Subtractive);

        Assert.Equal(SceneShaderConstants.SubtractiveShaderMode, flag);
        Assert.True(flag >= 2f);
    }

    /// <summary>A Subtractive blend cutoff enters the cutoff lane and draw bits exactly as a Blend cutoff does.</summary>
    [Fact]
    public void ASubtractiveCutoffUsesTheBlendCutoffLanes()
    {
        const uint points = 0x7ffu;
        var declared = new SceneMaterial("subtract", Vector4.One, alphaMode: SceneAlphaMode.Subtractive,
            alphaCutoff: .75f)
        {
            BlendAlphaCutoff = 16f / 255
        };
        var undeclared = new SceneMaterial("subtract", Vector4.One, alphaMode: SceneAlphaMode.Subtractive,
            alphaCutoff: .75f);

        Assert.Equal(16f / 255, SceneShaderConstants.CreateCutoffFlag(declared));
        Assert.Equal(points | SceneShaderConstants.BlendAlphaCutoffBit,
            SceneShaderConstants.CreateDrawBits(points, declared));
        Assert.Equal(.75f, SceneShaderConstants.CreateCutoffFlag(undeclared));
        Assert.Equal(points, SceneShaderConstants.CreateDrawBits(points, undeclared));
    }

    /// <summary>The draw bits occupy the lane that held the point mask, so the payload size is unchanged.</summary>
    [Fact]
    public void DrawBitsTravelInTheExistingLane()
    {
        var constants = new SceneShaderConstants(Matrix4x4.Identity, Vector4.One, Vector4.UnitX, Vector4.Zero,
            Vector4.Zero, drawBits: SceneShaderConstants.ExactMaskEdgeBit | SceneShaderConstants.BlendAlphaCutoffBit);

        Assert.Equal(SceneShaderConstants.ExactMaskEdgeBit | SceneShaderConstants.BlendAlphaCutoffBit,
            constants.DrawBits);
        Assert.Equal(SceneShaderConstants.ByteLength, Unsafe.SizeOf<SceneShaderConstants>());
    }
}
