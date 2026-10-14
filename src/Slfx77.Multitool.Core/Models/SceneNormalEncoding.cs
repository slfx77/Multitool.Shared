// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How a layer input's sampled or constant value encodes a tangent-space normal.</summary>
/// <remarks>
///     The encoding belongs to each input, because one material may read a signed BC5 normal texture beside an
///     unsigned replacement constant (Starfield stores its flat-normal replacement as 0.502). The layer's normal scale
///     multiplies the decoded X and Y; for the XY encodings Z is reconstructed from the scaled X and Y.
/// </remarks>
public enum SceneNormalEncoding
{
    /// <summary>Three unsigned components: n = 2s - 1, X and Y scaled, Z kept as decoded (the glTF convention).</summary>
    UnsignedXyz = 0,

    /// <summary>
    ///     Two unsigned components: xy = 2s.xy - 1, scaled, then z = sqrt(1 - clamp(x^2 + y^2, 0, 1)).
    /// </summary>
    UnsignedXyReconstructZ = 1,

    /// <summary>
    ///     Two signed components read as stored, as from an SNORM view: xy scaled, then
    ///     z = sqrt(1 - clamp(x^2 + y^2, 0, 1)).
    /// </summary>
    SignedXyReconstructZ = 2
}
