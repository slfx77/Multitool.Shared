// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One joint palette with its exact bind interpretation; the script builds an armature and vertex groups from it.</summary>
/// <param name="Name">The skin label.</param>
/// <param name="Joints">Exact scene node indices in the order addressed by vertex influences.</param>
/// <param name="InverseBinds">
///     One sixteen-value row-vector matrix per joint (v' = v × M; translation in elements 12–14),
///     or empty for a joint-local identity skin that stores none.
/// </param>
/// <param name="BindMode">The <c>SceneSkinBindMode</c> member name: <c>InverseBind</c> or <c>JointLocalIdentity</c>.</param>
/// <param name="SkeletonRoot">The authored armature root node index, or null.</param>
/// <param name="Extras">The skin's object-shaped extras JSON verbatim, or null.</param>
/// <param name="BindProjection">
///     Optional owned near-rigid rest projection and positional budget; original inverse binds
///     remain unchanged.
/// </param>
public sealed record BlenderPackageSkinManifest(
    string Name,
    IReadOnlyList<int> Joints,
    IReadOnlyList<IReadOnlyList<float>> InverseBinds,
    string BindMode,
    int? SkeletonRoot,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras,
    BlendBindProjection? BindProjection = null);
