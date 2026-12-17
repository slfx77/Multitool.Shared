// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Describes the exact scalar factor multiplying one sampled texture channel.</summary>
/// <param name="UsesSource">True for modulation by the original material factor; false for replacement.</param>
/// <param name="Multiplier">The exact binary64 product of the layer's retained Float32 constant and result scale.</param>
/// <remarks>
///     The projected factor is SourceMultiplier times the source factor plus Constant.
///     This algebra does not perform output rounding, admit factor ranges or establish rendering fidelity.
/// </remarks>
public readonly record struct SceneTextureLayerComponentProjection(bool UsesSource, double Multiplier)
{
    /// <summary>The coefficient of the animated source factor, or zero when the layer replaces it.</summary>
    public double SourceMultiplier => UsesSource ? Multiplier : 0;

    /// <summary>The independent replacement factor, or zero when the layer modulates its source.</summary>
    public double Constant => UsesSource ? 0 : Multiplier;
}
