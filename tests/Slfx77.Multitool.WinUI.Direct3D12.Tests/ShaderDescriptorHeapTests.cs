// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises native descriptor heap ownership and range handles without submitting GPU work.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderDescriptorHeapTests
{
    private const string WindowsReason = "Native descriptor heap tests require Windows D3D12.";

    private const DescriptorHeapType ResourceType =
        DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView;

    /// <summary>Gets whether native Windows calls can execute; actual device failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Rejects a missing borrowed device before establishing native ownership.</summary>
    [Fact]
    public void NullDeviceIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ShaderDescriptorHeap(null!, ResourceType, 1));
    }

    /// <summary>Rejects unsupported budgets and visibility combinations without disposing the borrowed device.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InvalidConstructorArgumentsPreserveBorrowedDevice()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        foreach (var capacity in new[] { -1, 0, 1_000_001 })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ShaderDescriptorHeap(device, ResourceType, capacity));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShaderDescriptorHeap(device, DescriptorHeapType.Sampler, 2049));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShaderDescriptorHeap(device, (DescriptorHeapType)int.MaxValue, 1));
        Assert.Throws<ArgumentException>(() =>
            new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1));
        Assert.Throws<ArgumentException>(() =>
            new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1));

        using var smallest = new ShaderDescriptorHeap(device, ResourceType, 1);
        using var largest = new ShaderDescriptorHeap(device, ResourceType, 1_000_000);
        using var samplers = new ShaderDescriptorHeap(device, DescriptorHeapType.Sampler, 2048);
        Assert.Equal(1, smallest.Capacity);
        Assert.Equal(1_000_000, largest.Capacity);
        Assert.Equal(2048, samplers.Capacity);
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>Prevents premature borrowing and preserves one initialization attempt after early cancellation.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PreCanceledInitializationCanBeRetriedButSuccessfulInitializationIsOneShot()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, ResourceType, 2);
        Assert.Throws<InvalidOperationException>(() => heap.Heap);
        Assert.Throws<InvalidOperationException>(() => heap.Allocate());
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => heap.Initialize(canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => heap.Heap);
        Assert.Equal(0, heap.AllocatedCount);

        heap.Initialize(TestContext.Current.CancellationToken);
        var native = heap.Heap;
        Assert.NotEqual(IntPtr.Zero, native.NativePointer);
        Assert.Throws<InvalidOperationException>(() => heap.Initialize(TestContext.Current.CancellationToken));
        Assert.Same(native, heap.Heap);
        using var range = heap.Allocate();
        Assert.Equal(0, range.Index);
        Assert.Equal(1, range.Count);
    }

    /// <summary>Uses the native increment and heap bases for contiguous tables while rejecting crossing range boundaries.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ContiguousTablesUseActualNativeDescriptorIncrements()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, ResourceType, 8);
        heap.Initialize(TestContext.Current.CancellationToken);
        using var prefix = heap.Allocate(2);
        using var table = heap.Allocate(3);
        using var tail = heap.Allocate();
        var increment = device.GetDescriptorHandleIncrementSize(ResourceType);
        var cpuBase = (ulong)heap.Heap.GetCPUDescriptorHandleForHeapStart().Ptr;
        var gpuBase = heap.Heap.GetGPUDescriptorHandleForHeapStart().Ptr;
        Assert.NotEqual(0U, increment);
        Assert.NotEqual(0UL, cpuBase);
        Assert.NotEqual(0UL, gpuBase);
        Assert.Equal(2, table.Index);
        Assert.Equal(3, table.Count);
        Assert.True(table.Generation > prefix.Generation);
        Assert.Equal(cpuBase + 2UL * increment, table.Cpu().Ptr);
        Assert.Equal(cpuBase + 4UL * increment, table.Cpu(2).Ptr);
        Assert.Equal(gpuBase + 2UL * increment, table.Gpu().Ptr);
        Assert.Equal(gpuBase + 4UL * increment, table.Gpu(2).Ptr);
        Assert.Equal(5, tail.Index);
        Assert.Equal((ulong)table.Cpu(2).Ptr + increment, tail.Cpu().Ptr);
        Assert.Equal(table.Gpu(2).Ptr + increment, tail.Gpu().Ptr);
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Cpu(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Cpu(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Gpu(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Gpu(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => heap.Allocate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => heap.Allocate(9));
        Assert.Equal(6, heap.AllocatedCount);
        Assert.Equal(3, heap.AllocationCount);
    }

    /// <summary>Reuses adjacent retired descriptors without letting an old token return a replacement allocation.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ReturnedRangesCoalesceAndStaleDisposalCannotReleaseReplacement()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, ResourceType, 8);
        heap.Initialize(TestContext.Current.CancellationToken);
        using var first = heap.Allocate(2);
        using var middle = heap.Allocate(3);
        using var tail = heap.Allocate(3);
        var firstCpu = first.Cpu();
        var firstGeneration = first.Generation;
        Assert.Throws<InvalidOperationException>(() => heap.Allocate());
        middle.Dispose();
        first.Dispose();
        using var replacement = heap.Allocate(5);
        Assert.Equal(0, replacement.Index);
        Assert.Equal(firstCpu, replacement.Cpu());
        Assert.True(replacement.Generation > firstGeneration);
        first.Dispose();
        middle.Dispose();
        Assert.Equal(8, heap.AllocatedCount);
        Assert.Equal(2, heap.AllocationCount);
        Assert.Equal(8, heap.PeakAllocatedCount);
        Assert.Equal(5, replacement.Count);
        Assert.Throws<ObjectDisposedException>(() => first.Index);
        Assert.Throws<ObjectDisposedException>(() => first.Cpu());
        Assert.Throws<ObjectDisposedException>(() => first.Gpu());
        Assert.Throws<InvalidOperationException>(() => heap.Allocate());

        replacement.Dispose();
        tail.Dispose();
        using var whole = heap.Allocate(8);
        Assert.Equal(0, whole.Index);
        Assert.Equal(8, whole.Count);
        Assert.Equal(firstCpu, whole.Cpu());
        Assert.Equal(1, heap.AllocationCount);
    }

    /// <summary>Allows CPU-only render-target descriptors and refuses to expose shader binding handles for them.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CpuOnlyHeapRejectsGpuHandles()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 2, false);
        heap.Initialize(TestContext.Current.CancellationToken);
        using var range = heap.Allocate(2);
        var increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        Assert.NotEqual(0UL, range.Cpu().Ptr);
        Assert.Equal((ulong)range.Cpu().Ptr + increment, range.Cpu(1).Ptr);
        Assert.Throws<InvalidOperationException>(() => range.Gpu());
        Assert.Throws<InvalidOperationException>(() => range.Gpu(1));
        Assert.Equal(2, heap.AllocatedCount);
    }

    /// <summary>Invalidates every range when the unsubmitted heap closes while preserving the caller's device.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void HeapDisposalInvalidatesRangesButPreservesBorrowedDevice()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, ResourceType, 3);
        heap.Initialize(TestContext.Current.CancellationToken);
        using var first = heap.Allocate();
        using var second = heap.Allocate(2);
        var native = heap.Heap;
        heap.Dispose();
        heap.Dispose();
        Assert.Equal(IntPtr.Zero, native.NativePointer);
        Assert.Throws<ObjectDisposedException>(() => heap.Heap);
        Assert.Throws<ObjectDisposedException>(() => heap.Initialize(TestContext.Current.CancellationToken));
        Assert.Throws<ObjectDisposedException>(() => heap.Allocate());
        Assert.Throws<ObjectDisposedException>(() => first.Index);
        Assert.Throws<ObjectDisposedException>(() => first.Count);
        Assert.Throws<ObjectDisposedException>(() => first.Generation);
        Assert.Throws<ObjectDisposedException>(() => first.Cpu());
        Assert.Throws<ObjectDisposedException>(() => first.Gpu());
        Assert.Throws<ObjectDisposedException>(() => second.Cpu());
        second.Dispose();
        second.Dispose();
        first.Dispose();
        Assert.Equal(0, heap.AllocatedCount);
        Assert.Equal(0, heap.AllocationCount);
        Assert.Equal(3, heap.PeakAllocatedCount);
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>Rejects foreign-thread access and release, including repeated release after a range or heap closes.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ForeignThreadCannotBorrowMutateOrDisposeEvenAfterRetirement()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var heap = new ShaderDescriptorHeap(device, ResourceType, 2);
        heap.Initialize(TestContext.Current.CancellationToken);
        using var range = heap.Allocate();
        var cpu = range.Cpu();
        AssertForeignThreadRejected(
            () => { _ = heap.Heap; },
            () => { _ = heap.Capacity; },
            () => { _ = heap.AllocatedCount; },
            () => { _ = heap.AllocationCount; },
            () => { _ = heap.PeakAllocatedCount; },
            () => heap.Initialize(),
            () => heap.Allocate(),
            () => { _ = range.Index; },
            () => { _ = range.Count; },
            () => { _ = range.Generation; },
            () => range.Cpu(),
            () => range.Gpu(),
            range.Dispose,
            heap.Dispose);
        Assert.Equal(cpu, range.Cpu());
        Assert.Equal(1, heap.AllocatedCount);
        range.Dispose();
        range.Dispose();
        using var replacement = heap.Allocate();
        AssertForeignThreadRejected(range.Dispose);
        Assert.Equal(cpu, replacement.Cpu());
        Assert.Equal(1, heap.AllocatedCount);
        heap.Dispose();
        AssertForeignThreadRejected(range.Dispose, replacement.Dispose, heap.Dispose);
    }

    /// <summary>Runs only guarded owner operations on a separate thread and checks every rejection on the test thread.</summary>
    /// <param name="operations">Access or release calls that must fail before making native or ownership changes.</param>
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
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)),
            "The bounded foreign-thread descriptor checks did not finish.");
        foreach (var failure in failures)
        {
            Assert.IsType<InvalidOperationException>(failure);
        }
    }
}
