using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separates fully opaque blend fragments from soft coverage without changing authored materials.</summary>
internal static class SceneBlendFragmentPolicy
{
    /// <summary>Internal shader mode accepting only effective alpha one with full raster coverage.</summary>
    internal const float OpaqueOnlyShaderMode = 4;

    /// <summary>Internal shader mode retaining blend fragments whose effective alpha is not one.</summary>
    internal const float SoftOnlyShaderMode = 5;

    /// <summary>Identifies ordinary blended surfaces whose alpha-one fragments completely cover their backing.</summary>
    /// <param name="material">Already admitted immutable material, or null for the opaque default surface.</param>
    /// <param name="sky">Whether the placement uses the depth-free background pass.</param>
    /// <param name="wireframe">Whether edge rasterization replaces the surface presentation.</param>
    /// <returns>True only for nontransmissive blended surfaces using ordinary filled world drawing.</returns>
    /// <remarks>
    ///     The shader applies this split to the complete sampled alpha, including animated factors and vertex colors.
    ///     Source render states and extensions must pass the existing native admission before this policy is used.
    ///     Transmission is excluded even when its current factor is zero if it retains a transmission map.
    ///     Time and auxiliary space are constant.
    /// </remarks>
    internal static bool IsEligible(SceneMaterial? material, bool sky, bool wireframe)
    {
        return !sky && !wireframe && material is { AlphaMode: SceneAlphaMode.Blend, TransmissionTexture: null } &&
               material.TransmissionFactor <= 0;
    }
}
