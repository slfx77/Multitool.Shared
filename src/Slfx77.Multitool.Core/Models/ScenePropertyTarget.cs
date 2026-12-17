// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies one animated property by its kind, document index and optional texture-layer occurrence.</summary>
public readonly record struct ScenePropertyTarget
{
    /// <summary>Retains an exact target identity for validation against its containing document.</summary>
    /// <param name="kind">The property kind, which determines whether the index addresses a material or node.</param>
    /// <param name="index">The material index, or the node index for node visibility.</param>
    /// <param name="layerIndex">The ordinal in the material source's Layers collection, or minus one for a non-layer property.</param>
    /// <remarks>Document validation checks enum values, index ranges and the existence of the requested texture binding.</remarks>
    public ScenePropertyTarget(ScenePropertyKind kind, int index, int layerIndex = -1)
    {
        Kind = kind;
        Index = index;
        LayerIndex = layerIndex;
    }

    /// <summary>The exact property kind; it also determines the required curve width.</summary>
    public ScenePropertyKind Kind { get; }

    /// <summary>The document material index, or node index for node visibility.</summary>
    public int Index { get; }

    /// <summary>The texture-layer occurrence ordinal, or minus one for material and node properties.</summary>
    public int LayerIndex { get; }
}
