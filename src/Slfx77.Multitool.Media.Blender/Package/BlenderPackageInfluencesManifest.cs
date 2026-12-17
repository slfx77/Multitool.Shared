// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Vertex-major skin influences with any number of slots per vertex, written without pruning or renormalization.</summary>
/// <param name="InfluencesPerVertex">The positive number of ordered slots per vertex.</param>
/// <param name="Joints">
///     The <c>Int32</c> stream of joint-palette indices, <paramref name="InfluencesPerVertex" /> per
///     vertex.
/// </param>
/// <param name="Weights">The <c>Float32</c> stream of exact authored weights parallel to <paramref name="Joints" />.</param>
public sealed record BlenderPackageInfluencesManifest(
    int InfluencesPerVertex,
    BlenderPackageStreamManifest Joints,
    BlenderPackageStreamManifest Weights);
