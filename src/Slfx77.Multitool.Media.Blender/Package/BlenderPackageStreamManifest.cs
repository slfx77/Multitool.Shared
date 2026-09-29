// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Describes one little-endian binary entry of the package so a reader can map it without guessing its shape.</summary>
/// <param name="Path">The archive entry path, such as <c>streams/mesh_0000_prim_0000.position.bin</c>.</param>
/// <param name="ComponentType">
///     The <c>SceneAttributeComponentType</c> member name of every scalar (<c>Float32</c>,
///     <c>Int32</c>, …).
/// </param>
/// <param name="Components">Scalars per tuple: 3 for positions, 2 for UVs, 4 for colors and tangents, 1 for indices.</param>
/// <param name="Count">The number of tuples.</param>
/// <param name="ByteStride">
///     The byte distance between tuple starts; equal to the packed tuple size unless an attribute
///     stream declares padding.
/// </param>
/// <param name="ByteLength">
///     The exact entry length, equal to <paramref name="Count" /> times
///     <paramref name="ByteStride" />.
/// </param>
public sealed record BlenderPackageStreamManifest(
    string Path,
    string ComponentType,
    int Components,
    int Count,
    int ByteStride,
    long ByteLength);
