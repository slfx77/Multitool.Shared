// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Declares the optional arrays in the observed 44-byte-header WORLD sector layout.</summary>
/// <param name="HasPackedNormals">Whether each vertex has three signed normal bytes and a fourth raw byte.</param>
/// <param name="HasColors">Whether each vertex has four RGBA bytes.</param>
/// <param name="UvSetCount">The nonnegative number of complete, source-ordered UV arrays.</param>
/// <param name="TriangleOrder">The explicit triangle field order; the default retains legacy material-first storage.</param>
/// <remarks>
///     Callers select this layout from their supported format evidence. It does not interpret game flags
///     or library versions. The reader validates the UV count against the available payload bytes.
/// </remarks>
public readonly record struct RenderWareWorldSectorLayout(
    bool HasPackedNormals,
    bool HasColors,
    int UvSetCount,
    RenderWareWorldTriangleOrder TriangleOrder = RenderWareWorldTriangleOrder.MaterialFirst);
