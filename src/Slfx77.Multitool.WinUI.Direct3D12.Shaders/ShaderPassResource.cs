// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Declares one independently tracked subresource and its state at both ends of a pass sequence.</summary>
/// <param name="ResourceIndex">Zero-based borrowed resource binding; indices must be contiguous.</param>
/// <param name="Subresource">Exact native mip/array/plane index; all-subresources sentinels are not supported.</param>
/// <param name="RestingState">Actual state before recording and after successful completion of the sequence.</param>
public readonly record struct ShaderPassResource(int ResourceIndex, uint Subresource, ResourceStates RestingState);
