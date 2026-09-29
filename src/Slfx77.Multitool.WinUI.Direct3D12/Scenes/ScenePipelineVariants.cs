using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Assigns fixed ownership slots to the renderer's bounded material and rasterizer combinations.</summary>
internal static class ScenePipelineVariants
{
    /// <summary>Four alpha modes times two sidedness, winding, depth and fill modes.</summary>
    internal const int Count = 64;

    /// <summary>Finds one precreated pipeline without compiling or allocating when presentation options change.</summary>
    /// <param name="alphaMode">Exactly Opaque, Mask, Blend or Additive.</param>
    /// <param name="doubleSided">Whether the source material retains back faces.</param>
    /// <param name="flipWinding">Whether a known rigid reflection reverses the front convention.</param>
    /// <param name="sky">Whether the draw uses the background depth policy.</param>
    /// <param name="wireframe">Whether the draw rasterizes triangle edges.</param>
    /// <returns>A slot in the inclusive range zero through sixty-three.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha mode is undefined.</exception>
    internal static int GetIndex(SceneAlphaMode alphaMode, bool doubleSided, bool flipWinding,
        bool sky, bool wireframe)
    {
        if (alphaMode is < SceneAlphaMode.Opaque or > SceneAlphaMode.Additive)
            throw new ArgumentOutOfRangeException(nameof(alphaMode));
        return (wireframe ? 32 : 0) + (sky ? 16 : 0) + (int)alphaMode * 4 +
               (doubleSided ? 2 : 0) + (flipWinding ? 1 : 0);
    }

    /// <summary>Preserves material sidedness for surfaces while exposing every edge in wireframe mode.</summary>
    /// <param name="doubleSided">Whether the source material retains back-facing surfaces.</param>
    /// <param name="wireframe">Whether triangle edges replace filled surfaces.</param>
    /// <returns>True only for filled, single-sided material draws.</returns>
    internal static bool ShouldCullBackFaces(bool doubleSided, bool wireframe)
    {
        return !doubleSided && !wireframe;
    }
}
