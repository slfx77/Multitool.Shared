// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Owns a bounded native descriptor heap with separately owned, recyclable contiguous ranges.</summary>
/// <remarks>
///     The creating thread controls allocation and release. The borrowed device and every range must
///     remain alive through their submitted uses. This owner creates no queue and proves no completion: return
///     ranges or dispose the heap only after their GPU users retire. A range can be transferred to the existing
///     submission-retirement owner for its final frame. Native handles are borrowed; callers must not dispose
///     the heap separately, overwrite descriptors still in use, or retain a range's handles after release.
/// </remarks>
public sealed class ShaderDescriptorHeap : IDisposable
{
    private readonly ID3D12Device _device;
    private readonly ResourceRangePool _ranges;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly bool _shaderVisible;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly DescriptorHeapType _type;
    private ID3D12DescriptorHeap? _heap;
    private uint _increment;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _stopping;

    /// <summary>Validates the fixed domain and registers cleanup before native initialization can allocate.</summary>
    /// <param name="device">Borrowed native device, retained by the caller through this owner's retirement.</param>
    /// <param name="type">CBV/SRV/UAV, sampler, render-target or depth/stencil descriptor domain.</param>
    /// <param name="capacity">Positive maximum descriptors; at most 2,048 for shader-visible samplers, otherwise 1,000,000.</param>
    /// <param name="shaderVisible">Whether ranges can supply shader handles; RTV/DSV heaps must be CPU-only.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Capacity or descriptor type is outside the supported domain.</exception>
    /// <exception cref="ArgumentException">The requested heap type cannot be shader-visible.</exception>
    public ShaderDescriptorHeap(ID3D12Device device, DescriptorHeapType type, int capacity, bool shaderVisible = true)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (type is not (DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView or
            DescriptorHeapType.Sampler or DescriptorHeapType.RenderTargetView or DescriptorHeapType.DepthStencilView))
        {
            throw new ArgumentOutOfRangeException(nameof(type));
        }

        if (shaderVisible && type is DescriptorHeapType.RenderTargetView or DescriptorHeapType.DepthStencilView)
        {
            throw new ArgumentException("Render-target and depth/stencil descriptor heaps cannot be shader-visible.",
                nameof(shaderVisible));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity,
            shaderVisible && type == DescriptorHeapType.Sampler ? 2048 : 1_000_000);
        _device = device;
        _type = type;
        _shaderVisible = shaderVisible;
        _ranges = new ResourceRangePool(capacity);
        _resources.Add(ReleaseHeap, "native descriptor heap");
    }

    /// <summary>Gets the immutable descriptor budget on the creating thread.</summary>
    public int Capacity => _ranges.Capacity;

    /// <summary>Gets descriptors retained by live range owners, including ranges awaiting GPU retirement.</summary>
    public int AllocatedCount => _ranges.AllocatedCount;

    /// <summary>Gets the number of live range owners.</summary>
    public int AllocationCount => _ranges.AllocationCount;

    /// <summary>Gets the peak simultaneously owned descriptor count.</summary>
    public int PeakAllocatedCount => _ranges.PeakAllocatedCount;

    /// <summary>Gets the borrowed native heap after successful initialization and before disposal begins.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public ID3D12DescriptorHeap Heap
    {
        get
        {
            VerifyReady();
            return _heap!;
        }
    }

    /// <summary>Releases the heap after caller-proven retirement and invalidates every outstanding range.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    /// <exception cref="AggregateException">Native release failed and remains owned for retry.</exception>
    /// <remarks>
    ///     This does not wait for the GPU. The caller must prove all users retired, including range
    ///     owners transferred elsewhere. After successful disposal, old ranges can be disposed harmlessly.
    /// </remarks>
    public void Dispose()
    {
        VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _ranges.Dispose();
    }

    /// <summary>Allocates the native heap once while retaining failed or canceled initialization for cleanup.</summary>
    /// <param name="cancellationToken">Checked before and after noninterruptible native allocation.</param>
    /// <exception cref="InvalidOperationException">Initialization was attempted or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication; an allocated heap stays owned.</exception>
    public void Initialize(CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Descriptor heap initialization is one-shot.");
        }

        _initializationAttempted = true;
        _heap = _device.CreateDescriptorHeap<ID3D12DescriptorHeap>(new DescriptorHeapDescription
        {
            Type = _type, DescriptorCount = checked((uint)Capacity),
            Flags = _shaderVisible ? DescriptorHeapFlags.ShaderVisible : DescriptorHeapFlags.None
        });
        _increment = _device.GetDescriptorHandleIncrementSize(_type);
        if (_increment == 0)
        {
            throw new InvalidOperationException("The native descriptor increment is invalid.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _initialized = true;
    }

    /// <summary>Allocates one immutable range identity without evicting or overwriting any current owner.</summary>
    /// <param name="count">Positive contiguous descriptor count within this heap's fixed budget.</param>
    /// <returns>A range owned by the caller until explicit retirement or the enclosing heap's retired disposal.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The count is outside one through Capacity.</exception>
    /// <exception cref="InvalidOperationException">
    ///     No contiguous span fits, initialization is incomplete, or access is on
    ///     another thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public ShaderDescriptorRange Allocate(int count = 1)
    {
        VerifyReady();
        return new ShaderDescriptorRange(this, _ranges, count);
    }

    /// <summary>Checks exact live allocation identity before exposing a descriptor position.</summary>
    /// <param name="range">The borrowed range issued by this owner's pool.</param>
    /// <exception cref="ArgumentException">The range belongs to another pool.</exception>
    /// <exception cref="ObjectDisposedException">The range or heap has retired.</exception>
    /// <exception cref="InvalidOperationException">The thread or initialization state is invalid.</exception>
    internal void VerifyRange(ResourceRangeLease range)
    {
        VerifyReady();
        _ranges.Validate(range);
    }

    /// <summary>Resolves a live range-relative CPU descriptor, never a bare caller-supplied heap index.</summary>
    /// <param name="range">An allocation issued by this exact heap.</param>
    /// <param name="offset">Zero-based descriptor position within that allocation.</param>
    /// <returns>A borrowed CPU descriptor valid only while the range remains live.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the range.</exception>
    internal CpuDescriptorHandle Cpu(ResourceRangeLease range, int offset)
    {
        VerifyRange(range);
        ValidateOffset(range, offset);
        return new CpuDescriptorHandle(_heap!.GetCPUDescriptorHandleForHeapStart(), checked(range.Start + offset),
            _increment);
    }

    /// <summary>Resolves a live shader-visible descriptor without changing bindings or ownership.</summary>
    /// <param name="range">An allocation issued by this exact heap.</param>
    /// <param name="offset">Zero-based descriptor position within that allocation.</param>
    /// <returns>A borrowed GPU descriptor retained through its final submitted use.</returns>
    /// <exception cref="InvalidOperationException">This heap is CPU-only.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The offset is outside the range.</exception>
    internal GpuDescriptorHandle Gpu(ResourceRangeLease range, int offset)
    {
        VerifyRange(range);
        if (!_shaderVisible)
        {
            throw new InvalidOperationException("A CPU-only descriptor heap has no GPU descriptors.");
        }

        ValidateOffset(range, offset);
        return new GpuDescriptorHandle(_heap!.GetGPUDescriptorHandleForHeapStart(), checked(range.Start + offset),
            _increment);
    }

    /// <summary>Rejects offsets which would cross an allocation boundary.</summary>
    /// <param name="range">The already-validated live allocation.</param>
    /// <param name="offset">Requested range-relative position.</param>
    private static void ValidateOffset(ResourceRangeLease range, int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(offset, range.Count);
    }

    /// <summary>Rejects native access before publication or after disposal begins.</summary>
    private void VerifyReady()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The descriptor heap is not initialized.");
        }
    }

    /// <summary>Enforces the serialized allocation and descriptor-writing thread.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Descriptor heaps belong to their creating thread.");
        }
    }

    /// <summary>Clears the native handle only after its retired release succeeds.</summary>
    private void ReleaseHeap()
    {
        _heap?.Dispose();
        _heap = null;
    }
}
