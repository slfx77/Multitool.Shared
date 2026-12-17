// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     One typed source attribute stream copied verbatim, with the declarations a reader needs to interpret its
///     bytes.
/// </summary>
/// <param name="Name">The exact source attribute name.</param>
/// <param name="Semantic">The exact reader-declared semantic, never inferred from the name.</param>
/// <param name="Domain">
///     The <c>SceneAttributeDomain</c> member name: <c>Vertex</c>, <c>Point</c>, <c>Face</c> or
///     <c>FaceCorner</c>.
/// </param>
/// <param name="ComponentType">The <c>SceneAttributeComponentType</c> member name of every scalar.</param>
/// <param name="Components">Scalars per tuple, one through sixteen.</param>
/// <param name="Count">The number of tuples.</param>
/// <param name="ByteStride">The complete tuple size including any retained trailing padding.</param>
/// <param name="Normalized">Whether integer components carry normalized interpretation; the bits are unchanged.</param>
/// <param name="ColorSpace">The <c>SceneColorSpace</c> member name declared for the values.</param>
/// <param name="ColorSpaceProvenance">The <c>SceneValueProvenance</c> member name supporting that declaration.</param>
/// <param name="ColorSpaceEvidence">The reader's exact evidence for the color space, or null.</param>
/// <param name="Stream">The archive entry carrying the exact bytes.</param>
public sealed record BlenderPackageAttributeManifest(
    string Name,
    string Semantic,
    string Domain,
    string ComponentType,
    int Components,
    int Count,
    int ByteStride,
    bool Normalized,
    string ColorSpace,
    string ColorSpaceProvenance,
    string? ColorSpaceEvidence,
    BlenderPackageStreamManifest Stream);
