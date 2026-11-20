// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The complete plan of one package: the manifest and every entry in the fixed order the writer emits them.</summary>
/// <param name="Manifest">The manifest to serialize as the first entry.</param>
/// <param name="Streams">Primitive streams in document order.</param>
/// <param name="Images">Image entries ordered by path, so by SHA-256, each stored once.</param>
/// <param name="PrimitiveCount">The number of primitives, for progress totals.</param>
internal sealed record BlenderPackageLayout(
    BlenderPackageManifest Manifest,
    IReadOnlyList<BlenderPackageEntry> Streams,
    IReadOnlyList<BlenderPackageEntry> Images,
    int PrimitiveCount)
{
    /// <summary>Primitives completed by writing the source snapshot alone, without a separate target stream.</summary>
    internal int SnapshotPrimitiveCount { get; } = Manifest.ReadDocumentGeometry is true
        ? PrimitiveCount - Streams.Count(static entry => entry.EndsPrimitive)
        : 0;
}
