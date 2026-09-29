using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Supplies one borrowed color target to the existing serialized graphics recorder.</summary>
/// <remarks>
///     The owner keeps its device, current buffer, descriptor, dimensions and resting state
///     stable from BeginFrame through EndFrame. It retains every submitted resource until queue
///     retirement is proven. This contract neither presents a window nor owns a rendering clock.
/// </remarks>
internal interface IDirect3D12RenderTarget
{
    /// <summary>Gets the exact borrowed device whose queue and owner thread admit this target.</summary>
    Direct3D12Device Device { get; }

    /// <summary>Gets the successfully allocated positive physical width.</summary>
    uint PixelWidth { get; }

    /// <summary>Gets the successfully allocated positive physical height.</summary>
    uint PixelHeight { get; }

    /// <summary>Gets the buffer state before and after one render-target recording.</summary>
    ResourceStates RestingState { get; }

    /// <summary>Returns the live color buffer and its matching descriptor on the graphics owner thread.</summary>
    /// <returns>The borrowed resource and real render-target descriptor; ownership remains with the target.</returns>
    (ID3D12Resource Buffer, CpuDescriptorHandle Target) CurrentTarget();
}
