// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One document image: which payload the package stores, where, and every declaration the script loads it with.</summary>
/// <param name="Name">The image label, stored as <c>mt_name</c>; it is not a deduplication key.</param>
/// <param name="Packing">The <see cref="BlenderPackageImagePacking" /> member name admission selected.</param>
/// <param name="Path">
///     The archive entry <c>images/&lt;sha256&gt;.&lt;ext&gt;</c> holding the bytes, or null for a missing
///     image.
/// </param>
/// <param name="Sha256">The lowercase SHA-256 of the stored bytes, or null for a missing image.</param>
/// <param name="ByteLength">The stored byte count, or null for a missing image.</param>
/// <param name="Container">The stored payload's container label, or null for a missing image.</param>
/// <param name="Missing">The reader's reason for absent content, present only for a missing image.</param>
/// <param name="ColorSpace">
///     <c>sRGB</c> or <c>Non-Color</c> derived from the roles binding this image, <c>Mixed</c> when
///     both bind it, or null when unbound.
/// </param>
/// <param name="OriginalContainer">The original source container identity, or null for a legacy PNG image.</param>
/// <param name="Descriptor">The original format, channel and mip declarations, or null for a legacy PNG image.</param>
/// <param name="PayloadDescriptor">
///     The stored payload's own descriptor when it differs from the original's (standard or
///     derived payloads), or null.
/// </param>
/// <param name="Origin">The <c>SceneImageOrigin</c> member name, or null for a legacy PNG image.</param>
/// <param name="Location">The original asset/byte provenance, or null.</param>
/// <param name="StandardPayloadNote">
///     The reader's re-containerization description when the standard payload is stored, or
///     null.
/// </param>
/// <param name="StandardPayloadEvidence">
///     The reader's lossless-admission evidence when the standard payload is stored, or
///     null.
/// </param>
/// <param name="Derivation">The production provenance when the image carries one, or null.</param>
/// <param name="DisplayTransforms">Ordered display interpretations retained as evidence.</param>
/// <param name="LegacyMipLevelCount">The number of authored lower PNG levels on a legacy image; not packaged.</param>
/// <param name="Extras">The image's object-shaped extras JSON verbatim, or null.</param>
public sealed record BlenderPackageImageManifest(
    string Name,
    string Packing,
    string? Path,
    string? Sha256,
    long? ByteLength,
    string? Container,
    string? Missing,
    string? ColorSpace,
    string? OriginalContainer,
    BlenderPackageTextureDescriptorManifest? Descriptor,
    BlenderPackageTextureDescriptorManifest? PayloadDescriptor,
    string? Origin,
    BlenderPackageSourceLocationManifest? Location,
    string? StandardPayloadNote,
    string? StandardPayloadEvidence,
    BlenderPackageImageDerivationManifest? Derivation,
    IReadOnlyList<BlenderPackageDisplayTransformManifest> DisplayTransforms,
    int LegacyMipLevelCount,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras);
