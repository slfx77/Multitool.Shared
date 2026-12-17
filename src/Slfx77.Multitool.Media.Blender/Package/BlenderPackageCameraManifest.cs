// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One authored camera, with an optional explicitly qualified native projection recipe.</summary>
/// <param name="Name">The source label, which is not an identity.</param>
/// <param name="Perspective">The complete perspective declaration, or null.</param>
/// <param name="Orthographic">The complete orthographic declaration, or null.</param>
/// <param name="Native">The admitted native carrier, or null when the lens remains declaration-only.</param>
/// <param name="Extras">Camera metadata independent of lens metadata.</param>
public sealed record BlenderPackageCameraManifest(
    string Name,
    BlenderPackagePerspectiveCameraManifest? Perspective,
    BlenderPackageOrthographicCameraManifest? Orthographic,
    BlenderPackageNativeCameraManifest? Native,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
