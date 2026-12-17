// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Decides which declared render-state members the stock native renderer honors for a material and its draws.</summary>
/// <remarks>
///     A portable material carries no source values, so only declarations the renderer reads directly are admitted on
///     it: draw ordering and view-depth adjustment (each admitted further by
///     <see cref="NativeSceneDrawOrderAdmission" />), the back-face lighting rule, and a blend declared together with an
///     enabled alpha test when <see cref="SceneNativeAlphaRule" /> reads them as the material's own alpha mode and blend
///     cutoff. A source material's alpha state must be exact under <see cref="SceneMaterialAlphaSummary" /> or under the
///     native rule. Back-face lighting is admitted on both unless a draw cannot honor it. Depth, stencil, culling,
///     winding, vertex-color routing and view-angle opacity keep their existing admission. Time and space are constant.
/// </remarks>
internal static class NativeSceneRenderStateAdmission
{
    /// <summary>Whether every member a portable material declares is one the native renderer interprets.</summary>
    /// <param name="material">A material without source values.</param>
    /// <returns>True for no render state, or for a state whose every declared member is admitted here.</returns>
    /// <exception cref="ArgumentNullException">The material is null.</exception>
    internal static bool AdmitsPortable(SceneMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.RenderState is not { } state)
        {
            return true;
        }

        if (state.Depth is not null || state.Stencil is not null || state.Cull is not null ||
            state.FrontFace is not null || state.VertexColorUse is not null || state.ViewAngleOpacity is not null)
        {
            return false;
        }

        if (state.Blend is null && state.AlphaTest is null)
        {
            return state.DrawOrder is not null || state.ViewDepthOffset is not null ||
                   state.BackFaceLighting is not null;
        }

        // The portable fields are what the renderer draws; the declaration must agree with them exactly.
        var rule = SceneNativeAlphaRule.Derive(state);
#pragma warning disable S1244 // The declared cutoff and the portable cutoff are one value, compared without a tolerance.
        return rule.Mode is { } mode && material.AlphaMode == mode && material.BlendAlphaCutoff == rule.Cutoff;
#pragma warning restore S1244
    }

    /// <summary>Whether a source material's blend and alpha-test declarations are exact for the native renderer.</summary>
    /// <param name="state">The source material's declared state.</param>
    /// <returns>True when the alpha summary is exact, or the blend and test pair is exact under the native rule.</returns>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    internal static bool HasExactAlpha(SceneRenderState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return SceneMaterialAlphaSummary.Derive(state).IsExact || SceneNativeAlphaRule.Derive(state).IsExact;
    }

    /// <summary>Refuses a back-face lighting declaration that one selected draw cannot honor.</summary>
    /// <param name="material">The draw's material.</param>
    /// <param name="primitive">The draw's geometry, whose normal mode decides whether an authored direction exists.</param>
    /// <param name="materialIndex">The original material identity used in the refusal.</param>
    /// <exception cref="ArgumentNullException">The material or primitive is null.</exception>
    /// <exception cref="NotSupportedException">The declaration has no reading on this draw.</exception>
    internal static void ValidateDraw(SceneMaterial material, ScenePrimitive primitive, int materialIndex)
    {
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(primitive);
        if (material.RenderState?.BackFaceLighting is not { } lighting)
        {
            return;
        }

        if (lighting == SceneBackFaceLighting.AuthoredNormal && primitive.NormalMode == SceneNormalMode.Flat)
        {
            throw new NotSupportedException(
                $"Native scene material {materialIndex} ('{material.Name}') declares authored back-face lighting on " +
                "a primitive whose normals are derived from each posed triangle, which have no authored direction.");
        }

        if (lighting == SceneBackFaceLighting.ReversedNormal && material.Source?.PaletteLight is not null)
        {
            throw new NotSupportedException(
                $"Native scene material {materialIndex} ('{material.Name}') declares reversed back-face lighting " +
                "on a palette light program, which lights both raster sides alike.");
        }
    }
}
