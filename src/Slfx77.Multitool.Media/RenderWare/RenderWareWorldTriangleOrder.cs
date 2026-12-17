// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>The caller-selected field order of each non-native WORLD triangle record.</summary>
public enum RenderWareWorldTriangleOrder
{
    /// <summary>Legacy NMT WORLD storage: material, vertex zero, vertex one, vertex two.</summary>
    MaterialFirst,

    /// <summary>Observed 3.7.0.2 WORLD storage: vertex zero, vertex one, vertex two, material.</summary>
    MaterialLast
}
