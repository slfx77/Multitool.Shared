// SPDX-License-Identifier: 0BSD
// Adapted from owned BethesdaMultitool GpuConditionalSubmissionLifetime12.

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Reserves retirement bookkeeping before execution and takes ownership only if submission becomes uncertain.</summary>
/// <param name="resource">Caller-owned lifetime borrowed until execution and signal establish its ownership.</param>
internal sealed class NativeFrameConditionalLifetime(IDisposable resource) : IDisposable
{
    private bool _ownsResource;
    private IDisposable? _resource = resource;

    /// <summary>Releases an uncertain lifetime only after retirement, retaining failed releases for retry.</summary>
    public void Dispose()
    {
        if (!_ownsResource)
        {
            return;
        }

        _resource?.Dispose();
        _resource = null;
    }

    /// <summary>Transfers the borrowed lifetime without allocating after native execution becomes uncertain.</summary>
    internal void TakeOwnership()
    {
        _ownsResource = true;
    }

    /// <summary>Ends the borrow after success or definite abandonment without disposing the caller's lifetime.</summary>
    internal void KeepCallerOwnership()
    {
        _resource = null;
    }
}
