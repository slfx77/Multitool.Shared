// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One reusable mesh definition; nodes referencing the same index share the script's datablocks.</summary>
/// <param name="Name">The mesh label, stored as <c>mt_name</c>.</param>
/// <param name="MorphWeights">Authored mesh-wide rest weights, one per target, or null for the implicit zero vector.</param>
/// <param name="Primitives">Ordered draw primitives, one mesh datablock each.</param>
/// <param name="Extras">The mesh's object-shaped extras JSON verbatim, or null.</param>
public sealed record BlenderPackageMeshManifest(
    string Name,
    IReadOnlyList<float>? MorphWeights,
    IReadOnlyList<BlenderPackagePrimitiveManifest> Primitives,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
