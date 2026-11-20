// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One draw primitive and every stream the script needs to build its mesh datablock without decoding or welding.</summary>
/// <param name="Name">The source primitive label.</param>
/// <param name="Material">The material index, or null for no material.</param>
/// <param name="Purpose">The <c>ScenePrimitivePurpose</c> member name.</param>
/// <param name="NormalMode">The <c>SceneNormalMode</c> member name: <c>Vertex</c> or <c>Flat</c>.</param>
/// <param name="NormalProvenance">The source of the normal directions, or null when undeclared.</param>
/// <param name="VertexCount">The number of vertices; every per-vertex stream has this many tuples.</param>
/// <param name="IndexCount">The number of triangle indices, a multiple of three.</param>
/// <param name="TriangleCount">The number of reader-supplied triangles.</param>
/// <param name="ColorEncoding">
///     The <c>SceneColorEncoding</c> member name for the color stream: the source's request for
///     legacy vertex colors, or the storage chosen for a primary color attribute (eight-bit bytes, else float).
/// </param>
/// <param name="ColorSpace">
///     The declared color space of the primary color attribute; <c>Unknown</c> for legacy vertex
///     colors, whose shared vertex contract carries none.
/// </param>
/// <param name="ColorSpaceProvenance">The <c>SceneValueProvenance</c> member name for <paramref name="ColorSpace" />.</param>
/// <param name="PrimaryColorAttribute">
///     The index in <paramref name="Attributes" /> of the primary color attribute, or null
///     when the color stream holds the legacy vertex colors.
/// </param>
/// <param name="Position">Source-space positions, omitted when the worker reads the source vertices.</param>
/// <param name="Normal">Authored normals, omitted when the worker reads the source vertices.</param>
/// <param name="Color">
///     Primary color attribute projected into vertex order, or the original vertex colors.
///     Omitted for original colors when the worker reads the source vertices.
/// </param>
/// <param name="Uv">
///     Texture-coordinate streams in set order. Starts with UV1 when the worker reads UV0 from the source vertices.
/// </param>
/// <param name="Tangent">The <c>Float32</c> ×4 authored tangent stream (xyz plus handedness), or null.</param>
/// <param name="Indices">Triangle indices, omitted when the worker reads the source topology.</param>
/// <param name="Faces">Authored polygon topology when present and written as separate streams.</param>
/// <param name="Points">Authored point identities when present and written as a separate stream.</param>
/// <param name="Influences">Skin influences, or null for rigid geometry.</param>
/// <param name="Morphs">Morph targets in the mesh-wide target order.</param>
/// <param name="Attributes">Typed source attribute streams in original order.</param>
/// <param name="Extras">The primitive's object-shaped extras JSON verbatim, or null.</param>
public sealed record BlenderPackagePrimitiveManifest(
    string Name,
    int? Material,
    string Purpose,
    string NormalMode,
    BlenderPackageNormalProvenanceManifest? NormalProvenance,
    int VertexCount,
    int IndexCount,
    int TriangleCount,
    string ColorEncoding,
    string ColorSpace,
    string ColorSpaceProvenance,
    int? PrimaryColorAttribute,
    BlenderPackageStreamManifest? Position,
    BlenderPackageStreamManifest? Normal,
    BlenderPackageStreamManifest? Color,
    IReadOnlyList<BlenderPackageStreamManifest> Uv,
    BlenderPackageStreamManifest? Tangent,
    BlenderPackageStreamManifest? Indices,
    BlenderPackageFacesManifest? Faces,
    BlenderPackagePointsManifest? Points,
    BlenderPackageInfluencesManifest? Influences,
    IReadOnlyList<BlenderPackageMorphManifest> Morphs,
    IReadOnlyList<BlenderPackageAttributeManifest> Attributes,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras)
{
    /// <summary>Original normal slots for the saved native graph; null retains the preceding package behavior.</summary>
    public BlenderPackageNormalInfluencesManifest? NormalInfluences { get; init; }
}
