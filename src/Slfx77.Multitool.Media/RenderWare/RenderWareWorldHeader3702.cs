// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>The raw 64-byte WORLD header observed with library identifier 0x1C020065.</summary>
/// <param name="RootIsWorldSector">The signed root-kind declaration, retained without converting it to a Boolean.</param>
/// <param name="InverseOrigin">The three authored inverse-origin components.</param>
/// <param name="TriangleCount">The signed declared triangle count.</param>
/// <param name="VertexCount">The signed declared vertex count.</param>
/// <param name="PlaneSectorCount">The signed declared plane-sector count.</param>
/// <param name="WorldSectorCount">The signed declared atomic world-sector count.</param>
/// <param name="CollisionSectorSize">The signed collision-sector size word.</param>
/// <param name="Flags">The complete unmodified flags word.</param>
/// <param name="BoundsSup">The first stored bounds vector, identified as the upper corner by the observed layout.</param>
/// <param name="BoundsInf">The second stored bounds vector, identified as the lower corner by the observed layout.</param>
/// <remarks>
///     This declaration describes the observed RenderWare 3.7.0.2, build 0x65 layout, not every revision
///     or build of RenderWare 3.7. Counts, flags, root-kind values and bounds require caller admission.
///     Unlike the legacy 52-byte declaration, this layout has no surface-properties vector.
/// </remarks>
public readonly record struct RenderWareWorldHeader3702(
    int RootIsWorldSector,
    Vector3 InverseOrigin,
    int TriangleCount,
    int VertexCount,
    int PlaneSectorCount,
    int WorldSectorCount,
    int CollisionSectorSize,
    uint Flags,
    Vector3 BoundsSup,
    Vector3 BoundsInf);
