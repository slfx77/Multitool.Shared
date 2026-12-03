// SPDX-License-Identifier: 0BSD

using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;
using MapRange = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises actual committed-buffer ownership, device charges and transfers on WARP.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class NativeBufferBlocksTests
{
    private const string WindowsReason = "Native buffer tests require Windows D3D12 WARP.";

    /// <summary>Gets whether native Windows calls can execute; device failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Rejects absent borrowed device ownership before native access.</summary>
    [Fact]
    public void MissingDeviceIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeBufferBlocks(null!, HeapType.Upload, 1));
    }

    /// <summary>Copies persistent mapped upload bytes through DEFAULT backing and reads them only after a real fence.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MappedUploadRoundTripsThroughDefaultBufferAfterRetirement()
    {
        using var fixture = new ShaderPipelineGpuFixture(true);
        const int length = 257;
        var charge = checked((long)fixture.Device.GetResourceAllocationInfo(
            0, ResourceDescription.Buffer(length)).SizeInBytes);
        var upload = fixture.Own(new NativeBufferBlocks(fixture.Device, HeapType.Upload, charge));
        var storage = fixture.Own(new NativeBufferBlocks(fixture.Device, HeapType.Default, charge));
        var source = upload.EnsureBlock(0, length);
        var target = storage.EnsureBlock(0, length);
        var readback = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer(length), ResourceStates.CopyDest));
        Assert.NotEqual(IntPtr.Zero, source.MappedPointer);
        Assert.Equal(IntPtr.Zero, target.MappedPointer);
        var expected = new byte[length];
        for (var index = 0; index < expected.Length; index++)
        {
            expected[index] = unchecked((byte)(index * 37 + 19));
        }

        Marshal.Copy(expected, 0, source.MappedPointer, expected.Length);

        fixture.Commands.ResourceBarrierTransition(target.Resource, ResourceStates.Common, ResourceStates.CopyDest);
        fixture.Commands.CopyBufferRegion(target.Resource, 0, source.Resource, 0, length);
        fixture.Commands.ResourceBarrierTransition(target.Resource, ResourceStates.CopyDest, ResourceStates.CopySource);
        fixture.Commands.CopyBufferRegion(readback, 0, target.Resource, 0, length);
        fixture.ExecuteAndWait();
        var actual = readback.Map<byte>(0, length);
        try
        {
            Assert.Equal(expected, actual.ToArray());
        }
        finally
        {
            readback.Unmap(0, new MapRange(0, 0));
        }

        Assert.Equal(charge, upload.ReleaseBlockAfterRetirement(0));
        Assert.Equal(charge, storage.ReleaseBlockAfterRetirement(0));
        Assert.Equal(0L, upload.AllocatedBytes);
        Assert.Equal(0L, storage.AllocatedBytes);
    }

    /// <summary>
    ///     Charges the device's full allocation, preserves admitted backing on rejection, and safely reuses retired
    ///     slots.
    /// </summary>
    /// <param name="heapType">Supported buffer backing whose admission and release are exercised.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(HeapType.Upload)]
    [InlineData(HeapType.Default)]
    public void PhysicalBudgetRejectionPreservesBackingAndRetiredSlotsAreReusable(HeapType heapType)
    {
        using var device = ShaderPipelineGpuFixture.CreateWarpDevice();
        const long usableBytes = 17;
        var charge = checked((long)device.GetResourceAllocationInfo(
            0, ResourceDescription.Buffer(usableBytes)).SizeInBytes);
        Assert.True(charge > usableBytes);
        var limit = checked(charge * 2 - 1);
        using var blocks = new NativeBufferBlocks(device, heapType, limit, 3);
        Assert.Equal(charge, blocks.GetAllocationSize(usableBytes));
        Assert.Equal(0, blocks.BlockCount);
        var first = blocks.EnsureBlock(0, usableBytes);
        var firstResource = first.Resource;
        Assert.Same(first, blocks.EnsureBlock(0, usableBytes));
        Assert.True(blocks.TryGetBlock(0, out var borrowed));
        Assert.Same(first, borrowed);
        Assert.Throws<ArgumentException>(() => blocks.EnsureBlock(0, usableBytes + 1));

        var rejection = Assert.Throws<NativeBufferBudgetExceededException>(() => blocks.EnsureBlock(1, usableBytes));
        Assert.Equal(charge, rejection.RequestedBytes);
        Assert.Equal(limit, rejection.MaximumBytes);
        Assert.Equal(limit, blocks.MaximumBytes);
        Assert.Equal(charge, blocks.AllocatedBytes);
        Assert.Equal(1, blocks.AllocatedBlockCount);
        Assert.Equal(1, blocks.BlockCount);
        Assert.False(blocks.TryGetBlock(1, out var missing));
        Assert.Null(missing);
        Assert.Equal(0L, blocks.ReleaseBlockAfterRetirement(1));
        Assert.Same(firstResource, first.Resource);
        Assert.NotEqual(IntPtr.Zero, firstResource.NativePointer);

        Assert.Equal(charge, blocks.ReleaseBlockAfterRetirement(0));
        Assert.Equal(0L, blocks.ReleaseBlockAfterRetirement(0));
        Assert.Equal(IntPtr.Zero, firstResource.NativePointer);
        Assert.Throws<ObjectDisposedException>(() => first.Resource);
        Assert.Throws<ObjectDisposedException>(() => first.MappedPointer);
        Assert.Equal(0L, blocks.AllocatedBytes);
        Assert.Equal(0, blocks.AllocatedBlockCount);
        Assert.Equal(1, blocks.BlockCount);
        Assert.Throws<ArgumentException>(() => blocks.EnsureBlock(0, usableBytes + 1));
        var replacement = blocks.EnsureBlock(0, usableBytes);
        Assert.NotSame(first, replacement);
        Assert.NotEqual(IntPtr.Zero, replacement.Resource.NativePointer);
        Assert.Equal(charge, blocks.ReleaseBlockAfterRetirement(0));

        var sparse = blocks.EnsureBlock(2, usableBytes);
        Assert.Equal(3, blocks.BlockCount);
        Assert.False(blocks.TryGetBlock(1, out _));
        Assert.True(blocks.TryGetBlock(2, out borrowed));
        Assert.Same(sparse, borrowed);
        Assert.Equal(charge, blocks.AllocatedBytes);
        Assert.Equal(1, blocks.AllocatedBlockCount);
    }

    /// <summary>Rejects unsupported heaps, invalid dimensions and slots without changing admitted resources or counters.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InvalidRequestsDoNotAllocateOrMutateExistingBacking()
    {
        using var device = ShaderPipelineGpuFixture.CreateWarpDevice();
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, HeapType.Readback, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, HeapType.Custom, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, (HeapType)int.MaxValue, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, HeapType.Upload, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, HeapType.Upload, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBufferBlocks(device, HeapType.Upload, 1, 0));
        using var blocks = new NativeBufferBlocks(device, HeapType.Upload, 131_072, 2);
        foreach (var size in new long[] { -1, 0 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => blocks.GetAllocationSize(size));
            Assert.Throws<ArgumentOutOfRangeException>(() => blocks.EnsureBlock(0, size));
        }

        Assert.Equal(0, blocks.BlockCount);
        Assert.Equal(0L, blocks.AllocatedBytes);
        var live = blocks.EnsureBlock(0, 16);
        var charged = blocks.AllocatedBytes;
        foreach (var index in new[] { -1, 2, int.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => blocks.EnsureBlock(index, 16));
            Assert.Throws<ArgumentOutOfRangeException>(() => blocks.TryGetBlock(index, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => blocks.ReleaseBlockAfterRetirement(index));
        }

        Assert.Equal(1, blocks.BlockCount);
        Assert.Equal(1, blocks.AllocatedBlockCount);
        Assert.Equal(charged, blocks.AllocatedBytes);
        Assert.True(blocks.TryGetBlock(0, out var unchanged));
        Assert.Same(live, unchanged);
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>
    ///     Protects native access and teardown from other threads while keeping diagnostic counters readable after
    ///     shutdown.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ForeignThreadCannotBorrowOrReleaseAndStoppedOwnerKeepsDiagnosticSnapshots()
    {
        using var device = ShaderPipelineGpuFixture.CreateWarpDevice();
        using var blocks = new NativeBufferBlocks(device, HeapType.Upload, 131_072);
        var block = blocks.EnsureBlock(0, 16);
        var resource = block.Resource;
        var charge = blocks.AllocatedBytes;
        AssertForeignThreadRejected(
            () => blocks.GetAllocationSize(16),
            () => blocks.EnsureBlock(0, 16),
            () => blocks.TryGetBlock(0, out _),
            () => blocks.ReleaseBlockAfterRetirement(0),
            () => { _ = block.Resource; },
            () => { _ = block.MappedPointer; },
            blocks.Dispose);
        Assert.Equal((1, charge, 1, 131_072L), ReadCountersOnWorker(blocks));
        Assert.True(blocks.TryGetBlock(0, out var unchanged));
        Assert.Same(block, unchanged);
        blocks.Dispose();
        blocks.Dispose();
        Assert.Equal(IntPtr.Zero, resource.NativePointer);
        Assert.Equal((0, 0L, 0, 131_072L), ReadCountersOnWorker(blocks));
        Assert.Throws<ObjectDisposedException>(() => blocks.GetAllocationSize(16));
        Assert.Throws<ObjectDisposedException>(() => blocks.EnsureBlock(0, 16));
        Assert.Throws<ObjectDisposedException>(() => blocks.TryGetBlock(0, out _));
        Assert.Throws<ObjectDisposedException>(() => blocks.ReleaseBlockAfterRetirement(0));
        Assert.Throws<ObjectDisposedException>(() => block.Resource);
        Assert.Throws<ObjectDisposedException>(() => block.MappedPointer);
        AssertForeignThreadRejected(blocks.Dispose);
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>Checks rejected native calls on a bounded worker without letting assertions escape its thread.</summary>
    /// <param name="operations">Owner-thread-only calls that must leave ownership unchanged.</param>
    private static void AssertForeignThreadRejected(params Action[] operations)
    {
        var failures = new Exception?[operations.Length];
        var worker = new Thread(() =>
        {
            for (var index = 0; index < operations.Length; index++)
            {
                failures[index] = Record.Exception(operations[index]);
            }
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The buffer ownership checks did not finish.");
        foreach (var failure in failures)
        {
            Assert.IsType<InvalidOperationException>(failure);
        }
    }

    /// <summary>Reads only documented diagnostic snapshots away from the native owning thread.</summary>
    /// <param name="blocks">Live or successfully disposed buffer owner.</param>
    /// <returns>Stable slot count, physical bytes, charged count and configured limit.</returns>
    private static (int Slots, long Bytes, int Charged, long Limit) ReadCountersOnWorker(NativeBufferBlocks blocks)
    {
        (int Slots, long Bytes, int Charged, long Limit) result = default;
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            failure = Record.Exception(() =>
            {
                result = (blocks.BlockCount, blocks.AllocatedBytes, blocks.AllocatedBlockCount,
                    blocks.MaximumBytes);
            });
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The buffer diagnostic reads did not finish.");
        Assert.Null(failure);
        return result;
    }
}
