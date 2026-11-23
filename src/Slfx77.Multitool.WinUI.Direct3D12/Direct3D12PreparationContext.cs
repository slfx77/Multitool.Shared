using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Provides invocation-scoped access to the native device for caller resource preparation.</summary>
/// <remarks>
///     Every accessor verifies the creating thread and exact active callback. The returned Vortice
///     handle is borrowed: do not dispose it or use it to submit independent work. A prepared resource
///     owner may retain this device only within the enclosing graphics lease's lifetime; preparation and
///     recording still run through scoped callbacks. Native handles do not enforce these restrictions.
///     Caller-created resources must remain alive through proven retirement of their final GPU use.
/// </remarks>
public readonly ref struct Direct3D12PreparationContext
{
    private readonly Direct3D12Device? _device;
    private readonly long _callbackToken;

    /// <summary>Captures the exact device and callback invocation admitted by the shared owner.</summary>
    /// <param name="device">Borrowed device whose callback remains active for this context.</param>
    /// <param name="callbackToken">Immutable identity returned by callback admission.</param>
    internal Direct3D12PreparationContext(Direct3D12Device device, long callbackToken)
    {
        _device = device;
        _callbackToken = callbackToken;
    }

    /// <summary>Gets the borrowed native device while this exact preparation callback is active.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The context is default, expired, foreign to the current callback, or used
    ///     on another thread.
    /// </exception>
    public ID3D12Device Device
    {
        get
        {
            VerifyActive();
            return _device!.Device;
        }
    }

    /// <summary>Rejects default contexts, expired callbacks and access outside the owning thread.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback.</exception>
    private void VerifyActive()
    {
        if (_device is null)
        {
            throw new InvalidOperationException("The native preparation context has not been initialized.");
        }

        _device.VerifyExternalCallback(_callbackToken);
    }
}
