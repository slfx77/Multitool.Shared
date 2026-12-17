// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>The raw sphere and signed channel-presence words of one DFF geometry morph target.</summary>
/// <param name="BoundingSphere">The four stored sphere floats in source order, without finite-value or radius admission.</param>
/// <param name="PositionsPresence">The unchanged signed positions-presence word; any nonzero value selects positions.</param>
/// <param name="NormalsPresence">The unchanged signed normals-presence word; any nonzero value selects normals.</param>
/// <remarks>This value retains no borrowed storage and does not infer global geometry flags or target-count policy.</remarks>
public readonly record struct RenderWareGeometryMorphHeader(
    Vector4 BoundingSphere,
    int PositionsPresence,
    int NormalsPresence);
