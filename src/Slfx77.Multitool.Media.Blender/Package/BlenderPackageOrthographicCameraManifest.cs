// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The exact signed source orthographic lens.</summary>
/// <param name="XMagnitude">Horizontal half extent in source units.</param>
/// <param name="YMagnitude">Vertical half extent in source units.</param>
/// <param name="NearPlane">Near distance in source units.</param>
/// <param name="FarPlane">Far distance in source units.</param>
/// <param name="Extras">Exact object-shaped lens metadata.</param>
public sealed record BlenderPackageOrthographicCameraManifest(
    double XMagnitude,
    double YMagnitude,
    double NearPlane,
    double FarPlane,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
