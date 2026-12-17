// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The exact source perspective lens, including viewport-dependent aspect and unbounded far plane.</summary>
/// <param name="VerticalFieldOfViewRadians">Full vertical field of view in radians.</param>
/// <param name="NearPlane">Near distance in source units.</param>
/// <param name="FarPlane">Far distance in source units, or null for infinity.</param>
/// <param name="AspectRatio">Width/height, or null to use the viewport.</param>
/// <param name="Extras">Exact object-shaped lens metadata.</param>
public sealed record BlenderPackagePerspectiveCameraManifest(
    double VerticalFieldOfViewRadians,
    double NearPlane,
    double? FarPlane,
    double? AspectRatio,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
