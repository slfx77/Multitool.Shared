// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Identifies a stored-texel color transformation selected by blend-material admission.</summary>
internal enum ModelGltfBlendPixelRecipe
{
    /// <summary>Squares each linear RGB source channel, independently of source alpha.</summary>
    SourceColorSquared,

    /// <summary>Multiplies each linear RGB channel by the source's unconverted alpha fraction.</summary>
    SourceColorTimesAlpha,

    /// <summary>Stores one minus source alpha times the independently supplied alpha factor in every RGB channel.</summary>
    OneMinusAlpha
}
