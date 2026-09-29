// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The compiled blend terms for one material and, for an affine state, how the importer draws it in display
///     space.
/// </summary>
/// <param name="Class">The structural class of the state.</param>
/// <param name="Emission">Four per-component source terms: RGB from the color equation, alpha from the alpha equation.</param>
/// <param name="Transmission">Four per-component destination factors, in the same order.</param>
/// <param name="Display">
///     The display-space fit, its bound and its lit curve for an affine state; null for a non-affine or
///     destination-alpha state, which has no plan-time graph.
/// </param>
internal sealed record BlendMaterialRecipe(
    BlendGraphClass Class,
    IReadOnlyList<BlendGraphTerm> Emission,
    IReadOnlyList<BlendGraphTerm> Transmission,
    BlendDisplayRecipe? Display);
