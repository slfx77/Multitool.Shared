// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Distinguishes qualified local conversions from sampled candidates requiring complete world-space comparison.</summary>
internal enum ModelGltfAnimatedAffineOrigin
{
    /// <summary>An analytic Granny 1 local conversion with retained source error evidence.</summary>
    Granny1Certified,

    /// <summary>One authored ordinary matrix with exact constant source playback.</summary>
    SingletonMatrix,

    /// <summary>Native Granny 2 samples; no source-to-chord error or complete source-domain certificate is implied.</summary>
    Granny2Candidate
}
