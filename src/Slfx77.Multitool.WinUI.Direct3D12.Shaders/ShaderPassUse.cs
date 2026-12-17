// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Declares a pass's complete access state for one tracked subresource.</summary>
/// <param name="SubresourceIndex">Index in the plan's subresource declarations, not the native mip index.</param>
/// <param name="State">One write state or a compatible combination of read states.</param>
public readonly record struct ShaderPassUse(int SubresourceIndex, ResourceStates State);
