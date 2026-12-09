// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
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

    /// <summary>Gets the borrowed library of root signatures and pipelines that lives as long as the native device.</summary>
    /// <remarks>
    ///     Pass it to <see cref="ShaderPipelineResources(ID3D12Device, int, ShaderPipelineLibrary)" /> so that a later
    ///     owner on this device, such as the renderer of a later scene adoption, reuses identical objects an earlier
    ///     owner created instead of creating them again. Do not dispose it; the device owner releases it after proving
    ///     GPU retirement and before releasing the device. Null only if the device has no library.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     The context is default, expired, foreign to the current callback, or used
    ///     on another thread.
    /// </exception>
    public ShaderPipelineLibrary? PipelineLibrary
    {
        get
        {
            VerifyActive();
            return _device!.PipelineLibrary;
        }
    }

    /// <summary>Gets the shader packs beside the executable, the only source of a route's bytecode.</summary>
    /// <remarks>
    ///     A route looks up every program it draws with here, by its inventory and permutation, while it prepares;
    ///     nothing is compiled at run time. The pack target writes each inventory's pack beside the executable at build
    ///     and publish. A missing or rejected pack, or a key the pack lacks, throws <see cref="ShaderPackException" />
    ///     naming the pack file, the key and the reason; thrown from a route's <c>Initialize</c>, it fails the scene's
    ///     preparation and reaches the view as its failure message. The folder and its packs live for the process.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     The context is default, expired, foreign to the current callback, or used
    ///     on another thread.
    /// </exception>
    public ShaderPackFolder ShaderPacks
    {
        get
        {
            VerifyActive();
            return ShaderPackFolder.Application;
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
