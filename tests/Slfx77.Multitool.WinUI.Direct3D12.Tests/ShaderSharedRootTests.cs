// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks independent native pipeline families retaining one explicitly owned root signature.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderSharedRootTests
{
    private const string WindowsReason = "Shared-root tests require Windows D3D12 and D3DCompiler.";

    private const string InitialCompute = """
                                          cbuffer Custom : register(b7, space2) { uint Value; };
                                          RWByteAddressBuffer Output : register(u3, space5);
                                          [numthreads(4, 1, 1)]
                                          void main(uint3 thread : SV_DispatchThreadID)
                                          {
                                              Output.Store(thread.x * 4, Value + thread.x * 11);
                                          }
                                          """;

    private const string FollowingCompute = """
                                            cbuffer Custom : register(b7, space2) { uint Value; };
                                            RWByteAddressBuffer Output : register(u3, space5);
                                            [numthreads(4, 1, 1)]
                                            void main(uint3 thread : SV_DispatchThreadID)
                                            {
                                                uint offset = thread.x * 4;
                                                Output.Store(offset, Output.Load(offset) + Value);
                                            }
                                            """;

    /// <summary>Gets whether the native Windows contract can run; device failures are never treated as skips.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Initializes a root-only owner without admitting any graphics or compute allocation slot.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void RootOnlyOwnerPublishesItsRootWithoutPipelineSlots()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var owner = new ShaderPipelineResources(device, 0);
        owner.Initialize(ComputeRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var root = owner.RootSignature;
        Assert.Equal(0, owner.Capacity);
        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.GetPipeline(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.TryGetPipeline(0, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.CreateCompute(0,
            new ComputePipelineStateDescription { RootSignature = root }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.CreateGraphics(0,
            new GraphicsPipelineStateDescription { RootSignature = root }, TestContext.Current.CancellationToken));
        owner.Dispose();
        Assert.Equal(IntPtr.Zero, root.NativePointer);
    }

    /// <summary>Rejects invalid owners and early cancellation before consuming a child's valid initialization attempt.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void RejectedAttachmentsAndPreCancellationLeaveTheChildAvailable()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var owner = new ShaderPipelineResources(device, 0);
        using var uninitialized = new ShaderPipelineResources(device, 0);
        using var closed = new ShaderPipelineResources(device, 0);
        using var borrowed = new ShaderPipelineResources(device, 1);
        using var child = new ShaderPipelineResources(device, 1);
        var token = TestContext.Current.CancellationToken;
        owner.Initialize(ComputeRoot(), cancellationToken: token);
        closed.Initialize(ComputeRoot(), cancellationToken: token);
        closed.Dispose();
        borrowed.InitializeSharedRoot(owner, token);

        Assert.Throws<ArgumentNullException>(() => child.InitializeSharedRoot(null!, token));
        Assert.Throws<ArgumentException>(() => child.InitializeSharedRoot(child, token));
        Assert.Throws<InvalidOperationException>(() => child.InitializeSharedRoot(uninitialized, token));
        Assert.Throws<ArgumentException>(() => child.InitializeSharedRoot(borrowed, token));
        Assert.Throws<ObjectDisposedException>(() => child.InitializeSharedRoot(closed, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var cancellation = Assert.Throws<OperationCanceledException>(() =>
            child.InitializeSharedRoot(owner, canceled.Token));
        Assert.Equal(canceled.Token, cancellation.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => child.RootSignature);

        child.InitializeSharedRoot(owner, token);
        Assert.Same(owner.RootSignature, child.RootSignature);
        Assert.False(child.TryGetPipeline(0, out var missing));
        Assert.Null(missing);
        Assert.Throws<InvalidOperationException>(() => child.InitializeSharedRoot(owner, token));
        Assert.Throws<InvalidOperationException>(() => child.Initialize(ComputeRoot(), cancellationToken: token));
    }

    /// <summary>Rejects a distinct managed device wrapper even when it aliases the same native COM device.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void BorrowedDeviceOwnerIdentityCannotBeSubstitutedByAnAlias()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var alias = device.QueryInterface<ID3D12Device>();
        using var owner = new ShaderPipelineResources(device, 0);
        using var child = new ShaderPipelineResources(alias, 1);
        var token = TestContext.Current.CancellationToken;
        owner.Initialize(ComputeRoot(), cancellationToken: token);
        Assert.NotSame(device, alias);
        Assert.Throws<ArgumentException>(() => child.InitializeSharedRoot(owner, token));
        Assert.Throws<InvalidOperationException>(() => child.RootSignature);

        // Rejection has not transferred a dependency or consumed the independent root attempt.
        child.Initialize(ComputeRoot(), cancellationToken: token);
        var independentRoot = child.RootSignature;
        owner.Dispose();
        Assert.NotEqual(IntPtr.Zero, independentRoot.NativePointer);
        Assert.Same(independentRoot, child.RootSignature);
    }

    /// <summary>Rejects a worker-created family attaching to a main-thread root without adding a hidden dependency.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void SharedRootAttachmentRequiresBothOwnersOnTheCurrentThread()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var owner = new ShaderPipelineResources(device, 0);
        owner.Initialize(ComputeRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var root = owner.RootSignature;
        var token = TestContext.Current.CancellationToken;
        Exception? failure = null;
        var worker = new Thread(() =>
        {
            failure = Record.Exception(() =>
            {
                using var child = new ShaderPipelineResources(device, 1);
                Assert.Throws<InvalidOperationException>(() => child.InitializeSharedRoot(owner, token));
            });
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The foreign-thread attachment check did not finish.");
        Assert.Null(failure);
        owner.Dispose();
        Assert.Equal(IntPtr.Zero, root.NativePointer);
    }

    /// <summary>Executes two slot-zero families after early parent disposal fails, then retires them independently.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void IndependentComputeFamiliesRetainOneRootUntilExplicitParentRetry()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var owner = fixture.Own(new ShaderPipelineResources(fixture.Device, 0));
        var first = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        var second = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        var unattached = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        var token = TestContext.Current.CancellationToken;
        owner.Initialize(ComputeRoot(), cancellationToken: token);
        first.InitializeSharedRoot(owner, token);
        second.InitializeSharedRoot(owner, token);
        var root = owner.RootSignature;
        Assert.Same(root, first.RootSignature);
        Assert.Same(root, second.RootSignature);
        var firstPipeline = first.CreateCompute(0, ComputeDescription(root, InitialCompute), token);
        var secondPipeline = second.CreateCompute(0, ComputeDescription(root, FollowingCompute), token);
        Assert.NotSame(firstPipeline, secondPipeline);
        Assert.True(first.TryGetPipeline(0, out var retrieved));
        Assert.Same(firstPipeline, retrieved);

        // No work has been recorded yet. This intentionally tests dependency order, not GPU proof.
        Assert.Throws<AggregateException>(owner.Dispose);
        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        Assert.Throws<ObjectDisposedException>(() => owner.RootSignature);
        Assert.Throws<ObjectDisposedException>(() => unattached.InitializeSharedRoot(owner, token));
        Assert.Same(root, first.RootSignature);
        Assert.Same(root, second.RootSignature);
        var output = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer(16, ResourceFlags.AllowUnorderedAccess), ResourceStates.UnorderedAccess));
        var readback = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None, ResourceDescription.Buffer(16),
            ResourceStates.CopyDest));
        fixture.Commands.SetComputeRootSignature(first.RootSignature);
        fixture.Commands.SetPipelineState(first.GetPipeline(0));
        fixture.Commands.SetComputeRoot32BitConstant(0, 37, 0);
        fixture.Commands.SetComputeRootUnorderedAccessView(1, output.GPUVirtualAddress);
        fixture.Commands.Dispatch(1, 1, 1);
        fixture.Commands.ResourceBarrierUnorderedAccessView(output);
        fixture.Commands.SetComputeRootSignature(second.RootSignature);
        fixture.Commands.SetPipelineState(second.GetPipeline(0));
        fixture.Commands.SetComputeRoot32BitConstant(0, 100, 0);
        fixture.Commands.SetComputeRootUnorderedAccessView(1, output.GPUVirtualAddress);
        fixture.Commands.Dispatch(1, 1, 1);
        fixture.Commands.ResourceBarrierTransition(output, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
        fixture.Commands.CopyBufferRegion(readback, 0, output, 0, 16);
        fixture.ExecuteAndWait();
        var actual = readback.Map<uint>(0, 4);
        try
        {
            ReadOnlySpan<uint> expected = [137, 148, 159, 170];
            Assert.True(actual.SequenceEqual(expected));
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }

        first.Dispose();
        first.Dispose();
        Assert.Equal(IntPtr.Zero, firstPipeline.NativePointer);
        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        Assert.NotEqual(IntPtr.Zero, secondPipeline.NativePointer);
        Assert.True(second.TryGetPipeline(0, out var surviving));
        Assert.Same(secondPipeline, surviving);
        Assert.Same(root, second.RootSignature);
        Assert.Throws<AggregateException>(owner.Dispose);
        second.Dispose();
        Assert.Equal(IntPtr.Zero, secondPipeline.NativePointer);
        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        owner.Dispose();
        owner.Dispose();
        Assert.Equal(IntPtr.Zero, root.NativePointer);
    }

    /// <summary>Declares one shared custom ABI without relying on the stock scene renderer's root layout.</summary>
    /// <returns>Constants at b7/space2 and an unordered-access view at u3/space5.</returns>
    private static VersionedRootSignatureDescription ComputeRoot()
    {
        return new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [
                new RootParameter1(new RootConstants(7, 2, 1), ShaderVisibility.All),
                new RootParameter1(RootParameterType.UnorderedAccessView,
                    new RootDescriptor1(3, 5, RootDescriptorFlags.DataVolatile), ShaderVisibility.All)
            ], []));
    }

    /// <summary>Compiles one bounded compute stage against the exact borrowed shared root.</summary>
    /// <param name="root">The root object retained through every dependent family's retirement.</param>
    /// <param name="source">Complete compute source with the declared custom register spaces.</param>
    /// <returns>The caller's compute declaration ready for synchronous pipeline creation.</returns>
    private static ComputePipelineStateDescription ComputeDescription(ID3D12RootSignature root, string source)
    {
        return new ComputePipelineStateDescription
        {
            RootSignature = root,
            ComputeShader = ShaderCompiler.CompileSource(new ShaderSource("shared-root-fixture.hlsl", source),
                "main", "cs_5_1", cancellationToken: TestContext.Current.CancellationToken)
        };
    }
}
