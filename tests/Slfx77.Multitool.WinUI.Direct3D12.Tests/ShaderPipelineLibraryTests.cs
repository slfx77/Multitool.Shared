// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Proves that pipeline owners on one device reuse each other's objects and that the device owner releases them.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderPipelineLibraryTests
{
    private const string WindowsReason = "Pipeline library tests require Windows D3D12 and D3DCompiler.";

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

    /// <summary>A library needs a device.</summary>
    [Fact]
    public void NullDeviceIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ShaderPipelineLibrary(null!));
    }

    /// <summary>A later owner receives the exact root and pipeline an earlier, already disposed owner created.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void LaterOwnerReusesTheObjectsOfAnEarlierOwner()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        ID3D12RootSignature root;
        ID3D12PipelineState pipeline;
        using (var earlier = new ShaderPipelineResources(device, 1, library))
        {
            earlier.Initialize(GraphicsRoot(), cancellationToken: token);
            root = earlier.RootSignature;
            pipeline = earlier.CreateGraphics(0, GraphicsDescription(root, CullMode.None), token);
        }

        Assert.NotEqual(IntPtr.Zero, root.NativePointer);
        Assert.NotEqual(IntPtr.Zero, pipeline.NativePointer);
        using var later = new ShaderPipelineResources(device, 1, library);
        later.Initialize(GraphicsRoot(), cancellationToken: token);
        Assert.Same(root, later.RootSignature);
        Assert.Same(pipeline, later.CreateGraphics(0, GraphicsDescription(later.RootSignature, CullMode.None), token));
        Assert.Same(pipeline, later.GetPipeline(0));
        Assert.Equal(1, library.RootSignatureCount);
        Assert.Equal(1, library.PipelineCount);
        var statistics = library.Statistics;
        Assert.Equal(1, statistics.RootSignatures);
        Assert.Equal(1, statistics.Pipelines);
        Assert.Equal(1, statistics.RootSignatureHits);
        Assert.Equal(1, statistics.PipelineHits);
        Assert.True(statistics.ContentBytes > 0);
    }

    /// <summary>Different descriptions on one root give different pipelines, each reused by slot in a later owner.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void DifferentDescriptionsKeepDifferentPipelines()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        using var first = new ShaderPipelineResources(device, 2, library);
        first.Initialize(GraphicsRoot(), cancellationToken: token);
        var unculled = first.CreateGraphics(0, GraphicsDescription(first.RootSignature, CullMode.None), token);
        var culled = first.CreateGraphics(1, GraphicsDescription(first.RootSignature, CullMode.Back), token);
        Assert.NotSame(unculled, culled);
        using var second = new ShaderPipelineResources(device, 2, library);
        second.Initialize(GraphicsRoot(), cancellationToken: token);
        Assert.Same(culled, second.CreateGraphics(0, GraphicsDescription(second.RootSignature, CullMode.Back), token));
        Assert.Same(unculled,
            second.CreateGraphics(1, GraphicsDescription(second.RootSignature, CullMode.None), token));
        Assert.Equal(2, library.PipelineCount);
    }

    /// <summary>Compute pipelines are reused the same way.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ComputePipelinesAreReused()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        using var first = new ShaderPipelineResources(device, 1, library);
        using var second = new ShaderPipelineResources(device, 1, library);
        first.Initialize(ComputeRoot(), cancellationToken: token);
        second.Initialize(ComputeRoot(), cancellationToken: token);
        Assert.Same(first.RootSignature, second.RootSignature);
        var pipeline = first.CreateCompute(0, ComputeDescription(first.RootSignature), token);
        Assert.Same(pipeline, second.CreateCompute(0, ComputeDescription(second.RootSignature), token));
        Assert.Equal(1, library.PipelineCount);
    }

    /// <summary>Disposing the library releases what it kept and refuses later lookups.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void LibraryDisposalReleasesKeptObjectsAndRefusesLookup()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        ID3D12RootSignature root;
        ID3D12PipelineState pipeline;
        using (var owner = new ShaderPipelineResources(device, 1, library))
        {
            owner.Initialize(GraphicsRoot(), cancellationToken: token);
            root = owner.RootSignature;
            pipeline = owner.CreateGraphics(0, GraphicsDescription(root, CullMode.None), token);
        }

        library.Dispose();
        Assert.Equal(IntPtr.Zero, pipeline.NativePointer);
        Assert.Equal(IntPtr.Zero, root.NativePointer);
        Assert.Equal(0, library.RootSignatureCount);
        Assert.Equal(0, library.PipelineCount);
        Assert.Equal(new ShaderPipelineLibraryStatistics(0, 0, 0, 0, 0), library.Statistics);
        library.Dispose();
        using var late = new ShaderPipelineResources(device, 1, library);
        Assert.Throws<ObjectDisposedException>(() => late.Initialize(GraphicsRoot(), cancellationToken: token));
    }

    /// <summary>An owner without a library still creates and releases its own objects.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void OwnerWithoutLibraryReleasesItsOwnObjects()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var owner = new ShaderPipelineResources(device, 1, null);
        owner.Initialize(GraphicsRoot(), cancellationToken: token);
        var root = owner.RootSignature;
        var pipeline = owner.CreateGraphics(0, GraphicsDescription(root, CullMode.None), token);
        owner.Dispose();
        Assert.Equal(IntPtr.Zero, pipeline.NativePointer);
        Assert.Equal(IntPtr.Zero, root.NativePointer);
    }

    /// <summary>A pipeline on a root the library did not create stays owned and released by its family.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void PipelineOnForeignRootStaysWithItsFamily()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        using var parent = new ShaderPipelineResources(device, 0);
        parent.Initialize(GraphicsRoot(), cancellationToken: token);
        using var child = new ShaderPipelineResources(device, 1, library);
        child.InitializeSharedRoot(parent, token);
        var pipeline = child.CreateGraphics(0, GraphicsDescription(child.RootSignature, CullMode.None), token);
        Assert.Equal(0, library.RootSignatureCount);
        Assert.Equal(0, library.PipelineCount);
        child.Dispose();
        Assert.Equal(IntPtr.Zero, pipeline.NativePointer);
    }

    /// <summary>A description carrying a cached pipeline blob is never kept, and nothing is created for it.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void DescriptionWithCachedBlobIsNotKept()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        using var owner = new ShaderPipelineResources(device, 0, library);
        owner.Initialize(GraphicsRoot(), cancellationToken: token);
        var description = GraphicsDescription(owner.RootSignature, CullMode.None);
        description.CachedPSO = new CachedPipelineState { CachedBlob = new IntPtr(1) };
        Assert.False(library.TryGetOrCreateGraphics(description, out var pipeline));
        Assert.Null(pipeline);
        Assert.Equal(0, library.PipelineCount);
    }

    /// <summary>A library belongs to one exact device object; an owner on another device object refuses it.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void LibraryOfAnotherDeviceObjectIsRejected()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var other = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        Assert.Throws<ArgumentException>(() => new ShaderPipelineResources(other, 1, library));
    }

    /// <summary>The library is used only on the thread that created it, except for its statistics.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void LibraryRefusesAnotherThreadButItsStatistics()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        using var owner = new ShaderPipelineResources(device, 1, library);
        owner.Initialize(GraphicsRoot(), cancellationToken: token);
        owner.CreateGraphics(0, GraphicsDescription(owner.RootSignature, CullMode.None), token);
        Exception? failure = null;
        ShaderPipelineLibraryStatistics observed = default;
        var other = new Thread(() =>
        {
            failure = Record.Exception(() => library.PipelineCount);
            observed = library.Statistics;
        });
        other.Start();
        other.Join();
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Equal(1, library.PipelineCount);
        Assert.Equal(library.Statistics, observed);
        Assert.Equal(1, observed.Pipelines);
        Assert.Equal(1, observed.RootSignatures);
        Assert.Equal(0, observed.PipelineHits);
    }

    /// <summary>Declares b7/space2 constants for the graphics fixture.</summary>
    /// <returns>The root layout.</returns>
    private static VersionedRootSignatureDescription GraphicsRoot()
    {
        return new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [new RootParameter1(new RootConstants(7, 2, 1), ShaderVisibility.All)], []));
    }

    /// <summary>Declares b7/space2 constants and a root UAV at u3/space5 for the compute fixture.</summary>
    /// <returns>The root layout.</returns>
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

    /// <summary>Creates a vertex-ID wireframe pipeline with an unsigned integer color target, built anew each call.</summary>
    /// <param name="root">The owner's root signature.</param>
    /// <param name="cullMode">The one field the tests vary.</param>
    /// <returns>A complete description with freshly compiled shader arrays.</returns>
    private static GraphicsPipelineStateDescription GraphicsDescription(ID3D12RootSignature root, CullMode cullMode)
    {
        var blend = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        blend.RenderTarget[0] = new RenderTargetBlendDescription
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
        return new GraphicsPipelineStateDescription
        {
            RootSignature = root,
            VertexShader = Compile(VertexSource, "vs_5_1"),
            PixelShader = Compile(PixelSource, "ps_5_1"),
            BlendState = blend,
            RasterizerState = new RasterizerDescription
            {
                FillMode = FillMode.Wireframe,
                CullMode = cullMode,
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

    /// <summary>Creates the compute description, built anew each call.</summary>
    /// <param name="root">The owner's root signature.</param>
    /// <returns>A complete compute description.</returns>
    private static ComputePipelineStateDescription ComputeDescription(ID3D12RootSignature root)
    {
        return new ComputePipelineStateDescription
        {
            RootSignature = root,
            ComputeShader = Compile(ComputeSource, "cs_5_1")
        };
    }

    /// <summary>Compiles fixture HLSL through the shared compiler with test cancellation.</summary>
    /// <param name="source">The complete stage source.</param>
    /// <param name="profile">The shader model.</param>
    /// <returns>Caller-owned bytecode.</returns>
    private static byte[] Compile(string source, string profile)
    {
        return ShaderCompiler.CompileSource(new ShaderSource("library-fixture.hlsl", source), "main", profile,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
