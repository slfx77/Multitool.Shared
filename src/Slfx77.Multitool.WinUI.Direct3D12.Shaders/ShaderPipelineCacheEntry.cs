// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Retains one dynamic pipeline family before initialization and until release succeeds.</summary>
internal sealed class ShaderPipelineCacheEntry
{
    /// <summary>The family registered before its root attachment or native pipeline allocation.</summary>
    internal ShaderPipelineResources? Family { get; set; }

    /// <summary>The borrowed result available only after successful callback validation.</summary>
    internal ID3D12PipelineState? Pipeline { get; set; }

    /// <summary>Releases an unused or caller-retired family while preserving failed native ownership for retry.</summary>
    internal void Release()
    {
        Family?.Dispose();
        Family = null;
        Pipeline = null;
    }
}
