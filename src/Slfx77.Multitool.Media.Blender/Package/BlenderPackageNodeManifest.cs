// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One document node as the script creates it: an object with real parenting, an exact local matrix and its
///     source metadata.
/// </summary>
/// <param name="Name">The node label; repeated names are allowed and go into <c>mt_name</c>.</param>
/// <param name="Parent">The parent node index derived from the document's child lists, or null for a topological root.</param>
/// <param name="Children">Exact child node indices in source order.</param>
/// <param name="LocalMatrix">
///     Sixteen row-major values of the executed row-vector local matrix (v' = v × M; translation in
///     elements 12–14). An explicit rigid binding uses its selected inverse bind; the original identity-local
///     declaration and binding remain in the source snapshot.
/// </param>
/// <param name="Trs">
///     The authored translation, rotation and scale, or null for a matrix-only node. For a linear-slot node that a
///     component, Euler or basis channel targets, these are the writer's reported components
///     (<c>SceneLinearRestFidelity.WrittenComponents</c>: the stored translation and scale with the slot's polar
///     rotation), while <c>LocalMatrix</c> keeps the exact stored composite and the source snapshot keeps
///     the exact slot.
/// </param>
/// <param name="Mesh">The reusable mesh index, or null for a node without geometry.</param>
/// <param name="Skin">The skin palette index bound to this instance, or null.</param>
/// <param name="Role">The <c>SceneNodeRole</c> member name, or null for an ordinary node.</param>
/// <param name="MorphWeights">Instance rest weights overriding the mesh defaults, or null to inherit them.</param>
/// <param name="Billboard">The exact source billboard state, or null.</param>
/// <param name="Presentation">Sky, legacy billboard and flipbook rules, or null.</param>
/// <param name="Extras">The node's object-shaped extras JSON verbatim, or null.</param>
public sealed record BlenderPackageNodeManifest(
    string Name,
    int? Parent,
    IReadOnlyList<int> Children,
    IReadOnlyList<float> LocalMatrix,
    BlenderPackageTrsManifest? Trs,
    int? Mesh,
    int? Skin,
    string? Role,
    IReadOnlyList<float>? MorphWeights,
    BlenderPackageBillboardManifest? Billboard,
    BlenderPackagePresentationManifest? Presentation,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras)
{
    /// <summary>Authored local rest visibility; omitted means visible in every older package revision.</summary>
    public bool? Visible { get; init; }

    /// <summary>The exact authored camera-table index, independent of mesh and skin attachments.</summary>
    public int? Camera { get; init; }

    /// <summary>
    ///     Original nonstandard source parent arithmetic, retained as provenance independently of bounded destination
    ///     evaluation.
    /// </summary>
    public string? WorldComposition { get; init; }

    /// <summary>Original raw rest-frame bits, component dispatch and precision, separate from the executed local matrix.</summary>
    [JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    public string? Granny2Transform { get; init; }

    /// <summary>Original rigid palette association, retained separately from its bounded direct-matrix lowering.</summary>
    /// <remarks>
    ///     This additive metadata does not select another execution path. Its node remains unskinned and
    ///     uses the existing direct-matrix layout, with the selected inverse bind or joint-local identity as its local.
    /// </remarks>
    public SceneRigidSkinBinding? RigidSkinBinding { get; init; }

    /// <summary>Version thirteen's explicit identity-component and complete parent-inverse layout; null keeps authored TRS.</summary>
    public bool? DirectMatrix { get; init; }
}
