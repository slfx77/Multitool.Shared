// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Builds the portable material a palette light program rides on, valid for Shared's native admission.</summary>
/// <remarks>
///     The material is unlit with base color one; its source carries the same base color, one BaseColor layer equal to
///     the base binding (identity swizzle, unit constant and scale, sample-times-accumulator modulation) and the program;
///     its render state declares exact alpha: blending disabled with the alpha test disabled (Opaque), or blending
///     disabled with an alpha test GreaterEqual 0.5 (Mask) when the program keys a transparent index, so the fallback's
///     tRNS keys the same texels. Culling is Back with counterclockwise winding, or None with no winding for a
///     double-sided material.
/// </remarks>
public static class ScenePaletteLightMaterials
{
    /// <summary>Creates the material.</summary>
    /// <param name="name">The material label.</param>
    /// <param name="baseTexture">The binding of the palettized base PNG (its default-state fallback).</param>
    /// <param name="program">The program.</param>
    /// <param name="doubleSided">Whether both faces draw.</param>
    /// <returns>The material.</returns>
    /// <exception cref="ArgumentNullException">The name or program is null.</exception>
    public static SceneMaterial Create(string name, SceneTextureBinding baseTexture, ScenePaletteLightProgram program,
        bool doubleSided = false)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(program);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var layer = BaseLayer(baseTexture);
        var alphaTest = program.TransparentIndex is null
            ? new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false)
            : new SceneAlphaTest(SceneCompareFunction.GreaterEqual, 0.5);
        var state = new SceneRenderState(new SceneBlendState(replace, replace, false), alphaTest, null, null,
            doubleSided ? SceneCullMode.None : SceneCullMode.Back,
            frontFace: doubleSided ? null : SceneFaceWinding.CounterClockwise);
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [layer])
        {
            PaletteLight = program
        };
        return SceneMaterial.FromSource(name, source, state);
    }

    /// <summary>The one BaseColor layer the factory's source holds, which validation (V2) requires.</summary>
    /// <param name="baseTexture">The base binding.</param>
    /// <returns>The identity layer: sample times accumulator, unit constant and scale, no generator.</returns>
    internal static SceneTextureLayer BaseLayer(SceneTextureBinding baseTexture)
    {
        var multiply = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One,
            SceneBlendInput.DestinationColor), SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(SceneTextureLayerRole.BaseColor, baseTexture, SceneTextureSwizzle.Identity,
            multiply, multiply, Vector4.One, Vector4.One);
    }
}
