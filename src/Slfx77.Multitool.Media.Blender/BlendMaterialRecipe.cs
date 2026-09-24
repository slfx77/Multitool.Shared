// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Blender;

/// <summary>The compiled blend graph for one material with the error admission established against the declared equations.</summary>
/// <param name="Class">The admission class of the graph.</param>
/// <param name="Emission">Four per-component emission terms: RGB from the color equation, alpha from the alpha equation.</param>
/// <param name="Transmission">Four per-component transmission terms, clamped to [0, 1] when drawn.</param>
/// <param name="ObservedError">The conservative algebraic error bound over normalized RGBA, or null when no finite affine bound exists.</param>
internal sealed record BlendMaterialRecipe(BlendGraphClass Class, IReadOnlyList<BlendGraphTerm> Emission,
    IReadOnlyList<BlendGraphTerm> Transmission, double? ObservedError);
