// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Identifies one real custom GLB accessor and its exact retained source declaration without carrying payload
///     bytes.
/// </summary>
/// <param name="Attribute">The canonical generated custom accessor semantic.</param>
/// <param name="Ordinal">The original source identity, independent of output order and remaining stream count.</param>
/// <param name="Name">The original source name, including duplicate labels.</param>
/// <param name="Semantic">The uninterpreted original semantic.</param>
/// <param name="ComponentType">The exact source scalar encoding.</param>
/// <param name="Components">The source scalar/vector component count.</param>
/// <param name="Count">The complete source vertex count.</param>
/// <param name="Normalized">The declared integer normalization, without conversion.</param>
/// <param name="SourceByteStride">The original tuple extent, including original padding.</param>
/// <param name="ByteStride">The four-byte-aligned GLB vertex stride.</param>
/// <param name="ColorSpace">The uninterpreted source color-space declaration.</param>
/// <param name="ColorSpaceProvenance">The source evidence category.</param>
/// <param name="ColorSpaceEvidence">The exact optional source evidence.</param>
internal sealed record SceneGltfVertexAttributeDescriptor(
    string Attribute,
    int Ordinal,
    string Name,
    string Semantic,
    SceneAttributeComponentType ComponentType,
    int Components,
    int Count,
    bool Normalized,
    int SourceByteStride,
    int ByteStride,
    SceneColorSpace ColorSpace,
    SceneValueProvenance ColorSpaceProvenance,
    string? ColorSpaceEvidence);
