// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How a layer tint combines with the layer's base color; alpha is never changed by a tint.</summary>
public enum SceneMaterialLayerTintOperation
{
    /// <summary>rgb = s.rgb * t.rgb; the tint's alpha is ignored.</summary>
    Multiply = 0,

    /// <summary>rgb = s.rgb + (t.rgb - s.rgb) * t.a.</summary>
    Lerp = 1
}
