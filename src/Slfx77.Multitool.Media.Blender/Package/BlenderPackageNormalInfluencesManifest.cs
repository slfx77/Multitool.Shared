// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Original ordered normal-deformation slots, independent of the position vertex groups.</summary>
/// <param name="InfluencesPerVertex">One through four original slots per primitive vertex.</param>
/// <param name="Joints">Original Int32 palette indices, including duplicate and zero-weight slots.</param>
/// <param name="Weights">Original Float32 weights; no welding, merging or normalization is applied.</param>
/// <param name="Granny2FourWeightBytes">Optional original UInt8 rows declaring the qualified four-weight source policy.</param>
/// <remarks>
///     The native graph uses its own forward Float32 execution. These streams preserve source inputs;
///     they do not certify equivalence to a source engine or the destination's complete animation.
/// </remarks>
public sealed record BlenderPackageNormalInfluencesManifest(
    int InfluencesPerVertex,
    BlenderPackageStreamManifest Joints,
    BlenderPackageStreamManifest Weights,
    BlenderPackageStreamManifest? Granny2FourWeightBytes = null);
