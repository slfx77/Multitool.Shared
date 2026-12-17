// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Declares inspectable static source objects, separately from the direct armature's deformation graph.</summary>
/// <param name="Version">Version one retains every nonjoint source node with its original local parent relation.</param>
/// <param name="Nodes">
///     Complete nonjoint node rows in source index order, except the folded split nodes; bone nodes remain actual bones.
/// </param>
public sealed record BlenderPackageDirectHierarchyManifest(int Version, IReadOnlyList<BlenderPackageDirectNodeManifest> Nodes)
{
    /// <summary>
    ///     The identity split nodes folded between Granny 1 joints, in ascending source order; they have no row and no
    ///     object, because the child bone's parenting operand carries their identity local. Omitted when none fold.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Folded { get; init; }
}
