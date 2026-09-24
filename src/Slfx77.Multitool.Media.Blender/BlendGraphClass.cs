// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Blender;

/// <summary>How the emission plus transparent graph relates to a declared blend state.</summary>
internal enum BlendGraphClass
{
    /// <summary>The normalized-domain polynomial bound proves the graph reproduces the declared equations.</summary>
    Exact,

    /// <summary>The graph's established error bound is within the color bound.</summary>
    Approximated,

    /// <summary>The graph's conservative error bound exceeds the color bound.</summary>
    OutOfBound,

    /// <summary>A Min or Max operation, or a destination factor reading destination color, is not affine in the destination.</summary>
    NonAffine,

    /// <summary>A factor reads destination alpha, which the graph cannot evaluate at plan time.</summary>
    DestinationAlpha
}
