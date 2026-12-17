// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>An authored anisotropy request retained without claiming Blender image-node support.</summary>
/// <param name="Maximum">The positive authored cap, or null when the request supplies no numerical cap.</param>
public sealed record BlenderPackageAnisotropyManifest(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    int? Maximum);
