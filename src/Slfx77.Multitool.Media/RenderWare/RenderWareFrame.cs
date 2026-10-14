// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A decoded RenderWare frame record with its authored transform, parent and flags.</summary>
/// <param name="Transform">The three stored basis rows and translation row, with final column 0, 0, 0, 1.</param>
/// <param name="ParentIndex">The unchanged signed parent reference.</param>
/// <param name="Flags">The complete unmodified unsigned flags word.</param>
/// <remarks>Finite-value checks, parent admission and hierarchy cycle checks belong to the caller.</remarks>
public readonly record struct RenderWareFrame(Matrix4x4 Transform, int ParentIndex, uint Flags);
