using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12;

/// <summary>Owns one bounded exact-target readback and produces tightly packed top-to-bottom BGRA8.</summary>
/// <remarks>
///     Register before initialization. The source and device are borrowed through completion and
///     retirement. Cancellation never substitutes for fence completion; callers prove retirement before
///     disposal, including failed recordings and fence waits. Native allocation and one returned CPU
///     array share the budget; managed object headers and opaque driver overhead are excluded.
/// </remarks>
/// <param name="device">The exact graphics owner retained through every native user and cleanup.</param>
internal sealed class Direct3D12TargetReadback(Direct3D12Device device) : IDisposable
{
    private readonly RetiredResourceDisposal _cleanup = new();
    private PlacedSubresourceFootPrint _footprint;
    private bool _initializationAttempted;
    private int _mappedLength;
    private int _pixelBytes;
    private bool _readAttempted;
    private bool _ready;
    private bool _recorded;
    private bool _recordingAttempted;
    private ulong _recordingFence;
    private ID3D12Resource? _resource;
    private int _rowBytes;
    private ID3D12Resource? _source;
    private bool _stopping;

    /// <summary>The initialized image width.</summary>
    internal uint PixelWidth => _footprint.Footprint.Width;

    /// <summary>The initialized image height.</summary>
    internal uint PixelHeight => _footprint.Footprint.Height;

    /// <summary>The adapter-reported padded row pitch.</summary>
    internal uint RowPitch => _footprint.Footprint.RowPitch;

    /// <summary>The admitted aligned readback resource and tight output-array bytes.</summary>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>Releases only after caller-proven queue retirement, retaining failed COM cleanup for retry.</summary>
    /// <exception cref="AggregateException">A release failed and remains owned.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _ready = false;
        _cleanup.Dispose();
        _resource = null;
        _source = null;
        AllocationBytes = 0;
    }

    /// <summary>Validates exact BGRA8 source shape and native copy footprint before allocating a readback heap.</summary>
    /// <param name="source">The borrowed fixed source resource retained through recording, readback and retirement.</param>
    /// <param name="maxReadbackBytes">Positive combined limit for aligned readback allocation and tightly packed CPU pixels.</param>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source or budget exceeds supported bounds.</exception>
    /// <exception cref="InvalidOperationException">Initialization was attempted or the native shape/footprint is invalid.</exception>
    /// <exception cref="ObjectDisposedException">Readback retirement has begun.</exception>
    /// <exception cref="OverflowException">Native footprint or tight pixel arithmetic overflows.</exception>
    internal unsafe void Initialize(ID3D12Resource source, long maxReadbackBytes)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        ArgumentNullException.ThrowIfNull(source);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Target readback initialization is one-shot.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxReadbackBytes);
        device.PrepareResourceUpdates();
        var description = source.Description;
        // Typed views and their typeless BGRA8 backing share one layout; this copy preserves encoded bytes.
        if (description.Dimension != ResourceDimension.Texture2D ||
            description.Format is not (Format.B8G8R8A8_UNorm or Format.B8G8R8A8_UNorm_SRgb
                or Format.B8G8R8A8_Typeless) ||
            description.DepthOrArraySize != 1 || description.MipLevels != 1 ||
            description.SampleDescription.Count != 1 ||
            description.SampleDescription.Quality != 0 || description.Width is 0 or > 16384 ||
            description.Height is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(source),
                "Readback requires a bounded single-sample BGRA8 2D target.");
        }

        _initializationAttempted = true;
        PlacedSubresourceFootPrint footprint = default;
        uint rows = 0;
        ulong rowBytes = 0;
        device.Device.GetCopyableFootprints(description, 0, 1, 0, &footprint, &rows, &rowBytes, out var total);
        var expectedRowBytes = checked(description.Width * 4);
        var pixels = checked(expectedRowBytes * description.Height);
        if (rows != description.Height || rowBytes != expectedRowBytes ||
            footprint.Footprint.Width != description.Width || footprint.Footprint.Height != description.Height ||
            footprint.Footprint.Depth != 1 || footprint.Footprint.Format != description.Format ||
            footprint.Footprint.RowPitch < rowBytes || footprint.Footprint.RowPitch % 256 != 0 ||
            footprint.Offset % 512 != 0 || total == 0 || total > int.MaxValue || pixels > int.MaxValue ||
            checked(footprint.Offset + (rows - 1UL) * footprint.Footprint.RowPitch + rowBytes) > total)
        {
            throw new InvalidOperationException("The adapter returned an invalid or unrepresentable target footprint.");
        }

        var bufferDescription = ResourceDescription.Buffer(total);
        var allocation = device.Device.GetResourceAllocationInfo(0, bufferDescription);
        if (allocation.SizeInBytes == 0 || allocation.SizeInBytes == ulong.MaxValue || allocation.Alignment == 0 ||
            allocation.SizeInBytes < total || allocation.SizeInBytes % allocation.Alignment != 0)
        {
            throw new InvalidOperationException("The adapter rejected the target readback allocation.");
        }

        var boundedBytes = checked(allocation.SizeInBytes + pixels);
        if (boundedBytes > (ulong)maxReadbackBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maxReadbackBytes),
                "The readback and output pixels exceed their allocation budget.");
        }

        _source = source;
        _footprint = footprint;
        _mappedLength = checked((int)total);
        _rowBytes = checked((int)rowBytes);
        _pixelBytes = checked((int)pixels);
        _resource = device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
            HeapFlags.None, bufferDescription, ResourceStates.CopyDest);
        _cleanup.Add(_resource, "offscreen target readback");
        AllocationBytes = boundedBytes;
        _ready = true;
    }

    /// <summary>Records one exact-source copy on the active shared recorder and restores its tracked state.</summary>
    /// <param name="commands">The borrowed current device recorder, never an independently submitted list.</param>
    /// <param name="source">The exact resource used during initialization.</param>
    /// <param name="currentState">Its tracked Common/Present, RenderTarget or CopySource state.</param>
    /// <exception cref="ArgumentException">The source identity differs or its supplied state is unsupported.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Readback is unavailable, foreign recording is supplied or copying was
    ///     already attempted.
    /// </exception>
    /// <remarks>A failed native call leaves the owner unavailable for retry and retained until retirement.</remarks>
    internal void Record(ID3D12GraphicsCommandList commands, ID3D12Resource source, ResourceStates currentState)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if (!ReferenceEquals(source, _source))
        {
            throw new ArgumentException("Readback requires its exact initialized source.", nameof(source));
        }

        if (currentState is not ResourceStates.Common and not ResourceStates.RenderTarget
            and not ResourceStates.CopySource)
        {
            throw new ArgumentException("Unsupported tracked readback source state.", nameof(currentState));
        }

        if (_recordingAttempted)
        {
            throw new InvalidOperationException("A target readback copy is one-shot.");
        }

        _recordingAttempted = true;
        _recordingFence = device.LastSignaledFence;
        if (currentState != ResourceStates.CopySource)
        {
            commands.ResourceBarrierTransition(source, currentState, ResourceStates.CopySource);
        }

        commands.CopyTextureRegion(new TextureCopyLocation(_resource!, _footprint), 0, 0, 0,
            new TextureCopyLocation(source));
        if (currentState != ResourceStates.CopySource)
        {
            commands.ResourceBarrierTransition(source, ResourceStates.CopySource, currentState);
        }

        _recorded = true;
    }

    /// <summary>Proves fresh healthy GPU completion before mapping and copies only actual pixel bytes from each padded row.</summary>
    /// <param name="cancellationToken">Cancellation observed after mandatory fence completion and during row copying.</param>
    /// <returns>One owned tightly packed BGRA8 image with unchanged alpha, or no image on cancellation/failure.</returns>
    /// <exception cref="InvalidOperationException">
    ///     No complete recording or fresh healthy fence exists, or reading was already
    ///     attempted.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Readback was canceled after submitted work drained; mapped memory is
    ///     always unmapped.
    /// </exception>
    internal byte[] Read(CancellationToken cancellationToken)
    {
        VerifyReady();
        if (!_recorded || _readAttempted)
        {
            throw new InvalidOperationException(
                "Target readback requires one completed recording and one read attempt.");
        }

        device.PrepareResourceUpdates();
        if (device.LastSignaledFence <= _recordingFence || device.LastCompletedFence < device.LastSignaledFence ||
            device.LastCompletedFence == ulong.MaxValue || device.Device.DeviceRemovedReason.Failure)
        {
            throw new InvalidOperationException("The target copy lacks a fresh healthy completed GPU fence.");
        }

        _readAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        var pixels = new byte[_pixelBytes];
        var resource = _resource ?? throw new InvalidOperationException("The readback resource is unavailable.");
        var mapped = resource.Map<byte>(0, _mappedLength);
        try
        {
            for (uint row = 0; row < PixelHeight; row++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sourceOffset = checked((int)(_footprint.Offset + (ulong)row * RowPitch));
                var destinationOffset = checked((int)row * _rowBytes);
                mapped.Slice(sourceOffset, _rowBytes).CopyTo(pixels.AsSpan(destinationOffset, _rowBytes));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return pixels;
        }
        finally
        {
            resource.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Rejects retired, uninitialized and foreign-thread reads before borrowing native resources.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The readback or its device is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_ready || !device.IsInitialized)
        {
            throw new InvalidOperationException("The target readback is not ready.");
        }
    }
}
