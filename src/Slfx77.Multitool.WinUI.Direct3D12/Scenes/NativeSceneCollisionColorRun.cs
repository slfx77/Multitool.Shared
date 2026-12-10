// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The display color for a contiguous run of collision line pairs.</summary>
/// <param name="VertexCount">The positive, even number of vertices in this run.</param>
/// <param name="Color">Linear RGB with each component in the range zero to one.</param>
public readonly record struct NativeSceneCollisionColorRun(int VertexCount, Vector3 Color);
