using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Assigns fixed ownership slots to the renderer's bounded material and rasterizer combinations.</summary>
internal static class ScenePipelineVariants
{
    /// <summary>Five alpha modes times two sidedness, winding, depth and fill modes.</summary>
    internal const int Count = 80;

    /// <summary>Opaque/masked view-depth draws times sidedness, winding and fill; no sky or transmissive variants.</summary>
    internal const int ViewDepthOffsetCount = 16;

    /// <summary>Finds one explicitly depth-writing surface variant without aliasing ordinary pipeline slots.</summary>
    /// <param name="alphaMode">Opaque or masked coverage only.</param>
    /// <param name="doubleSided">Whether both source faces remain visible.</param>
    /// <param name="flipWinding">Whether the known rigid transform reverses front winding.</param>
    /// <param name="wireframe">Whether the material-bearing draw uses triangle edges.</param>
    /// <returns>A slot from zero through fifteen in the separate depth-offset family.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha mode cannot use explicit view-depth offsets.</exception>
    internal static int GetViewDepthOffsetIndex(SceneAlphaMode alphaMode, bool doubleSided, bool flipWinding,
        bool wireframe)
    {
        if (alphaMode is not (SceneAlphaMode.Opaque or SceneAlphaMode.Mask))
        {
            throw new ArgumentOutOfRangeException(nameof(alphaMode));
        }

        return (wireframe ? 8 : 0) + (int)alphaMode * 4 + (doubleSided ? 2 : 0) + (flipWinding ? 1 : 0);
    }

    /// <summary>Finds one precreated pipeline without compiling or allocating when presentation options change.</summary>
    /// <param name="alphaMode">Exactly Opaque, Mask, Blend, Additive or Subtractive.</param>
    /// <param name="doubleSided">Whether the source material retains back faces.</param>
    /// <param name="flipWinding">Whether a known rigid reflection reverses the front convention.</param>
    /// <param name="sky">Whether the draw uses the background depth policy.</param>
    /// <param name="wireframe">Whether the draw rasterizes triangle edges.</param>
    /// <returns>A slot in the inclusive range zero through seventy-nine.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha mode is undefined.</exception>
    /// <remarks>
    ///     Each alpha mode owns four sidedness and winding slots, so the five modes fill twenty slots. Sky and wireframe
    ///     then double that range twice. Every combination maps to its own slot.
    /// </remarks>
    internal static int GetIndex(SceneAlphaMode alphaMode, bool doubleSided, bool flipWinding,
        bool sky, bool wireframe)
    {
        if (alphaMode is < SceneAlphaMode.Opaque or > SceneAlphaMode.Subtractive)
        {
            throw new ArgumentOutOfRangeException(nameof(alphaMode));
        }

        return (wireframe ? 40 : 0) + (sky ? 20 : 0) + (int)alphaMode * 4 +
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
