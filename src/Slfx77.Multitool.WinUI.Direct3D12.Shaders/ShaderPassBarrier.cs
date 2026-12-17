// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Stores a compiled transition or whole-resource UAV ordering operation without owning a native handle.</summary>
/// <param name="ResourceIndex">Borrowed physical resource binding.</param>
/// <param name="Subresource">Exact transition index; ignored by UAV barriers.</param>
/// <param name="Before">Previously declared state.</param>
/// <param name="After">Required subsequent state.</param>
/// <param name="UnorderedAccess">True for a UAV ordering barrier rather than a transition.</param>
internal readonly record struct ShaderPassBarrier(
    int ResourceIndex,
    uint Subresource,
    ResourceStates Before,
    ResourceStates After,
    bool UnorderedAccess = false)
{
    /// <summary>Emits the compiled operation into the caller's existing open direct recording.</summary>
    /// <param name="commands">Borrowed command list; this method never closes or submits it.</param>
    /// <param name="resources">Already validated physical resource bindings.</param>
    internal void Record(ID3D12GraphicsCommandList commands, ShaderPassResourceBinding[] resources)
    {
        var resource = resources[ResourceIndex].Resource;
        if (UnorderedAccess)
        {
            commands.ResourceBarrierUnorderedAccessView(resource);
        }
        else
        {
            commands.ResourceBarrierTransition(resource, Before, After, Subresource);
        }
    }
}
