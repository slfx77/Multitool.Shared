// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One native-state row carried verbatim into <c>mt_native</c>; the script stores it and never dispatches on its
///     kind.
/// </summary>
/// <param name="Target">The exact element the row describes.</param>
/// <param name="Kind">The application-namespaced native kind, such as <c>bmt.nif.block</c>.</param>
/// <param name="Version">The payload's declared schema revision.</param>
/// <param name="Payload">The object-shaped payload JSON verbatim, preserving member order and escaping.</param>
/// <param name="SourceLocation">The original source/block/byte provenance, or null.</param>
/// <param name="HasRawContent">Whether the document retained the full raw block; the block itself is not packaged.</param>
/// <param name="RawByteLength">The retained raw block length, zero when absent or explicitly empty.</param>
public sealed record BlenderPackageNativeStateManifest(
    BlenderPackageTargetManifest Target,
    string Kind,
    int Version,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string Payload,
    BlenderPackageSourceLocationManifest? SourceLocation,
    bool HasRawContent,
    int RawByteLength);
