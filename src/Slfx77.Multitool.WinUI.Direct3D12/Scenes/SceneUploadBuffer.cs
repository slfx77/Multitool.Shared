using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns a persistently mapped upload resource before any fallible native initialization.</summary>
/// <remarks>
///     The scene retains this owner before calling Initialize. The native session must prove
///     GPU retirement before disposal. Failed initialization and release remain owned for retry.
/// </remarks>
/// <param name="device">Borrowed shared device whose lifetime encloses this buffer.</param>
internal sealed unsafe class SceneUploadBuffer(Direct3D12Device device) : IDisposable
{
    [SuppressMessage("Usage", "CA2213", Justification =
        "EnsureBlock returns a borrowed block owned by _blocks and its residency ledger before native initialization. Dispose releases that owner after caller-proven GPU retirement; failed unmapping or release retains the block and its charge for retry.")]
    private NativeBufferBlock? _block;

    private NativeBufferBlocks? _blocks;
    private bool _initializationAttempted;
    private bool _stopping;

    /// <summary>Gets the initialized logical byte count, bounded by the managed span and native view domains.</summary>
    internal int ByteLength { get; private set; }

    /// <summary>Gets the borrowed mapped resource for a copy recorded on the containing owner's shared device.</summary>
    /// <remarks>
    ///     The caller neither disposes this resource nor retains it beyond the upload owner. GPU retirement still
    ///     precedes owner disposal.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The resource has not finished initialization.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal ID3D12Resource Resource
    {
        get
        {
            VerifyReady();
            return _block!.Resource;
        }
    }

    /// <summary>Gets the actual native address only while the buffer is initialized and writable.</summary>
    /// <exception cref="InvalidOperationException">The resource has not finished initialization.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal ulong GpuAddress
    {
        get
        {
            VerifyReady();
            return _block!.Resource.GPUVirtualAddress;
        }
    }

    /// <summary>Releases an already-retired allocation through its shared owner, retaining failed cleanup for retry.</summary>
    /// <remarks>The shared owner unmaps and releases the buffer. No borrowed CPU address may be used after release.</remarks>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _blocks?.Dispose();
        _blocks = null;
        _block = null;
        ByteLength = 0;
    }

    /// <summary>Queries the adapter's aligned committed allocation before the scene admits its total budget.</summary>
    /// <param name="device">Borrowed initialized device on its owner thread.</param>
    /// <param name="byteLength">Positive logical size bounded to Int32 spans and UInt32 views.</param>
    /// <returns>Actual adapter-reported allocation bytes, including alignment padding.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The logical size is not positive.</exception>
    /// <exception cref="InvalidOperationException">The adapter rejects the description or device state.</exception>
    internal static ulong GetAllocationSize(Direct3D12Device device, int byteLength)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        device.VerifyAccess();
        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("The graphics device is not initialized.");
        }

        var description = ResourceDescription.Buffer(checked((ulong)byteLength));
        var allocation = device.Device.GetResourceAllocationInfo(0, description);
        if (allocation.SizeInBytes == 0 || allocation.SizeInBytes == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the scene upload allocation.");
        }

        return allocation.SizeInBytes;
    }

    /// <summary>
    ///     Retains a one-slot native owner before creation and mapping, keeping partial construction reachable on
    ///     failure.
    /// </summary>
    /// <param name="byteLength">Positive logical byte count already admitted by the complete scene budget.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive.</exception>
    /// <exception cref="InvalidOperationException">Initialization was already attempted or Map returned no writable address.</exception>
    /// <exception cref="OverflowException">
    ///     The adapter-reported physical allocation exceeds the shared owner's signed byte
    ///     domain.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize(int byteLength)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Upload initialization is one-shot.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(byteLength);
        device.VerifyResourceUpdateAccess();
        _initializationAttempted = true;
        var allocationBytes = checked((long)GetAllocationSize(device, byteLength));
        _blocks = new NativeBufferBlocks(device.Device, HeapType.Upload, allocationBytes, 1);
        _block = _blocks.EnsureBlock(0, byteLength);
        ByteLength = byteLength;
    }

    /// <summary>Copies a bounded chunk after proving that every previous GPU read has completed.</summary>
    /// <typeparam name="T">Unmanaged source element with its exact native byte layout.</typeparam>
    /// <param name="data">Borrowed source bytes; this method never reads mapped upload memory.</param>
    /// <param name="byteOffset">Nonnegative destination byte offset within the admitted allocation.</param>
    /// <param name="use">Complete exact-range read history, or null to require full queue retirement.</param>
    /// <exception cref="ArgumentOutOfRangeException">The offset or checked byte range is outside the buffer.</exception>
    /// <exception cref="OverflowException">The source byte count exceeds the managed span domain.</exception>
    /// <exception cref="InvalidOperationException">Initialization or GPU retirement is not proven.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Write<T>(ReadOnlySpan<T> data, int byteOffset = 0, SceneBufferUse? use = null) where T : unmanaged
    {
        VerifyReady();
        ArgumentOutOfRangeException.ThrowIfNegative(byteOffset);
        var byteCount = checked(data.Length * sizeof(T));
        if (byteOffset > ByteLength || byteCount > ByteLength - byteOffset)
        {
            throw new ArgumentOutOfRangeException(nameof(byteOffset), "The write exceeds the upload buffer.");
        }

        if (byteCount == 0)
        {
            return;
        }

        if (use is null)
        {
            device.PrepareResourceUpdates();
        }
        else
        {
            use.PrepareWrite(device);
        }

        MemoryMarshal.AsBytes(data).CopyTo(new Span<byte>((byte*)_block!.MappedPointer + byteOffset, byteCount));
    }

    /// <summary>Rejects stale native addresses before inspecting or modifying resource contents.</summary>
    /// <exception cref="InvalidOperationException">No complete mapped allocation exists.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_block is null || ByteLength == 0 || _block.MappedPointer == IntPtr.Zero)
        {
            throw new InvalidOperationException("The upload buffer is not initialized.");
        }
    }
}
