using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Provides invocation-scoped access to the shared recorder and its current color target.</summary>
/// <remarks>
///     Every accessor verifies the creating thread and exact active callback. The native objects
///     and descriptor are borrowed and must not be disposed. The recorder, target resource and descriptor
///     must not be retained beyond the callback. Resource owners may retain the stable device within the
///     enclosing graphics lease's lifetime, with preparation and recording through scoped callbacks. The
///     command list must not be reset, closed or submitted by the caller. Native handles do not enforce these rules.
///     Bind the pipeline, descriptors, viewport and other state required by the caller's own rendering;
///     return the color resource to render-target state before the callback ends. Retain caller-created
///     resources through proven retirement of their final GPU use.
/// </remarks>
public readonly ref struct Direct3D12FrameContext
{
    private readonly Direct3D12Device? _device;
    private readonly long _callbackToken;
    private readonly ID3D12GraphicsCommandList _commandList;
    private readonly ID3D12Resource _colorResource;
    private readonly CpuDescriptorHandle _colorTarget;
    private readonly uint _pixelWidth;
    private readonly uint _pixelHeight;
    private readonly Format _colorFormat;
    private readonly NativeViewportFrame _frame;

    /// <summary>Captures the stable target and recorder admitted for one synchronous frame callback.</summary>
    /// <param name="device">Borrowed device owning the recorder and target.</param>
    /// <param name="callbackToken">Immutable identity returned by callback admission.</param>
    /// <param name="commandList">Open shared command list, owned and submitted by the device.</param>
    /// <param name="colorResource">Current target resource already in render-target state.</param>
    /// <param name="colorTarget">RTV descriptor matching the resource and declared color format.</param>
    /// <param name="pixelWidth">Allocated target width in physical pixels.</param>
    /// <param name="pixelHeight">Allocated target height in physical pixels.</param>
    /// <param name="colorFormat">Format of the supplied RTV, including its transfer-function interpretation.</param>
    /// <param name="frame">Host frame identity and timing retained by value.</param>
    internal Direct3D12FrameContext(Direct3D12Device device, long callbackToken,
        ID3D12GraphicsCommandList commandList, ID3D12Resource colorResource,
        CpuDescriptorHandle colorTarget, uint pixelWidth, uint pixelHeight,
        Format colorFormat, in NativeViewportFrame frame)
    {
        _device = device;
        _callbackToken = callbackToken;
        _commandList = commandList;
        _colorResource = colorResource;
        _colorTarget = colorTarget;
        _pixelWidth = pixelWidth;
        _pixelHeight = pixelHeight;
        _colorFormat = colorFormat;
        _frame = frame;
    }

    /// <summary>Monotonic per-device identity of this recording, unlike the reusable frame slot.</summary>
    internal long RecordingId
    {
        get
        {
            VerifyActive();
            return _callbackToken;
        }
    }

    /// <summary>Gets the borrowed native device for the active frame callback.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public ID3D12Device Device
    {
        get
        {
            VerifyActive();
            return _device!.Device;
        }
    }

    /// <summary>Gets the reusable upload/descriptor slot whose previous submission completed before this callback.</summary>
    /// <remarks>Caller-owned mutable resources indexed by this slot may be written here and retained through submission.</remarks>
    public int FrameSlotIndex
    {
        get
        {
            VerifyActive();
            return _device!.FrameSlotIndex;
        }
    }

    /// <summary>Gets the bounded number of slots required by per-frame application resources.</summary>
    public int FrameSlotCount
    {
        get
        {
            VerifyActive();
            return Direct3D12Device.FrameSlotCount;
        }
    }

    /// <summary>Gets the borrowed open recorder; the shared owner closes and submits it after the callback.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public ID3D12GraphicsCommandList CommandList
    {
        get
        {
            VerifyActive();
            return _commandList;
        }
    }

    /// <summary>Gets the borrowed color resource, which enters and must leave the callback in render-target state.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public ID3D12Resource ColorResource
    {
        get
        {
            VerifyActive();
            return _colorResource;
        }
    }

    /// <summary>Gets the borrowed RTV descriptor for the current color resource.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public CpuDescriptorHandle ColorTarget
    {
        get
        {
            VerifyActive();
            return _colorTarget;
        }
    }

    /// <summary>Gets the allocated target width in physical pixels.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public uint PixelWidth
    {
        get
        {
            VerifyActive();
            return _pixelWidth;
        }
    }

    /// <summary>Gets the allocated target height in physical pixels.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public uint PixelHeight
    {
        get
        {
            VerifyActive();
            return _pixelHeight;
        }
    }

    /// <summary>Gets the format of the supplied RTV for compatible pipeline creation.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public Format ColorFormat
    {
        get
        {
            VerifyActive();
            return _colorFormat;
        }
    }

    /// <summary>Gets the host's generation and timing for this recorded frame.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback on the current thread.</exception>
    public NativeViewportFrame Frame
    {
        get
        {
            VerifyActive();
            return _frame;
        }
    }

    /// <summary>Transfers a resource used only by this recording for release after its GPU use has retired.</summary>
    /// <param name="resource">Owned resource or release group supporting retry after partial disposal failure.</param>
    /// <param name="label">Diagnostic label identifying the transferred ownership.</param>
    /// <param name="stage">Nonnegative release stage within this frame; lower stages release dependents first.</param>
    /// <exception cref="InvalidOperationException">
    ///     The context is stale, accessed on another thread, or the 65,536
    ///     pending-registration cap is reached.
    /// </exception>
    /// <exception cref="ArgumentNullException">The resource or label is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The stage is negative.</exception>
    /// <remarks>
    ///     Ownership transfers only when this call succeeds. Do not dispose or reuse the resource
    ///     afterward or reference it in later frames. Preparation and earlier submissions must already have
    ///     retired any other users. Presentation is not completion proof; possibly submitted resources remain
    ///     owned until a real completion fence or full retirement. A definitely abandoned recording can release
    ///     them without a fence. Releases run outside this callback, on the native owner thread.
    /// </remarks>
    public void RetireAfterFrame(IDisposable resource, string label, int stage = 0)
    {
        VerifyActive();
        _device!.RetireAfterCurrentFrame(resource, label, stage);
    }

    /// <summary>Receives the outcome of this recording so provisional resource state can be published or invalidated.</summary>
    /// <param name="participant">Borrowed participant retained until one outcome callback, deduplicated by reference identity.</param>
    /// <exception cref="ArgumentNullException">The participant is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     This context is stale, accessed on another thread, or the 4,096 participant
    ///     cap is reached.
    /// </exception>
    /// <remarks>
    ///     Callbacks run once on the native owner thread after this scoped recording callback expires.
    ///     Submitted means Execute returned normally, before presentation and without proving GPU completion.
    ///     DefinitelyAbandoned means no execution was attempted; SubmissionUncertain forbids assuming either.
    ///     Callbacks must not reenter native operations or release resources still used by the GPU. Use
    ///     RetireAfterFrame for eligible resource ownership. All participants are notified even if one throws;
    ///     failed notifications are reported together and never retried automatically.
    /// </remarks>
    public void Enlist(ISubmissionParticipant participant)
    {
        VerifyActive();
        _device!.EnlistCurrentFrame(participant);
    }

    /// <summary>Rejects default contexts, expired callbacks and access outside the owning thread.</summary>
    /// <exception cref="InvalidOperationException">This context has no matching active callback.</exception>
    private void VerifyActive()
    {
        if (_device is null)
        {
            throw new InvalidOperationException("The native frame context has not been initialized.");
        }

        _device.VerifyExternalCallback(_callbackToken);
    }
}
