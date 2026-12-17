// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Exact count-only admission for the bounded transport; successful measurement is not saved-file qualification.</summary>
/// <param name="SemanticPackageVersion">The unchanged construction/evaluation schema inside the transport.</param>
/// <param name="SemanticManifestBytes">Exact complete semantic JSON size before pagination.</param>
/// <param name="ManifestBytes">Exact bounded transport wrapper size.</param>
/// <param name="SourceSnapshotBytes">
///     Physical source snapshot entries, including the v2 index and unique fragments when
///     used.
/// </param>
/// <param name="PackedStreamBytes">Sum of the unchanged ordered geometry/animation stream payloads.</param>
/// <param name="ImageBytes">Sum of distinct original package image entry lengths.</param>
/// <param name="RangeTableBytes">Exact logical-stream range-table JSON size.</param>
/// <param name="MetadataPageBytes">Exact metadata page lengths in physical write order.</param>
/// <param name="LogicalStreamCount">Number of original geometry/animation stream identities.</param>
/// <param name="PhysicalMemberCount">Number of physical carrier members, including pages and packed bytes.</param>
/// <param name="PersistentChunkCount">Number of retained 64 KiB chunks.</param>
/// <param name="SourceCarrierIndexBoundBytes">Unchanged conservative C# index bound, including chunk names.</param>
/// <param name="TotalOriginalBytes">Exact aggregate bytes charged to the unchanged 128 MiB allowance.</param>
public sealed record BlenderPackageTransportMeasurement(
    int SemanticPackageVersion,
    long SemanticManifestBytes,
    long ManifestBytes,
    long SourceSnapshotBytes,
    long PackedStreamBytes,
    long ImageBytes,
    long RangeTableBytes,
    IReadOnlyList<long> MetadataPageBytes,
    int LogicalStreamCount,
    int PhysicalMemberCount,
    long PersistentChunkCount,
    long SourceCarrierIndexBoundBytes,
    long TotalOriginalBytes)
{
    /// <summary>Exact reconstructed schema-v1 source bytes, independently bounded by the original 128 MiB source limit.</summary>
    public long SourceSnapshotLogicalBytes { get; init; } = SourceSnapshotBytes;

    /// <summary>The actual emitted source snapshot schema: ordinary1 or identity-factored2.</summary>
    public int SourceSnapshotSchemaVersion { get; init; } = 1;
}
