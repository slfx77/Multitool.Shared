// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Preserves the observed legacy 52-byte WORLD declaration without validating game-specific counts or flags.</summary>
/// <param name="LeadingWord">The uninterpreted first word.</param>
/// <param name="InverseOrigin">The three stored inverse-origin components.</param>
/// <param name="SurfaceProperties">The three stored surface-property components, in source order.</param>
/// <param name="TriangleCount">The signed declared triangle count.</param>
/// <param name="VertexCount">The signed declared vertex count.</param>
/// <param name="PlaneSectorCount">The signed declared plane-sector count.</param>
/// <param name="AtomicSectorCount">The signed declared atomic-sector count.</param>
/// <param name="CollisionSectorSize">The stored collision-sector size word.</param>
/// <param name="FormatFlags">The original format bits; interpretation belongs to the caller.</param>
public readonly record struct RenderWareWorldHeader(
    uint LeadingWord,
    Vector3 InverseOrigin,
    Vector3 SurfaceProperties,
    int TriangleCount,
    int VertexCount,
    int PlaneSectorCount,
    int AtomicSectorCount,
    int CollisionSectorSize,
    uint FormatFlags);
