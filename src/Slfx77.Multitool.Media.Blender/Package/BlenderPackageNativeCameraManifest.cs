// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Explicit native camera parameters, separate from the exact retained source declaration.</summary>
/// <param name="Type">PERSP or ORTHO.</param>
/// <param name="LensMillimeters">Perspective focal length with a 24 mm vertical sensor, or null.</param>
/// <param name="OrthographicScale">Full vertical extent in output meters, or null.</param>
/// <param name="NearPlane">Native near clip in output meters.</param>
/// <param name="FarPlane">Native finite far clip in output meters.</param>
/// <param name="AspectRatio">Required render width/height, or null to retain viewport-dependent aspect.</param>
public sealed record BlenderPackageNativeCameraManifest(
    string Type,
    double? LensMillimeters,
    double? OrthographicScale,
    double NearPlane,
    double FarPlane,
    double? AspectRatio);
