// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A triangle's authored vertex and material indices, without reference validation.</summary>
/// <param name="V0">The first vertex index.</param>
/// <param name="V1">The second vertex index.</param>
/// <param name="V2">The third vertex index.</param>
/// <param name="MaterialIndex">The unmodified unsigned material index.</param>
public readonly record struct RenderWareTriangle(ushort V0, ushort V1, ushort V2, ushort MaterialIndex);
