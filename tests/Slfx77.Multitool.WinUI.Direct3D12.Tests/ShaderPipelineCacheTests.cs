// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks dynamic pipeline publication and ownership without recording or submitting GPU work.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderPipelineCacheTests
{
    private const string WindowsReason = "Native pipeline cache tests require Windows D3D12 and D3DCompiler.";

    private const string ComputeSource = """
                                         RWByteAddressBuffer Output : register(u0);
                                         [numthreads(1, 1, 1)]
                                         void main(uint3 id : SV_DispatchThreadID) { Output.Store(0, id.x); }
                                         """;

    private const string VertexSource = """
                                        float4 main(uint id : SV_VertexID) : SV_Position
                                        { return float4((id & 1) * 2.0 - 1.0, (id >> 1) * 2.0 - 1.0, 0.5, 1.0); }
                                        """;

    /// <summary>Whether the native fixture can execute; device failures on Windows remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>A missing device is rejected without reaching any platform entry point.</summary>
    [Fact]
    public void NullDeviceIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ShaderPipelineCache<string>(null!, null!));
    }

    /// <summary>Construction is managed-only and can precede root initialization without retaining a dependent family.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void EmptyCacheAcquiresNoNativeDependency()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Assert.Throws<ArgumentNullException>(() => new ShaderPipelineCache<string>(device, null!));
        using var cache = new ShaderPipelineCache<string>(device, root);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
        Assert.False(cache.TryGet("missing", out var missing));
        Assert.Null(missing);
        root.Dispose();
        cache.Clear();
        cache.Dispose();
        cache.Dispose();
        using var fence = device.CreateFence<ID3D12Fence>();
        Assert.NotEqual(IntPtr.Zero, fence.NativePointer);
    }

    /// <summary>
    ///     Case-equivalent keys reuse the exact handle without calling the factory; graphics and compute stay
    ///     independent.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void HitsPreserveIdentityAndDistinctRoutes()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<string>(device, root, StringComparer.OrdinalIgnoreCase);
        var compute = cache.GetOrCreate("compute", Compile(ComputeSource, "cs_5_1"), CreateCompute,
            TestContext.Current.CancellationToken);
        var repeated = cache.GetOrCreate("COMPUTE", 0,
            static (_, _) => throw new InvalidOperationException("A hit must not invoke its factory."),
            TestContext.Current.CancellationToken);
        Assert.Same(compute, repeated);
        Assert.True(cache.TryGet("Compute", out var found));
        Assert.Same(compute, found);
        var graphics = cache.GetOrCreate("graphics", Compile(VertexSource, "vs_5_1"), CreateGraphics,
            TestContext.Current.CancellationToken);
        Assert.NotSame(compute, graphics);
        Assert.Equal(2, cache.Count);
        Assert.Equal(2, cache.RetainedEntryCount);
        Assert.False(cache.TryGet("absent", out _));
    }

    /// <summary>Clear releases old pipelines, preserves the borrowed root/device and permits a fresh family for the same key.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ClearReleasesAndRecreatesWhileDisposeRemainsFinal()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var shader = Compile(ComputeSource, "cs_5_1");
        var first = cache.GetOrCreate(17, shader, CreateCompute, TestContext.Current.CancellationToken);
        var borrowedRoot = root.RootSignature;
        cache.Clear();
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
        Assert.Equal(IntPtr.Zero, first.NativePointer);
        Assert.NotEqual(IntPtr.Zero, borrowedRoot.NativePointer);
        Assert.False(cache.TryGet(17, out _));
        var second = cache.GetOrCreate(17, shader, CreateCompute, TestContext.Current.CancellationToken);
        Assert.NotSame(first, second);
        cache.Dispose();
        cache.Dispose();
        Assert.Equal(IntPtr.Zero, second.NativePointer);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
        Assert.Throws<ObjectDisposedException>(() => cache.TryGet(17, out _));
        Assert.Throws<ObjectDisposedException>(() =>
            cache.GetOrCreate(17, shader, CreateCompute, TestContext.Current.CancellationToken));
        Assert.Throws<ObjectDisposedException>(cache.Clear);
        Assert.NotEqual(IntPtr.Zero, borrowedRoot.NativePointer);
    }

    /// <summary>The borrowed root cannot release before cache children; existing hits survive failed early parent disposal.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void RootRemainsRetainedUntilChildrenRelease()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var shader = Compile(ComputeSource, "cs_5_1");
        var signature = root.RootSignature;
        var pipeline = cache.GetOrCreate(1, shader, CreateCompute, TestContext.Current.CancellationToken);
        Assert.Throws<AggregateException>(root.Dispose);
        Assert.NotEqual(IntPtr.Zero, signature.NativePointer);
        Assert.True(cache.TryGet(1, out var found));
        Assert.Same(pipeline, found);
        Assert.Throws<ObjectDisposedException>(() =>
            cache.GetOrCreate(2, shader, CreateCompute, TestContext.Current.CancellationToken));
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        cache.Clear();
        root.Dispose();
        Assert.Equal(IntPtr.Zero, signature.NativePointer);
    }

    /// <summary>
    ///     Cancellation is checked before both hits and misses without invoking a callback or changing retained
    ///     ownership.
    /// </summary>
    /// <param name="key">The existing key or a new key whose lookup is canceled before execution.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(1)]
    [InlineData(2)]
    public void PreCanceledLookupPreservesExistingEntry(int key)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var pipeline = cache.GetOrCreate(1, Compile(ComputeSource, "cs_5_1"), CreateCompute,
            TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => cache.GetOrCreate(key, 0,
            static (_, _) => throw new InvalidOperationException("Canceled lookup must not create."), canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        Assert.True(cache.TryGet(1, out var retained));
        Assert.Same(pipeline, retained);
    }

    /// <summary>
    ///     A cancellation raised by the factory prevents publication and releases only its newly created, unsubmitted
    ///     pipeline.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CancellationAfterCreationRetiresOnlyTheUnusedEntry()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var shader = Compile(ComputeSource, "cs_5_1");
        var existing = cache.GetOrCreate(1, shader, CreateCompute, TestContext.Current.CancellationToken);
        using var canceled = new CancellationTokenSource();
        ID3D12PipelineState? unpublished = null;
        var error = Assert.Throws<OperationCanceledException>(() => cache.GetOrCreate(2, shader, (code, family) =>
        {
            unpublished = CreateCompute(code, family);
            canceled.Cancel();
            return unpublished;
        }, canceled.Token));
        Assert.Equal(canceled.Token, error.CancellationToken);
        Assert.NotNull(unpublished);
        Assert.Equal(IntPtr.Zero, unpublished.NativePointer);
        Assert.NotEqual(IntPtr.Zero, existing.NativePointer);
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        Assert.False(cache.TryGet(2, out _));
        Assert.NotNull(cache.GetOrCreate(2, shader, CreateCompute, TestContext.Current.CancellationToken));
    }

    /// <summary>Callback failures before or after native creation leave the key retryable without affecting existing entries.</summary>
    /// <param name="allocate">Whether the failing callback creates a native slot before throwing.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedCallbackReleasesOnlyItsOwnFamily(bool allocate)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var shader = Compile(ComputeSource, "cs_5_1");
        var existing = cache.GetOrCreate(1, shader, CreateCompute, TestContext.Current.CancellationToken);
        var failure = new InvalidDataException("The caller's pipeline declaration failed.");
        ID3D12PipelineState? unused = null;
        var error = Assert.Throws<InvalidDataException>(() => cache.GetOrCreate(2, shader, (code, family) =>
        {
            Assert.Equal(2, cache.RetainedEntryCount);
            Assert.Equal(1, cache.Count);
            Assert.Equal(1, family.Capacity);
            Assert.Same(root.RootSignature, family.RootSignature);
            if (allocate)
            {
                unused = CreateCompute(code, family);
            }

            throw failure;
        }, TestContext.Current.CancellationToken));
        Assert.Same(failure, error);
        if (unused is not null)
        {
            Assert.Equal(IntPtr.Zero, unused.NativePointer);
        }

        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        Assert.NotEqual(IntPtr.Zero, existing.NativePointer);
        Assert.NotNull(cache.GetOrCreate(2, shader, CreateCompute, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     A foreign native result is never published or disposed by the cache, even if its callback created a different
    ///     owned slot.
    /// </summary>
    /// <param name="allocateOwned">Whether slot zero was actually created before returning a foreign handle.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void ForeignOrUnpublishedResultCannotTransferOwnership(bool allocateOwned)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var foreign = new ShaderPipelineResources(device, 1);
        foreign.InitializeSharedRoot(root, TestContext.Current.CancellationToken);
        var shader = Compile(ComputeSource, "cs_5_1");
        var foreignPipeline = CreateCompute(shader, foreign);
        using var cache = new ShaderPipelineCache<int>(device, root);
        ID3D12PipelineState? unused = null;
        Assert.Throws<InvalidOperationException>(() => cache.GetOrCreate(1, shader, (code, family) =>
        {
            if (allocateOwned)
            {
                unused = CreateCompute(code, family);
            }

            return foreignPipeline;
        }, TestContext.Current.CancellationToken));
        if (unused is not null)
        {
            Assert.Equal(IntPtr.Zero, unused.NativePointer);
        }

        Assert.NotEqual(IntPtr.Zero, foreignPipeline.NativePointer);
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
        Assert.False(cache.TryGet(1, out _));
    }

    /// <summary>A callback cannot publish an already released pipeline or a result from a family it disposed itself.</summary>
    /// <param name="disposeFamily">Whether to release the family rather than violating the borrowed-handle contract directly.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void StaleCallbackResultIsRejected(bool disposeFamily)
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        Assert.ThrowsAny<InvalidOperationException>(() => cache.GetOrCreate(1, Compile(ComputeSource, "cs_5_1"),
            (code, family) =>
            {
                var pipeline = CreateCompute(code, family);
                if (disposeFamily)
                {
                    family.Dispose();
                }
                else
                {
                    pipeline.Dispose();
                }

                return pipeline;
            }, TestContext.Current.CancellationToken));
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
    }

    /// <summary>Null callback results cannot create a published key or leave an unused root dependency behind.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MissingPublishedSlotIsRejected()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<string>(device, root);
        Assert.Throws<ArgumentNullException>(() => cache.TryGet(null!, out _));
        Assert.Throws<ArgumentNullException>(() =>
            cache.GetOrCreate("key", 0, null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            cache.GetOrCreate(null!, 0, static (_, _) => null!, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() =>
            cache.GetOrCreate("key", 0, static (_, _) => null!, TestContext.Current.CancellationToken));
        Assert.Equal(0, cache.Count);
        Assert.Equal(0, cache.RetainedEntryCount);
        root.Dispose();
    }

    /// <summary>Recursive callbacks cannot clear, dispose, look up, or allocate through a partly initialized cache.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ReentrantMutationIsRejectedBeforeChangingOwnership()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var pipeline = cache.GetOrCreate(1, Compile(ComputeSource, "cs_5_1"), (code, family) =>
        {
            Assert.Throws<InvalidOperationException>(cache.Clear);
            Assert.Throws<InvalidOperationException>(cache.Dispose);
            Assert.Throws<InvalidOperationException>(() => cache.TryGet(1, out _));
            Assert.Throws<InvalidOperationException>(() =>
                cache.GetOrCreate(2, code, CreateCompute, TestContext.Current.CancellationToken));
            return CreateCompute(code, family);
        }, TestContext.Current.CancellationToken);
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        Assert.True(cache.TryGet(1, out var found));
        Assert.Same(pipeline, found);
    }

    /// <summary>Foreign-thread operations fail before lookup or mutation, leaving native ownership on the creating thread.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CrossThreadAccessCannotChangeOwnership()
    {
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var root = new ShaderPipelineResources(device, 0);
        Initialize(root);
        using var cache = new ShaderPipelineCache<int>(device, root);
        var shader = Compile(ComputeSource, "cs_5_1");
        var pipeline = cache.GetOrCreate(1, shader, CreateCompute, TestContext.Current.CancellationToken);
        var failures = new Exception?[6];
        var worker = new Thread(() =>
        {
            failures[0] = Record.Exception(() => { _ = cache.Count; });
            failures[1] = Record.Exception(() => { _ = cache.RetainedEntryCount; });
            failures[2] = Record.Exception(() => cache.TryGet(1, out _));
            failures[3] = Record.Exception(() =>
                cache.GetOrCreate(2, shader, CreateCompute, TestContext.Current.CancellationToken));
            failures[4] = Record.Exception(cache.Clear);
            failures[5] = Record.Exception(cache.Dispose);
        });
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)));
        Assert.All(failures, failure => Assert.IsType<InvalidOperationException>(failure));
        Assert.Equal(1, cache.Count);
        Assert.Equal(1, cache.RetainedEntryCount);
        Assert.True(cache.TryGet(1, out var found));
        Assert.Same(pipeline, found);
        Assert.NotEqual(IntPtr.Zero, pipeline.NativePointer);
    }

    /// <summary>Initializes a root UAV used by compute while remaining valid for an unrelated depth-only graphics pipeline.</summary>
    /// <param name="root">The retained direct owner of this fixture's root signature.</param>
    private static void Initialize(ShaderPipelineResources root)
    {
        root.Initialize(
            new VersionedRootSignatureDescription(new RootSignatureDescription1(RootSignatureFlags.None,
            [
                new RootParameter1(RootParameterType.UnorderedAccessView,
                    new RootDescriptor1(0, 0, RootDescriptorFlags.DataVolatile), ShaderVisibility.All)
            ], [])),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Creates slot zero using caller-owned shader bytes and the family's exact borrowed root.</summary>
    /// <param name="shader">Compiled compute bytecode retained for the synchronous native call.</param>
    /// <param name="family">The capacity-one family supplied by the cache.</param>
    /// <returns>The exact published native wrapper.</returns>
    private static ID3D12PipelineState CreateCompute(byte[] shader, ShaderPipelineResources family)
    {
        return family.CreateCompute(0,
            new ComputePipelineStateDescription { RootSignature = family.RootSignature, ComputeShader = shader },
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates a depth-only graphics route without depending on the scene renderer's shaders or ABI.</summary>
    /// <param name="shader">Compiled vertex bytecode using vertex IDs and no input layout.</param>
    /// <param name="family">The capacity-one dependent family retaining this route.</param>
    /// <returns>The exact published graphics pipeline wrapper.</returns>
    private static ID3D12PipelineState CreateGraphics(byte[] shader, ShaderPipelineResources family)
    {
        return family.CreateGraphics(0,
            new GraphicsPipelineStateDescription
            {
                RootSignature = family.RootSignature,
                VertexShader = shader,
                RasterizerState = new RasterizerDescription
                {
                    FillMode = FillMode.Solid, CullMode = CullMode.None,
                    FrontCounterClockwise = false, DepthClipEnable = true
                },
                BlendState = BlendDescription.Opaque,
                DepthStencilState = new DepthStencilDescription
                {
                    DepthEnable = true, DepthWriteMask = DepthWriteMask.All,
                    DepthFunc = ComparisonFunction.LessEqual, StencilEnable = false
                },
                InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
                PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
                RenderTargetFormats = Array.Empty<Format>(),
                DepthStencilFormat = Format.D32_Float,
                SampleDescription = new SampleDescription(1, 0),
                SampleMask = uint.MaxValue
            }, TestContext.Current.CancellationToken);
    }

    /// <summary>Compiles tiny caller-defined fixture stages only when native Windows cases execute.</summary>
    /// <param name="source">Complete compute or vertex shader source.</param>
    /// <param name="profile">The requested shader model.</param>
    /// <returns>Owned bytecode supplied synchronously to pipeline creation.</returns>
    private static byte[] Compile(string source, string profile)
    {
        return ShaderCompiler.CompileSource(
            new ShaderSource("pipeline-cache-fixture.hlsl", source), "main", profile,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
