// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exact blend and alpha-test declarations and a one-triangle document for the declared alpha members.</summary>
internal static class SceneDeclaredAlphaFixtures
{
    /// <summary>The SRC_ALPHA factor.</summary>
    internal static SceneBlendTerm SourceAlpha => new(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);

    /// <summary>The INV_SRC_ALPHA factor.</summary>
    internal static SceneBlendTerm InverseSourceAlpha => new(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha);

    /// <summary>Source-over with the portable Blend profile's alpha equation, both clamped: exact Blend.</summary>
    /// <param name="enabled">Whether blending is enabled.</param>
    /// <returns>The blend state.</returns>
    internal static SceneBlendState Over(bool enabled = true)
    {
        return new SceneBlendState(new SceneBlendEquation(SourceAlpha, InverseSourceAlpha),
            new SceneBlendEquation(SceneBlendTerm.One, InverseSourceAlpha), enabled);
    }

    /// <summary>SRC_ALPHA/ONE with the portable Additive profile's alpha equation, both clamped: exact Additive.</summary>
    /// <returns>The blend state.</returns>
    internal static SceneBlendState Add()
    {
        return new SceneBlendState(new SceneBlendEquation(SourceAlpha, SceneBlendTerm.One),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One));
    }

    /// <summary>SRC_ALPHA/ONE reverse subtraction with the portable Subtractive profile's ZERO/ONE alpha: exact Subtractive.</summary>
    /// <returns>The blend state.</returns>
    internal static SceneBlendState Subtract()
    {
        return new SceneBlendState(
            new SceneBlendEquation(SourceAlpha, SceneBlendTerm.One, SceneBlendOperation.ReverseSubtract),
            new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One));
    }

    /// <summary>A lit source with no layers, whose derived ordinary fields are all defaults.</summary>
    /// <returns>The source.</returns>
    internal static SceneMaterialSource Source()
    {
        return new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert);
    }

    /// <summary>Copies a material's alpha mode, cutoffs and declarations onto otherwise default ordinary fields.</summary>
    /// <param name="material">The material, whose remaining ordinary fields must be defaults.</param>
    /// <param name="blendAlphaCutoff">The blend cutoff of the copy.</param>
    /// <returns>An independently constructed material.</returns>
    internal static SceneMaterial Copy(SceneMaterial material, float? blendAlphaCutoff)
    {
        return new SceneMaterial(material.Name, material.BaseColor, material.Texture, material.AlphaMode,
            material.AlphaCutoff, material.DoubleSided, material.Unlit)
        {
            LightingModel = material.LightingModel,
            Source = material.Source,
            RenderState = material.RenderState,
            BlendAlphaCutoff = blendAlphaCutoff
        };
    }

    /// <summary>One triangle using material zero.</summary>
    /// <param name="materials">The materials.</param>
    /// <returns>A structurally complete document.</returns>
    internal static ModelDocument Document(params SceneMaterial[] materials)
    {
        return new ModelDocument("fixture", "declared alpha", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", ScenePoseTestScenes.Vertices(), [0, 1, 2], 0)])],
            materials);
    }
}
