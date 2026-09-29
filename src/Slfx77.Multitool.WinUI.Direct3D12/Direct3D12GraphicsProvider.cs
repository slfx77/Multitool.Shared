using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Borrows a window graphics owner and binds new leases to one panel.</summary>
/// <param name="owner">Window-owned device provider.</param>
/// <param name="panel">Exact native binding target.</param>
/// <param name="identity">Stable diagnostic host identity.</param>
internal sealed class Direct3D12GraphicsProvider(
    Direct3D12Graphics owner,
    SwapChainPanel panel,
    string identity) : INativeViewportGraphicsProvider
{
    /// <summary>Acquires one counted lease from the owner on its creating UI thread.</summary>
    /// <returns>A lease retained through failed construction and final viewport cleanup.</returns>
    public INativeViewportGraphicsLease Acquire()
    {
        return owner.Acquire(panel, identity);
    }
}
