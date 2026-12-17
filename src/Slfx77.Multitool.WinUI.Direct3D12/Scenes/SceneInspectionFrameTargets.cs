// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one capture's full-size integer inspection target, its depth target and its own readback.</summary>
/// <remarks>
///     <para>
///         The whole-frame counterpart of <see cref="SceneInspectionTargets" />, which keeps its fixed two-by-two target
///         for clicks. The identity target is R32G32B32A32_UInt at one sample, the depth target uses the scene's depth
///         format, and the readback copies the whole identity target once. The color path's BGRA-only
///         <see cref="Direct3D12TargetReadback" /> is not used.
///     </para>
///     <para>
///         <see cref="Prepare" /> runs once. It checks the adapter's allocation sizes, the copy footprint and both budgets
///         before it creates any resource, so a refusal allocates nothing; each resource is registered for retirement as
///         soon as it exists. No queue or submission is owned here: the renderer records the pass and its copy in one
///         frame through <see cref="RecordPass{TState}" />, and the capture owner proves GPU retirement before disposal,
///         including after failed recordings. Budgets cover aligned allocations, two descriptor increments and the three
///         returned arrays; managed object headers and opaque driver overhead are excluded.
///     </para>
/// </remarks>
/// <param name="device">The capture's device, whose lifetime encloses this owner and every readback.</param>
/// <param name="depthFormat">The scene's depth format, shared with the inspection pipelines.</param>
internal sealed class SceneInspectionFrameTargets(Direct3D12Device device, NativeSceneDepthFormat depthFormat)
    : IDirect3D12RenderTarget, IDisposable
{
    private readonly RetiredResourceDisposal _cleanup = new();
    private readonly Format _depthFormat = NativeSceneDepthPolicy.TargetFormat(depthFormat);
    private readonly bool _hasStencil = depthFormat == NativeSceneDepthFormat.D24UnormS8;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the integer target in _cleanup immediately after creation. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12Resource? _color;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the color descriptor heap in _cleanup before creating its view. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12DescriptorHeap? _colorTargets;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the depth target in _cleanup immediately after creation. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12Resource? _depth;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the depth descriptor heap in _cleanup before creating its view. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12DescriptorHeap? _depthTargets;

    private bool _faulted;
    private PlacedSubresourceFootPrint _footprint;
    private int _mappedLength;
    private bool _prepareAttempted;
    private bool _readAttempted;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Prepare registers the readback buffer in _cleanup immediately after creation. Dispose drains that collection after caller-proven GPU retirement and retains failed releases for retry.")]
    private ID3D12Resource? _readback;

    private bool _ready;
    private bool _recorded;
    private bool _recordingAttempted;
    private ulong _recordingFence;
    private bool _stopping;

    /// <summary>Gets the admitted aligned identity and depth allocations plus two descriptor increments; zero until prepared.</summary>
    internal ulong TargetAllocationBytes { get; private set; }

    /// <summary>Gets the admitted aligned readback allocation plus the three returned arrays; zero until prepared.</summary>
    internal ulong ReadbackAllocationBytes { get; private set; }

    /// <summary>Gets the exact device that begins and ends the pass's frame.</summary>
    public Direct3D12Device Device => device;

    /// <summary>Gets the prepared width, equal to the color target's width.</summary>
    public uint PixelWidth { get; private set; }

    /// <summary>Gets the prepared height, equal to the color target's height.</summary>
    public uint PixelHeight { get; private set; }

    /// <summary>Gets the identity target's state before and after its one recorded frame.</summary>
    public ResourceStates RestingState => ResourceStates.Common;

    /// <summary>Returns the identity target and its view while the owner is prepared.</summary>
    /// <returns>Borrowed resources used by the same device's BeginFrame and EndFrame pair.</returns>
    /// <exception cref="InvalidOperationException">The owner is not prepared, has failed, or its device is unavailable.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    public (ID3D12Resource Buffer, CpuDescriptorHandle Target) CurrentTarget()
    {
        VerifyReady();
        return (_color!, _colorTargets!.GetCPUDescriptorHandleForHeapStart());
    }

    /// <summary>Releases only after caller-proven GPU retirement and retains every failed release for an explicit retry.</summary>
    /// <exception cref="AggregateException">A resource release failed and remains owned.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _ready = false;
        _cleanup.Dispose();
        _readback = null;
        _color = null;
        _depth = null;
        _colorTargets = null;
        _depthTargets = null;
        TargetAllocationBytes = 0;
        ReadbackAllocationBytes = 0;
    }

    /// <summary>Admits and allocates the identity target, depth target and readback for one capture size, once.</summary>
    /// <param name="width">The capture width, from one to 16,384 pixels.</param>
    /// <param name="height">The capture height, from one to 16,384 pixels.</param>
    /// <param name="maximumTargetBytes">What the capture's target budget leaves after its color target.</param>
    /// <param name="maximumReadbackBytes">What the capture's readback budget leaves after its color readback and pixels.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A dimension is out of range, the copy exceeds one mapped span, or a budget is exceeded; nothing is allocated.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Preparation was already attempted, the device is unavailable or recording, or the adapter rejects a size,
    ///     descriptor or copy footprint.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="OverflowException">Native footprint arithmetic is unrepresentable.</exception>
    internal unsafe void Prepare(uint width, uint height, ulong maximumTargetBytes, ulong maximumReadbackBytes)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_prepareAttempted)
        {
            throw new InvalidOperationException("Whole-frame inspection storage is prepared once.");
        }

        if (width is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        _prepareAttempted = true;
        device.PrepareResourceUpdates();
        var colorDescription = ResourceDescription.Texture2D(Format.R32G32B32A32_UInt, width, height,
            1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
        var depthDescription = ResourceDescription.Texture2D(_depthFormat, width, height,
            1, 1, 1, 0, ResourceFlags.AllowDepthStencil);
        var rtvBytes = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        var dsvBytes = device.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.DepthStencilView);
        if (rtvBytes == 0 || dsvBytes == 0)
        {
            throw new InvalidOperationException("The adapter rejected inspection target descriptors.");
        }

        var targetBytes =
            checked(AllocationSize(colorDescription) + AllocationSize(depthDescription) + rtvBytes + dsvBytes);
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(colorDescription, 0, 1, 0, &footprint, &rows, &rowBytes,
            out var footprintBytes);
        if (footprintBytes > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(width),
                "The whole-frame inspection copy exceeds one mapped span.");
        }

        if (rows != height || rowBytes != (ulong)width * NativeSceneInspectionImage.TargetPixelBytes ||
            footprint.Offset != 0 || footprint.Footprint.Width != width || footprint.Footprint.Height != height ||
            footprint.Footprint.Depth != 1 || footprint.Footprint.Format != Format.R32G32B32A32_UInt ||
            footprint.Footprint.RowPitch < rowBytes || footprint.Footprint.RowPitch % 256 != 0 || footprintBytes == 0 ||
            checked((rows - 1UL) * footprint.Footprint.RowPitch + rowBytes) > footprintBytes)
        {
            throw new InvalidOperationException("The adapter returned an invalid inspection copy footprint.");
        }

        var readbackDescription = ResourceDescription.Buffer(footprintBytes);
        var readbackBytes = AllocationSize(readbackDescription);
        if (readbackBytes < footprintBytes)
        {
            throw new InvalidOperationException("The adapter returned a short inspection readback allocation.");
        }

        var readbackTotal = checked(readbackBytes +
                                    (ulong)width * height * NativeSceneInspectionImage.ResultPixelBytes);
        if (targetBytes > maximumTargetBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumTargetBytes),
                "The inspection target and depth exceed what the capture's target budget leaves.");
        }

        if (readbackTotal > maximumReadbackBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumReadbackBytes),
                "The inspection readback and returned arrays exceed what the capture's readback budget leaves.");
        }

        try
        {
            _color = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, colorDescription, RestingState);
            _cleanup.Add(_color, "whole-frame inspection integer target");
            _depth = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, depthDescription, ResourceStates.DepthWrite, new ClearValue(_depthFormat, 1f));
            _cleanup.Add(_depth, "whole-frame inspection depth target");
            _colorTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
                { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 });
            _cleanup.Add(_colorTargets, "whole-frame inspection color descriptor");
            _depthTargets = device.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
                { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 });
            _cleanup.Add(_depthTargets, "whole-frame inspection depth descriptor");
            device.Device.CreateRenderTargetView(_color, null, _colorTargets.GetCPUDescriptorHandleForHeapStart());
            device.Device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
            {
                Format = _depthFormat, ViewDimension = DepthStencilViewDimension.Texture2D,
                Texture2D = new Texture2DDepthStencilView { MipSlice = 0 }
            }, _depthTargets.GetCPUDescriptorHandleForHeapStart());
            _readback = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
                HeapFlags.None, readbackDescription, ResourceStates.CopyDest);
            _cleanup.Add(_readback, "whole-frame inspection readback");
            _footprint = footprint;
            _mappedLength = checked((int)footprintBytes);
            PixelWidth = width;
            PixelHeight = height;
            TargetAllocationBytes = targetBytes;
            ReadbackAllocationBytes = readbackTotal;
            _ready = true;
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Records the whole pass: one clear, the steps over one shared depth buffer, then one copy of the target.</summary>
    /// <typeparam name="TState">The renderer state handed to each draw.</typeparam>
    /// <param name="context">The active recording scope of this target, opened by the renderer's recorder.</param>
    /// <param name="steps">
    ///     Draw-instance indices in the color pass's order, with <see cref="SceneInspectionFrameOrder.DepthClear" />
    ///     steps (<see cref="SceneInspectionFrameOrder.Create" />).
    /// </param>
    /// <param name="geometry">The renderer's staged pose geometry, enlisted for this frame before any draw.</param>
    /// <param name="textures">The renderer's texture heaps, bound before the first draw and after a draw that changed them.</param>
    /// <param name="rootSignature">The renderer's stock root signature, bound with the heaps.</param>
    /// <param name="preferredAspectRatio">
    ///     The color pass's preferred aspect; its framing in this target, the same as the color target's, is the viewport
    ///     and scissor of every draw.
    /// </param>
    /// <param name="state">The renderer state.</param>
    /// <param name="draw">Records one inspection draw and reports whether bindings must be restored.</param>
    /// <param name="cancellationToken">Checked before each step; cancellation propagates and the recorder discards the frame.</param>
    /// <exception cref="InvalidOperationException">The owner is not prepared, the recorder is foreign, or the pass was recorded.</exception>
    /// <remarks>
    ///     The clear sets every identity word to zero, so letterbox bars and undrawn pixels read as cleared. Only the
    ///     clear and the order's <see cref="SceneInspectionFrameOrder.DepthClear" /> steps clear depth.
    /// </remarks>
    internal void RecordPass<TState>(in Direct3D12FrameContext context, int[] steps, SceneGeometryBuffers geometry,
        SceneTextureResources textures, ID3D12RootSignature rootSignature, double? preferredAspectRatio,
        TState state, SceneInspectionFrameDraw<TState> draw, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(textures);
        ArgumentNullException.ThrowIfNull(rootSignature);
        ArgumentNullException.ThrowIfNull(draw);
        var commands = context.CommandList;
        VerifyReady();
        device.VerifyRecording(commands);
        if (_recordingAttempted)
        {
            throw new InvalidOperationException("The whole-frame inspection pass is recorded once.");
        }

        _recordingAttempted = true;
        _recordingFence = device.LastSignaledFence;
        var framing = SceneViewportFraming.Resolve(PixelWidth, PixelHeight, preferredAspectRatio);
        geometry.EnlistRead();
        commands.ClearRenderTargetView(_colorTargets!.GetCPUDescriptorHandleForHeapStart(),
            new Vortice.Mathematics.Color4(0, 0, 0, 0));
        ClearDepth(commands);
        Bind(commands, textures, rootSignature, framing);
        foreach (var step in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (step == SceneInspectionFrameOrder.DepthClear)
            {
                ClearDepth(commands);
            }
            else if (draw(in context, state, step))
            {
                Bind(commands, textures, rootSignature, framing);
            }
        }

        try
        {
            commands.ResourceBarrierTransition(_color!, ResourceStates.RenderTarget, ResourceStates.CopySource);
            commands.CopyTextureRegion(new TextureCopyLocation(_readback!, _footprint), 0, 0, 0,
                new TextureCopyLocation(_color!));
            commands.ResourceBarrierTransition(_color!, ResourceStates.CopySource, ResourceStates.RenderTarget);
            _recorded = true;
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Proves fresh healthy GPU completion of the copy and reads it into a new checked image.</summary>
    /// <param name="instances">The pose's draw instances that the instance words index; the image keeps a copy.</param>
    /// <param name="cancellationToken">Checked after the mandatory drain and before each row.</param>
    /// <returns>A new image whose arrays belong to the caller.</returns>
    /// <exception cref="InvalidOperationException">The copy was not recorded, was read, or lacks a fresh healthy fence.</exception>
    /// <exception cref="InvalidDataException">A copied pixel is incoherent or names an instance past the table.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested after the submitted work drained.</exception>
    internal NativeSceneInspectionImage Read(IReadOnlyList<ScenePoseInstance> instances,
        CancellationToken cancellationToken)
    {
        VerifyReady();
        ArgumentNullException.ThrowIfNull(instances);
        if (!_recorded || _readAttempted)
        {
            throw new InvalidOperationException(
                "Whole-frame inspection readback requires its one recorded copy and one read attempt.");
        }

        try
        {
            device.PrepareResourceUpdates();
            if (device.LastSignaledFence <= _recordingFence || device.LastCompletedFence < device.LastSignaledFence ||
                device.LastCompletedFence == ulong.MaxValue || device.Device.DeviceRemovedReason.Failure)
            {
                throw new InvalidOperationException("The inspection copy lacks a fresh healthy completed GPU fence.");
            }
        }
        catch
        {
            _faulted = true;
            throw;
        }

        _readAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var mapped = _readback!.Map<byte>(0, _mappedLength);
            try
            {
                return NativeSceneInspectionImage.Decode(mapped, checked((int)_footprint.Offset),
                    checked((int)_footprint.Footprint.RowPitch), (int)PixelWidth, (int)PixelHeight, instances,
                    cancellationToken);
            }
            finally
            {
                _readback.Unmap(0, new Range(0, 0));
            }
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>Clears depth to one, and stencil to zero when the format has it, leaving identities.</summary>
    /// <param name="commands">The pass's recorder.</param>
    private void ClearDepth(ID3D12GraphicsCommandList commands)
    {
        commands.ClearDepthStencilView(_depthTargets!.GetCPUDescriptorHandleForHeapStart(),
            _hasStencil ? ClearFlags.Depth | ClearFlags.Stencil : ClearFlags.Depth, 1, 0);
    }

    /// <summary>Binds the heaps, root, framing viewport and scissor, these targets and the fixed-function defaults.</summary>
    /// <param name="commands">The pass's recorder.</param>
    /// <param name="textures">The renderer's texture heaps.</param>
    /// <param name="rootSignature">The renderer's stock root signature.</param>
    /// <param name="framing">The color pass's content rectangle in this target.</param>
    /// <remarks>The same state the click pass restores, but over the full target instead of a translated quad.</remarks>
    private void Bind(ID3D12GraphicsCommandList commands, SceneTextureResources textures,
        ID3D12RootSignature rootSignature, SceneViewportFraming framing)
    {
        textures.Bind(commands);
        commands.SetGraphicsRootSignature(rootSignature);
        commands.RSSetViewport(new Viewport(framing.X, framing.Y, framing.Width, framing.Height, 0, 1));
        commands.RSSetScissorRect(new Vortice.RawRect(framing.X, framing.Y, framing.X + framing.Width,
            framing.Y + framing.Height));
        commands.OMSetRenderTargets(_colorTargets!.GetCPUDescriptorHandleForHeapStart(),
            _depthTargets!.GetCPUDescriptorHandleForHeapStart());
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.OMSetBlendFactor(1, 1, 1, 1);
        commands.OMSetStencilRef(0);
    }

    /// <summary>Checks that the adapter accepts a finite aligned allocation before any resource is created.</summary>
    /// <param name="description">The exact identity, depth or readback description.</param>
    /// <returns>Committed allocation bytes including native alignment padding.</returns>
    /// <exception cref="InvalidOperationException">The adapter rejected or misreported the allocation.</exception>
    private ulong AllocationSize(ResourceDescription description)
    {
        var allocation = device.Device.GetResourceAllocationInfo(0, description);
        if (allocation.SizeInBytes is 0 or ulong.MaxValue || allocation.Alignment == 0 ||
            allocation.SizeInBytes % allocation.Alignment != 0)
        {
            throw new InvalidOperationException("The adapter rejected whole-frame inspection storage allocation.");
        }

        return allocation.SizeInBytes;
    }

    /// <summary>Rejects stale descriptors, failed owners and foreign-thread access before borrowing native resources.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The owner is not prepared, has failed, or its device is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready || _faulted || !device.IsInitialized)
        {
            throw new InvalidOperationException("Whole-frame inspection storage is not prepared for use.");
        }
    }
}
