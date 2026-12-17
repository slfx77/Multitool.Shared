// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Declares the optional channels before the morph data in a generic DFF geometry STRUCT.</summary>
/// <param name="HasSurfaceProperties">Whether three surface-property floats follow the sixteen-byte header.</param>
/// <param name="HasColors">Whether each vertex has four RGBA bytes before the UV arrays.</param>
/// <param name="UvSetCount">The nonnegative number of complete, source-ordered UV arrays.</param>
/// <remarks>
///     Callers select this layout from their supported format evidence. It does not interpret header
///     flags or library versions. Empty vertex arrays permit any nonnegative UV set count.
/// </remarks>
public readonly record struct RenderWareGeometryPrefixLayout(bool HasSurfaceProperties, bool HasColors, int UvSetCount);
