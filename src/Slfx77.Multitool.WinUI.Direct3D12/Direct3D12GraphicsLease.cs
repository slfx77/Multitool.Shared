using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Retains incomplete surface construction ahead of releasing its counted device lease.</summary>
/// <param name="owner">Common device owner whose lifetime encloses this lease.</param>
/// <param name="device">Borrowed native device.</param>
/// <param name="panel">The panel to which this lease binds surfaces.</param>
/// <param name="identity">Diagnostic host identity.</param>
/// <param name="trace">Borrowed contained diagnostic sink.</param>
internal sealed class Direct3D12GraphicsLease(
    Direct3D12Graphics owner,
    Direct3D12Device device,
    SwapChainPanel panel,
    string identity,
    Direct3D12Trace trace) : INativeViewportGraphicsLease
{
    private Direct3D12Surface? _construction;
    private RetiredResourceDisposal? _retirement;

    /// <summary>Gets the native device borrowed by this lease and its renderer.</summary>
    internal Direct3D12Device Device => device;

    /// <summary>Registers construction before native allocation and transfers only the completed surface.</summary>
    /// <param name="width">Positive physical width in pixels.</param>
    /// <param name="height">Positive physical height in pixels.</param>
    /// <returns>The exclusively owned panel-bound surface.</returns>
    public INativeViewportSurface CreateSurface(uint width, uint height)
    {
        device.VerifyNoExternalCallback();
        if (_retirement is not null || _construction is not null)
        {
            throw new InvalidOperationException(
                "The graphics lease retains unfinished surface construction or retirement.");
        }

        ArgumentOutOfRangeException.ThrowIfZero(width);
        ArgumentOutOfRangeException.ThrowIfZero(height);
        _construction = new Direct3D12Surface(device, panel, identity, trace);
        _construction.Initialize(width, height);
        var result = _construction;
        _construction = null;
        return result;
    }

    /// <summary>Reads actual queue completion or native device removal as the retirement proof.</summary>
    /// <param name="failure">The native failure when retirement cannot be proved.</param>
    /// <returns>Drained, observed device-terminal, or uncertain retirement.</returns>
    public NativeViewportRetirement EstablishRetirement(out Exception? failure)
    {
        return device.EstablishRetirement(out failure);
    }

    /// <summary>Retires failed surface construction before releasing this counted lease exactly once.</summary>
    public void Dispose()
    {
        device.VerifyNoExternalCallback();
        if (_retirement is null)
        {
            var cleanup = new RetiredResourceDisposal();
            cleanup.Add(_construction, "incomplete surface");
            cleanup.Add(() => owner.Release(this, identity), "device lease", 1);
            _retirement = cleanup;
            _construction = null;
        }

        _retirement.Dispose();
    }

    /// <summary>Admits public rendering only while this exact borrowed lease and its device remain usable.</summary>
    /// <exception cref="ObjectDisposedException">Lease retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The device is unavailable or access is on another thread.</exception>
    internal void VerifyActive()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_retirement is not null, this);
        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The borrowed graphics lease has no usable device.");
        }
    }
}
