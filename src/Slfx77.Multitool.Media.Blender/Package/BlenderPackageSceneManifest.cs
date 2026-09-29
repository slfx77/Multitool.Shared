// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One document scene: its label and the exact topological root nodes the script links under <c>mt_root</c>.</summary>
/// <param name="Name">The scene label.</param>
/// <param name="RootNodes">Exact root node indices in source order.</param>
/// <param name="Extras">The scene's object-shaped extras JSON verbatim, or null.</param>
public sealed record BlenderPackageSceneManifest(
    string Name,
    IReadOnlyList<int> RootNodes,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
