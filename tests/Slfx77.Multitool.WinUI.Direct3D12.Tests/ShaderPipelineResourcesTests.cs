// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises caller-defined native graphics and compute pipelines without the stock scene ABI.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderPipelineResourcesTests
{
    private const string WindowsReason = "Native pipeline tests require Windows D3D12 and D3DCompiler.";

    private const string VertexSource = """
                                        cbuffer Custom : register(b7, space2) { uint Value; };
                                        float4 main(uint id : SV_VertexID) : SV_Position
                                        {
                                            float2 position = float2((id << 1) & 2, id & 2) * 2.0 - 1.0;
                                            return float4(position, (float)(Value & 255) / 255.0, 1.0);
                                        }
                                        """;

    private const string PixelSource = """
                                       cbuffer Custom : register(b7, space2) { uint Value; };
                                       uint main() : SV_Target { return Value; }
                                       """;

    private const string ComputeSource = """
                                         cbuffer Custom : register(b7, space2) { uint Value; };
                                         RWByteAddressBuffer Output : register(u3, space5);
                                         [numthreads(4, 1, 1)]
                                         void main(uint3 thread : SV_DispatchThreadID)
                                         {
                                             Output.Store(thread.x * 4, Value + thread.x * 11);
                                         }
                                         """;

    /// <summary>Gets whether native Windows calls can execute; actual device failures are test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Rejects a missing borrowed device before creating any native ownership.</summary>
    [Fact]
    public void NullDeviceIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ShaderPipelineResources(null!, 1));
    }

    /// <summary>Rejects invalid capacity while preserving the caller's borrowed device.</summary>
    /// <param name="capacity">A value outside the bounded zero-through-65,536 domain.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(-1)]
    [InlineData(65537)]
    public void InvalidCapacityDoesNotTakeDeviceOwnership(int capacity)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShaderPipelineResources(device, capacity));
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>Admits both capacity endpoints without requiring or allocating a native root before initialization.</summary>
    /// <param name="capacity">The minimum or maximum admitted fixed capacity.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(65536)]
    public void CapacityEndpointsRemainUninitialized(int capacity)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, capacity);
        Assert.Equal(capacity, resources.Capacity);
        Assert.Throws<InvalidOperationException>(() => resources.RootSignature);
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(0));
        Assert.Throws<InvalidOperationException>(() =>
            resources.CreateGraphics(0, new GraphicsPipelineStateDescription(), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            resources.CreateCompute(0, new ComputePipelineStateDescription(), TestContext.Current.CancellationToken));
    }

    /// <summary>Preserves the initialization attempt after early cancellation and rejects reinitialization once successful.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PreCanceledInitializationLeavesOneSuccessfulAttemptAvailable()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 1);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            resources.Initialize(GraphicsRoot(), cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => resources.RootSignature);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var root = resources.RootSignature;
        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        Assert.Throws<InvalidOperationException>(() =>
            resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Same(root, resources.RootSignature);
    }

    /// <summary>
    ///     Retains serializer diagnostics and never publishes an overlapping register layout or retries its attempted
    ///     initialization.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void InvalidRootLayoutPreservesDiagnosticsWithoutPublishing()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 1);
        var duplicate = new RootParameter1(new RootConstants(7, 2, 1), ShaderVisibility.All);
        var invalid = new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None, [duplicate, duplicate], []));
        var error = Assert.Throws<InvalidOperationException>(() =>
            resources.Initialize(invalid, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("serialization", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("overlap", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<InvalidOperationException>(() => resources.RootSignature);
        Assert.Throws<InvalidOperationException>(() =>
            resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken));
        using var healthy = new ShaderPipelineResources(device, 1);
        healthy.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEqual(IntPtr.Zero, healthy.RootSignature.NativePointer);
    }

    /// <summary>Creates an integer-target custom graphics pipeline and a legal depth-only pipeline without a pixel shader.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CustomGraphicsRootAndDepthOnlyStagesRemainCallerDefined()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 2);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var color = GraphicsDescription(resources.RootSignature);
        var colorPipeline = resources.CreateGraphics(0, color, TestContext.Current.CancellationToken);
        var depth = GraphicsDescription(resources.RootSignature);
        depth.PixelShader = Array.Empty<byte>();
        depth.RenderTargetFormats = Array.Empty<Format>();
        depth.DepthStencilFormat = Format.D32_Float;
        depth.DepthStencilState = new DepthStencilDescription
        {
            DepthEnable = true,
            DepthWriteMask = DepthWriteMask.All,
            DepthFunc = ComparisonFunction.GreaterEqual,
            StencilEnable = false
        };
        var depthPipeline = resources.CreateGraphics(1, depth, TestContext.Current.CancellationToken);
        Assert.Same(colorPipeline, resources.GetPipeline(0));
        Assert.Same(depthPipeline, resources.GetPipeline(1));
        Assert.NotEqual(colorPipeline.NativePointer, depthPipeline.NativePointer);
        Assert.Throws<InvalidOperationException>(() =>
            resources.CreateGraphics(0, depth, TestContext.Current.CancellationToken));
        Assert.Same(colorPipeline, resources.GetPipeline(0));
    }

    /// <summary>Rejects foreign and aliased roots, invalid slots and canceled requests without allocating the usable slot.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PreallocationFailuresDoNotConsumeGraphicsSlot()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 1);
        using var foreign = new ShaderPipelineResources(device, 1);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        foreign.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var description = GraphicsDescription(resources.RootSignature);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            resources.CreateGraphics(-1, description, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            resources.CreateGraphics(1, description, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => resources.GetPipeline(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => resources.GetPipeline(1));
        description.RootSignature = foreign.RootSignature;
        Assert.Throws<ArgumentException>(() =>
            resources.CreateGraphics(0, description, TestContext.Current.CancellationToken));
        using var alias = resources.RootSignature.QueryInterface<ID3D12RootSignature>();
        Assert.NotSame(resources.RootSignature, alias);
        description.RootSignature = alias;
        Assert.Throws<ArgumentException>(() =>
            resources.CreateGraphics(0, description, TestContext.Current.CancellationToken));
        description.RootSignature = resources.RootSignature;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            resources.CreateGraphics(0, description, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(0));
        var pipeline = resources.CreateGraphics(0, description, TestContext.Current.CancellationToken);
        Assert.Same(pipeline, resources.GetPipeline(0));
    }

    /// <summary>
    ///     A native graphics validation failure leaves no published handle and permits a corrected declaration in that
    ///     slot.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void NativeGraphicsFailureDoesNotPublishOrPoisonSlot()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 1);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var description = GraphicsDescription(resources.RootSignature);
        var vertex = description.VertexShader;
        description.VertexShader = Array.Empty<byte>();
        Assert.NotNull(Record.Exception(() =>
            resources.CreateGraphics(0, description, TestContext.Current.CancellationToken)));
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(0));
        description.VertexShader = vertex;
        var pipeline = resources.CreateGraphics(0, description, TestContext.Current.CancellationToken);
        Assert.Same(pipeline, resources.GetPipeline(0));
    }

    /// <summary>Preserves custom compute register spaces and proves the pipeline executes by reading four fenced GPU writes.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CustomComputePipelineDispatchesAndReturnsFencedResults()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var resources = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        resources.Initialize(ComputeRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var description = new ComputePipelineStateDescription
        {
            RootSignature = resources.RootSignature,
            ComputeShader = Compile(ComputeSource, "cs_5_1")
        };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            resources.CreateCompute(-1, description, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            resources.CreateCompute(1, description, TestContext.Current.CancellationToken));
        description.RootSignature = null;
        Assert.Throws<ArgumentException>(() =>
            resources.CreateCompute(0, description, TestContext.Current.CancellationToken));
        description.RootSignature = resources.RootSignature;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => resources.CreateCompute(0, description, canceled.Token));
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(0));
        var shader = description.ComputeShader;
        description.ComputeShader = Array.Empty<byte>();
        Assert.NotNull(Record.Exception(() =>
            resources.CreateCompute(0, description, TestContext.Current.CancellationToken)));
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(0));
        description.ComputeShader = shader;
        var pipeline = resources.CreateCompute(0, description, TestContext.Current.CancellationToken);
        Assert.Same(pipeline, resources.GetPipeline(0));
        Assert.Throws<InvalidOperationException>(() =>
            resources.CreateCompute(0, description, TestContext.Current.CancellationToken));
        var output = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer(16, ResourceFlags.AllowUnorderedAccess), ResourceStates.UnorderedAccess));
        var readback = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None, ResourceDescription.Buffer(16),
            ResourceStates.CopyDest));
        fixture.Commands.SetPipelineState(pipeline);
        fixture.Commands.SetComputeRootSignature(resources.RootSignature);
        fixture.Commands.SetComputeRoot32BitConstant(0, 37, 0);
        fixture.Commands.SetComputeRootUnorderedAccessView(1, output.GPUVirtualAddress);
        fixture.Commands.Dispatch(1, 1, 1);
        fixture.Commands.ResourceBarrierTransition(output, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
        fixture.Commands.CopyBufferRegion(readback, 0, output, 0, 16);
        fixture.ExecuteAndWait();
        var actual = readback.Map<uint>(0, 4);
        try
        {
            uint[] expected = [37, 48, 59, 70];
            Assert.Equal(expected, actual.ToArray());
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>
    ///     Rejects every native accessor, creator and retirement call from a foreign thread without changing owned
    ///     resources.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ForeignThreadCannotAccessMutateOrDisposeOwner()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 2);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var description = GraphicsDescription(resources.RootSignature);
        var pipeline = resources.CreateGraphics(0, description, TestContext.Current.CancellationToken);
        var failures = new Exception?[6];
        var worker = new Thread(() =>
        {
            failures[0] = Record.Exception(() => resources.RootSignature);
            failures[1] = Record.Exception(() => resources.GetPipeline(0));
            failures[2] = Record.Exception(() =>
                resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken));
            failures[3] = Record.Exception(() =>
                resources.CreateGraphics(1, description, TestContext.Current.CancellationToken));
            failures[4] = Record.Exception(() =>
                resources.CreateCompute(1, new ComputePipelineStateDescription(),
                    TestContext.Current.CancellationToken));
            failures[5] = Record.Exception(resources.Dispose);
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The bounded foreign-thread checks did not finish.");
        foreach (var failure in failures)
        {
            Assert.IsType<InvalidOperationException>(failure);
        }

        Assert.Same(pipeline, resources.GetPipeline(0));
        Assert.NotEqual(IntPtr.Zero, resources.RootSignature.NativePointer);
        Assert.Throws<InvalidOperationException>(() => resources.GetPipeline(1));
    }

    /// <summary>Retires both native handles idempotently, rejects future borrowing and leaves the caller's device alive.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void DisposalRetiresHandlesButNotBorrowedDevice()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var resources = new ShaderPipelineResources(device, 1);
        resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken);
        var root = resources.RootSignature;
        var pipeline = resources.CreateGraphics(0, GraphicsDescription(root), TestContext.Current.CancellationToken);
        resources.Dispose();
        resources.Dispose();
        Assert.Equal(IntPtr.Zero, pipeline.NativePointer);
        Assert.Equal(IntPtr.Zero, root.NativePointer);
        Assert.Throws<ObjectDisposedException>(() => resources.RootSignature);
        Assert.Throws<ObjectDisposedException>(() => resources.GetPipeline(0));
        Assert.Throws<ObjectDisposedException>(() =>
            resources.Initialize(GraphicsRoot(), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ObjectDisposedException>(() =>
            resources.CreateGraphics(0, new GraphicsPipelineStateDescription(), TestContext.Current.CancellationToken));
        Assert.Throws<ObjectDisposedException>(() =>
            resources.CreateCompute(0, new ComputePipelineStateDescription(), TestContext.Current.CancellationToken));
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>Declares a one-DWORD custom constant buffer at b7, space2, independent of the scene renderer's layout.</summary>
    /// <returns>A versioned root signature with no scene textures, samplers or vertex-layout assumptions.</returns>
    private static VersionedRootSignatureDescription GraphicsRoot()
    {
        return new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [new RootParameter1(new RootConstants(7, 2, 1), ShaderVisibility.All)], []));
    }

    /// <summary>Declares b7/space2 constants and a root UAV at u3/space5 for the compute fixture.</summary>
    /// <returns>A root layout whose spaces and descriptors must pass through unchanged.</returns>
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

    /// <summary>Creates a vertex-ID wireframe pipeline with an unsigned integer color target and no depth attachment.</summary>
    /// <param name="root">The exact borrowed custom root signature belonging to the owner under test.</param>
    /// <returns>A complete declaration with caller-specified shaders and fixed-function state.</returns>
    private static GraphicsPipelineStateDescription GraphicsDescription(ID3D12RootSignature root)
    {
        return new GraphicsPipelineStateDescription
        {
            RootSignature = root,
            VertexShader = Compile(VertexSource, "vs_5_1"),
            PixelShader = Compile(PixelSource, "ps_5_1"),
            BlendState = IntegerTargetBlend(),
            RasterizerState = new RasterizerDescription
            {
                FillMode = FillMode.Wireframe,
                CullMode = CullMode.None,
                FrontCounterClockwise = false,
                DepthClipEnable = true
            },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = false,
                DepthWriteMask = DepthWriteMask.Zero,
                DepthFunc = ComparisonFunction.Always,
                StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [Format.R32_UInt],
            DepthStencilFormat = Format.Unknown,
            SampleDescription = new SampleDescription(1, 0),
            SampleMask = uint.MaxValue
        };
    }

    /// <summary>Disables arithmetic blending for the integer attachment while preserving all component writes.</summary>
    /// <returns>An explicit nonblending state; the pinned library's Opaque preset still enables One/Zero blending.</returns>
    private static BlendDescription IntegerTargetBlend()
    {
        var description = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        description.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = false,
            LogicOpEnable = false,
            SourceBlend = Blend.One,
            DestinationBlend = Blend.Zero,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.Zero,
            BlendOperationAlpha = BlendOperation.Add,
            LogicOp = LogicOp.Noop,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
        return description;
    }

    /// <summary>Compiles the fixture's caller-owned HLSL through the shared compiler with test cancellation.</summary>
    /// <param name="source">The complete stage source with explicit register spaces.</param>
    /// <param name="profile">The exact vertex, pixel or compute shader model.</param>
    /// <returns>Owned bytecode retained by the synchronous pipeline description.</returns>
    private static byte[] Compile(string source, string profile)
    {
        return ShaderCompiler.CompileSource(
            new ShaderSource("pipeline-fixture.hlsl", source), "main", profile,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
