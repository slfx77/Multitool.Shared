// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a property-specific factor projection and exact original texture occurrence after static admission.</summary>
/// <param name="Width">The source property's scalar or RGB width.</param>
/// <param name="FirstChannel">The first consumed RGBA coefficient; this is not a packed output-component index.</param>
/// <param name="Projection">Exact independent scalar algebra, requiring later curve rounding and range certification.</param>
/// <param name="SourceLayerIndex">The original source layer ordinal, or minus one when the property has no source map.</param>
/// <param name="Role">The independent sampled role, when the property consumes a material map.</param>
/// <param name="Binding">The exact pre-resource-remap portable binding, or null for an unmapped factor.</param>
internal sealed record ModelGltfPropertyMaterialProof(
    int Width,
    int FirstChannel,
    SceneTextureLayerProjection Projection,
    int SourceLayerIndex,
    SceneTextureLayerRole? Role,
    SceneTextureBinding? Binding)
{
    /// <summary>Returns affine coefficients for one property-local source component.</summary>
    /// <param name="component">Zero-based local index, independent of the eventual packed channel.</param>
    /// <returns>The source multiplier and replacement constant represented by the layer algebra.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The local component is outside this property's width.</exception>
    internal SceneTextureLayerComponentProjection GetComponent(int component)
    {
        if ((uint)component >= (uint)Width)
        {
            throw new ArgumentOutOfRangeException(nameof(component));
        }

        return Projection.GetComponent(FirstChannel + component);
    }
}
