// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Default native local pose channels used before playback and when a clip does not drive a property.</summary>
/// <param name="Location">Three local translation components.</param>
/// <param name="RotationQuaternion">Four quaternion components in Blender WXYZ order; amplitude is retained.</param>
/// <param name="Scale">Three signed local scale components.</param>
public sealed record BlenderPackageDirectPoseManifest(IReadOnlyList<float> Location,
    IReadOnlyList<float> RotationQuaternion, IReadOnlyList<float> Scale);
