// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Executes custom pass sequences and checks borrowed native identity, subresources and abort behavior.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ShaderPassGpuTests
{
    private const string WindowsReason = "Native pass recording requires Windows D3D12.";

    private const string ComputeSource = """
                                         cbuffer PassConstants : register(b7, space2) { uint Stage; };
                                         RWByteAddressBuffer Values : register(u3, space5);
                                         [numthreads(4, 1, 1)]
                                         void main(uint3 thread : SV_DispatchThreadID)
                                         {
                                             uint offset = thread.x * 4;
                                             if (Stage == 0) Values.Store(offset, 42 + thread.x);
                                             else Values.Store(offset, Values.Load(offset) * 3 + thread.x);
                                         }
                                         """;

    /// <summary>Gets whether actual Windows native calls are available; native failures are not skipped.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Orders two dependent UAV dispatches, copies their results and restores the caller after declaration arrays are
    ///     mutated.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ChainedComputeUsesFrozenDeclarationsAndProducesFencedReadback()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var pipelines = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
                RootSignatureFlags.None,
                [
                    new RootParameter1(new RootConstants(7, 2, 1), ShaderVisibility.All),
                    new RootParameter1(RootParameterType.UnorderedAccessView,
                        new RootDescriptor1(3, 5, RootDescriptorFlags.DataVolatile), ShaderVisibility.All)
                ], [])),
            cancellationToken: TestContext.Current.CancellationToken);
        var pipeline = pipelines.CreateCompute(0, new ComputePipelineStateDescription
        {
            RootSignature = pipelines.RootSignature,
            ComputeShader = ShaderCompiler.CompileSource(new ShaderSource("passes.hlsl", ComputeSource), "main",
                "cs_5_1",
                cancellationToken: TestContext.Current.CancellationToken)
        }, TestContext.Current.CancellationToken);
        var output = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common,
            flags: ResourceFlags.AllowUnorderedAccess);
        var readback = CreateBuffer(fixture, HeapProperties.ReadbackHeapProperties, ResourceStates.CopyDest);
        ShaderPassResource[] declarations = [new(0, 0, ResourceStates.Common), new(1, 0, ResourceStates.CopyDest)];
        ShaderPassUse[] firstUse = [new(0, ResourceStates.UnorderedAccess)];
        ShaderPassUse[] secondUse = [new(0, ResourceStates.UnorderedAccess)];
        ShaderPassUse[] copyUse = [new(0, ResourceStates.CopySource), new(1, ResourceStates.CopyDest)];
        string[] dependency = ["seed"];
        ShaderPassDefinition[] passes =
        [
            new("seed", firstUse, []), new("accumulate", secondUse, dependency),
            new("copy", copyUse, ["accumulate"])
        ];
        var plan = new ShaderPassPlan(declarations, passes);
        Assert.Equal(2, plan.ResourceCount);
        declarations[0] = new ShaderPassResource(17, uint.MaxValue, ResourceStates.RenderTarget);
        firstUse[0] = new ShaderPassUse(91, ResourceStates.CopyDest);
        secondUse[0] = new ShaderPassUse(92, ResourceStates.CopyDest);
        copyUse[0] = new ShaderPassUse(93, ResourceStates.CopyDest);
        dependency[0] = "missing";
        passes[0] = new ShaderPassDefinition("changed", [], []);
        ShaderPassResourceBinding[] native = [new(output), new(readback)];
        var bindings = plan.Bind(native);
        native[0] = native[1];
        var observed = new List<string>();
        bindings.Record(fixture.Commands, observed, (commands, index, log) =>
        {
            Assert.Same(observed, log);
            log.Add(plan.GetPassName(index));
            if (index < 2)
            {
                commands.SetPipelineState(pipeline);
                commands.SetComputeRootSignature(pipelines.RootSignature);
                commands.SetComputeRoot32BitConstant(0, (uint)index, 0);
                commands.SetComputeRootUnorderedAccessView(1, output.GPUVirtualAddress);
                commands.Dispatch(1, 1, 1);
            }
            else
            {
                commands.CopyBufferRegion(readback, 0, output, 0, 16);
            }
        }, (commands, log) =>
        {
            Assert.Same(observed, log);
            commands.SetPipelineState(pipeline);
            commands.SetComputeRootSignature(pipelines.RootSignature);
            commands.SetComputeRoot32BitConstant(0, 0, 0);
            log.Add("restored");
        }, TestContext.Current.CancellationToken);
        string[] expectedOrder = ["seed", "accumulate", "copy", "restored"];
        Assert.Equal(expectedOrder, observed);
        fixture.ExecuteAndWait();
        var mapped = readback.Map<uint>(0, 4);
        try
        {
            uint[] expected = [126, 130, 134, 138];
            Assert.Equal(expected, mapped.ToArray());
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>
    ///     Transitions individual texture mips independently and reuses the plan after its successful baseline
    ///     restoration.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void DistinctMipCopiesPreserveBytesAcrossRepeatedRecording()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, 4, 4, 1, 2);
        var texture = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[2];
        var rows = new uint[2];
        var rowBytes = new ulong[2];
        fixture.Device.GetCopyableFootprints(description, 0, 2, 0, footprints, rows, rowBytes, out var byteCount);
        Assert.InRange(byteCount, 1UL, 4096UL);
        var upload = CreateBuffer(fixture, HeapProperties.UploadHeapProperties, ResourceStates.GenericRead, byteCount);
        var readback = CreateBuffer(fixture, HeapProperties.ReadbackHeapProperties, ResourceStates.CopyDest, byteCount);
        FillMipUpload(upload, footprints, rows, rowBytes, checked((int)byteCount));
        var textureBinding = new ShaderPassResourceBinding(texture);
        Assert.Equal(2u, textureBinding.SubresourceCount);
        var plan = new ShaderPassPlan(
            [
                new ShaderPassResource(0, 0, ResourceStates.CopyDest),
                new ShaderPassResource(0, 1, ResourceStates.CopyDest),
                new ShaderPassResource(1, 0, ResourceStates.GenericRead),
                new ShaderPassResource(2, 0, ResourceStates.CopyDest)
            ],
            [
                new ShaderPassDefinition("upload mip zero",
                    [new ShaderPassUse(0, ResourceStates.CopyDest), new ShaderPassUse(2, ResourceStates.GenericRead)],
                    []),
                new ShaderPassDefinition("copy mip zero",
                    [new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(3, ResourceStates.CopyDest)],
                    ["upload mip zero"]),
                new ShaderPassDefinition("upload mip one",
                    [new ShaderPassUse(1, ResourceStates.CopyDest), new ShaderPassUse(2, ResourceStates.GenericRead)],
                    ["copy mip zero"]),
                new ShaderPassDefinition("copy mip one",
                    [new ShaderPassUse(1, ResourceStates.CopySource), new ShaderPassUse(3, ResourceStates.CopyDest)],
                    ["upload mip one"])
            ]);
        Assert.Equal(3, plan.ResourceCount);
        var bindings = plan.Bind([
            textureBinding, new ShaderPassResourceBinding(upload), new ShaderPassResourceBinding(readback)
        ]);
        var order = new List<int>();
        for (var repetition = 0; repetition < 2; repetition++)
        {
            bindings.Record(fixture.Commands, order, (commands, index, log) =>
            {
                log.Add(index);
                var mip = checked((uint)(index / 2));
                if ((index & 1) == 0)
                {
                    commands.CopyTextureRegion(new TextureCopyLocation(texture, mip), 0, 0, 0,
                        new TextureCopyLocation(upload, footprints[mip]));
                }
                else
                {
                    commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[mip]), 0, 0, 0,
                        new TextureCopyLocation(texture, mip));
                }
            }, (_, log) => log.Add(4), TestContext.Current.CancellationToken);
        }

        int[] expectedOrder = [0, 1, 2, 3, 4, 0, 1, 2, 3, 4];
        Assert.Equal(expectedOrder, order);
        fixture.ExecuteAndWait();
        AssertMipReadback(readback, footprints, rows, rowBytes, checked((int)byteCount));
    }

    /// <summary>Rejects aliased COM wrappers as duplicate physical bindings and enforces actual native subresource bounds.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void AliasedPhysicalResourcesAndPastEndSubresourcesAreRejected()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var buffer = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common);
        using var alias = buffer.QueryInterface<ID3D12Resource>();
        Assert.NotSame(buffer, alias);
        var original = new ShaderPassResourceBinding(buffer);
        var repeated = new ShaderPassResourceBinding(alias);
        Assert.Equal(1u, original.SubresourceCount);
        var duplicate = new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common), new ShaderPassResource(1, 0, ResourceStates.Common)],
            [
                new ShaderPassDefinition("copy",
                    [new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(1, ResourceStates.CopySource)],
                    [])
            ]);
        Assert.Throws<ArgumentException>(() => duplicate.Bind([original, repeated]));
        var pastEnd = new ShaderPassPlan([new ShaderPassResource(0, 1, ResourceStates.Common)],
            [new ShaderPassDefinition("copy", [new ShaderPassUse(0, ResourceStates.CopySource)], [])]);
        Assert.Throws<ArgumentException>(() => pastEnd.Bind([original]));
        var valid = SinglePassPlan();
        Assert.Throws<ArgumentException>(() => valid.Bind([]));
        Assert.Throws<ArgumentException>(() => valid.Bind([original, repeated]));
        _ = valid.Bind([original]);
        Assert.NotEqual(IntPtr.Zero, buffer.NativePointer);
    }

    /// <summary>Rejects incompatible native buffer states before recording while retaining legal copy access.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ResourceFlagsAndDimensionsAreCheckedBeforeRecording()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var buffer = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common);
        var binding = new ShaderPassResourceBinding(buffer);
        ResourceStates[] unsupported =
        [
            ResourceStates.RenderTarget, ResourceStates.DepthRead,
            ResourceStates.DepthWrite, ResourceStates.UnorderedAccess, ResourceStates.ResolveSource,
            ResourceStates.ResolveDest
        ];
        foreach (var state in unsupported)
        {
            var plan = new ShaderPassPlan([new ShaderPassResource(0, 0, ResourceStates.Common)],
                [new ShaderPassDefinition("unsupported", [new ShaderPassUse(0, state)], [])]);
            Assert.Throws<ArgumentException>(() => plan.Bind([binding]));
        }

        _ = SinglePassPlan().Bind([binding]);
    }

    /// <summary>Detects disposal during wrapper creation, binding or later recording before callbacks borrow the resource.</summary>
    /// <param name="phase">Zero checks construction, one checks binding and two checks recording.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DisposedBorrowedResourceIsRejectedAtEachAdmission(int phase)
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var buffer = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common);
        var wrapper = phase > 0 ? new ShaderPassResourceBinding(buffer) : null;
        var bindings = phase > 1 ? SinglePassPlan().Bind([wrapper!]) : null;
        buffer.Dispose();
        if (phase == 0)
        {
            Assert.Throws<ObjectDisposedException>(() => new ShaderPassResourceBinding(buffer));
        }
        else if (phase == 1)
        {
            Assert.Throws<ObjectDisposedException>(() => SinglePassPlan().Bind([wrapper!]));
        }
        else
        {
            var called = new List<int>();
            Assert.Throws<ObjectDisposedException>(() => bindings!.Record(fixture.Commands, called,
                (_, index, log) => log.Add(index), (_, log) => log.Add(-1), TestContext.Current.CancellationToken));
            Assert.Empty(called);
        }
    }

    /// <summary>Rejects cross-device binding and recording before invoking application callbacks.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void HardwareBindingsCannotBeRecordedOrCombinedWithWarpDevice()
    {
        using var fixture = new ShaderPipelineGpuFixture();
        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter>();
        D3D12.D3D12CreateDevice(adapter, FeatureLevel.Level_11_0, out ID3D12Device? created).CheckError();
        using var warp = created ?? throw new InvalidOperationException("WARP did not return a device.");
        Assert.SkipWhen(fixture.Device.NativePointer == warp.NativePointer,
            "Cross-device admission requires a hardware adapter in addition to WARP.");
        var hardwareBuffer = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common);
        using var warpBuffer = warp.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(16), ResourceStates.Common);
        var hardwareBinding = new ShaderPassResourceBinding(hardwareBuffer);
        var mixed = new ShaderPassPlan(
            [new ShaderPassResource(0, 0, ResourceStates.Common), new ShaderPassResource(1, 0, ResourceStates.Common)],
            [
                new ShaderPassDefinition("copy",
                    [new ShaderPassUse(0, ResourceStates.CopySource), new ShaderPassUse(1, ResourceStates.CopySource)],
                    [])
            ]);
        Assert.Throws<ArgumentException>(() =>
            mixed.Bind([hardwareBinding, new ShaderPassResourceBinding(warpBuffer)]));
        var bindings = SinglePassPlan().Bind([hardwareBinding]);
        using var allocator = warp.CreateCommandAllocator<ID3D12CommandAllocator>(CommandListType.Direct);
        using var commands = warp.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Direct, allocator);
        var called = new List<int>();
        Assert.Throws<InvalidOperationException>(() => bindings.Record(commands, called,
            (_, index, log) => log.Add(index), (_, log) => log.Add(-1), TestContext.Current.CancellationToken));
        Assert.Empty(called);
    }

    /// <summary>Aborts before the next pass or restoration when cancellation or a callback failure invalidates the recording.</summary>
    /// <param name="failure">Zero cancels before recording, one during the first pass, two during the last, and three throws.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AbortedRecordingRunsNoLaterPassOrRestoration(int failure)
    {
        using var fixture = new ShaderPipelineGpuFixture();
        var buffer = CreateBuffer(fixture, HeapProperties.DefaultHeapProperties, ResourceStates.Common);
        var plan = new ShaderPassPlan([new ShaderPassResource(0, 0, ResourceStates.Common)],
        [
            new ShaderPassDefinition("first", [new ShaderPassUse(0, ResourceStates.CopySource)], []),
            new ShaderPassDefinition("last", [new ShaderPassUse(0, ResourceStates.CopySource)], ["first"])
        ]);
        var bindings = plan.Bind([new ShaderPassResourceBinding(buffer)]);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        if (failure == 0)
        {
            canceled.Cancel();
        }

        var called = new List<int>();
        var expected = new InvalidOperationException("Caller pass failed.");
        var actual = Record.Exception(() => bindings.Record(fixture.Commands, called, (_, index, log) =>
        {
            log.Add(index);
            if (failure == 3)
            {
                throw expected;
            }

            if (failure == 1 || (failure == 2 && index == 1))
            {
                canceled.Cancel();
            }
        }, (_, log) => log.Add(-1), canceled.Token));
        if (failure == 3)
        {
            Assert.Same(expected, actual);
        }
        else
        {
            Assert.Equal(canceled.Token, Assert.IsType<OperationCanceledException>(actual).CancellationToken);
        }

        int[] expectedOrder = failure switch { 0 => [], 2 => [0, 1], _ => [0] };
        Assert.Equal(expectedOrder, called);
        // Disposal discards this unsubmitted recorder; no failed prefix is sent to the GPU.
    }

    /// <summary>Creates a one-resource pass for identity and lifecycle checks without compiling shaders.</summary>
    /// <returns>A caller-ordered copy-source use restoring the original Common state.</returns>
    private static ShaderPassPlan SinglePassPlan()
    {
        return new ShaderPassPlan([new ShaderPassResource(0, 0, ResourceStates.Common)],
            [new ShaderPassDefinition("copy", [new ShaderPassUse(0, ResourceStates.CopySource)], [])]);
    }

    /// <summary>Allocates a bounded buffer and immediately transfers its lifetime to the GPU fixture.</summary>
    /// <param name="fixture">Owner retained until the submission has retired.</param>
    /// <param name="heap">The required default, upload or readback heap.</param>
    /// <param name="state">The initial state declared by the test plan.</param>
    /// <param name="bytes">The bounded allocation length.</param>
    /// <param name="flags">Optional unordered-access capability for compute output.</param>
    /// <returns>A borrowed buffer whose disposal belongs to the fixture.</returns>
    private static ID3D12Resource CreateBuffer(ShaderPipelineGpuFixture fixture, HeapProperties heap,
        ResourceStates state, ulong bytes = 16, ResourceFlags flags = ResourceFlags.None)
    {
        return fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(heap, HeapFlags.None,
            ResourceDescription.Buffer(bytes, flags), state));
    }

    /// <summary>Fills only meaningful mip bytes with distinct patterns while clearing driver-required row padding.</summary>
    /// <param name="upload">Borrowed mapped upload resource.</param>
    /// <param name="footprints">The driver's exact mip offsets and padded row pitches.</param>
    /// <param name="rows">The driver's row count per mip.</param>
    /// <param name="rowBytes">The meaningful byte count per row.</param>
    /// <param name="length">The bounded total mapped allocation.</param>
    private static void FillMipUpload(ID3D12Resource upload, PlacedSubresourceFootPrint[] footprints,
        uint[] rows, ulong[] rowBytes, int length)
    {
        var mapped = upload.Map<byte>(0, length);
        try
        {
            mapped.Clear();
            for (var mip = 0; mip < footprints.Length; mip++)
            for (uint row = 0; row < rows[mip]; row++)
            for (ulong column = 0; column < rowBytes[mip]; column++)
            {
                mapped[checked((int)(footprints[mip].Offset + row * footprints[mip].Footprint.RowPitch + column))] =
                    checked((byte)(10UL + (ulong)mip * 50 + row * 9UL + column));
            }
        }
        finally
        {
            upload.Unmap(0);
        }
    }

    /// <summary>Compares all meaningful bytes of both copied mips after the fixture has proven GPU completion.</summary>
    /// <param name="readback">Borrowed readback resource after fence retirement.</param>
    /// <param name="footprints">The same exact driver copy footprints used while recording.</param>
    /// <param name="rows">The driver's row count per mip.</param>
    /// <param name="rowBytes">The meaningful byte count per row.</param>
    /// <param name="length">The bounded mapped allocation.</param>
    private static void AssertMipReadback(ID3D12Resource readback, PlacedSubresourceFootPrint[] footprints,
        uint[] rows, ulong[] rowBytes, int length)
    {
        var mapped = readback.Map<byte>(0, length);
        try
        {
            for (var mip = 0; mip < footprints.Length; mip++)
            for (uint row = 0; row < rows[mip]; row++)
            for (ulong column = 0; column < rowBytes[mip]; column++)
            {
                Assert.Equal(checked((byte)(10UL + (ulong)mip * 50 + row * 9UL + column)),
                    mapped[checked((int)(footprints[mip].Offset + row * footprints[mip].Footprint.RowPitch + column))]);
            }
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }
}
