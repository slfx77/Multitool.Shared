// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins how an adoption's counts come from the process shader cache and the device's pipeline library.</summary>
/// <remarks>
///     Other test classes may compile shaders at the same time, so process-wide counts are checked only as bounds. Near
///     miss: reading the library's kept counts without subtracting the earlier reading would report the first owner's
///     pipeline again for the second.
/// </remarks>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class NativeSceneResourceCountsTests
{
    private const string WindowsReason = "Pipeline library counts require Windows D3D12 and D3DCompiler.";

    private const string ComputeSource = """
                                         RWByteAddressBuffer Output : register(u3, space5);
                                         [numthreads(1, 1, 1)]
                                         void main(uint3 thread : SV_DispatchThreadID)
                                         {
                                             Output.Store(thread.x * 4, 29);
                                         }
                                         """;

    /// <summary>Gets whether native Windows calls can execute; actual device failures are test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>The difference of two readings is each count's growth, and a count that fell is reported as zero.</summary>
    [Fact]
    public void SinceSubtractsEachCountAndNeverGoesBelowZero()
    {
        var earlier = new NativeSceneResourceCounts(10, 20, 5, 7);
        Assert.Equal(new NativeSceneResourceCounts(2, 3, 1, 4),
            new NativeSceneResourceCounts(12, 23, 6, 11).Since(earlier));
        Assert.Equal(new NativeSceneResourceCounts(0, 0, 0, 0),
            new NativeSceneResourceCounts(9, 20, 0, 0).Since(earlier));
    }

    /// <summary>A reading without a library counts no pipelines and takes the process shader counts of that moment.</summary>
    [Fact]
    public void AReadingWithoutALibraryCountsNoPipelines()
    {
        var before = ShaderCompiler.CacheStatistics;
        var counts = NativeSceneResourceCounts.Read(null);
        var after = ShaderCompiler.CacheStatistics;
        Assert.Equal(0, counts.PipelinesCreated);
        Assert.Equal(0, counts.PipelinesReused);
        Assert.InRange(counts.ShaderCompilations, before.Compilations, after.Compilations);
        Assert.InRange(counts.ShaderCacheHits, before.Hits, after.Hits);
    }

    /// <summary>
    ///     The first owner on a device creates its pipeline and the second reuses it, as a cold and a warm scene adoption
    ///     do; the second owner's shaders come from the process cache.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ASecondOwnerOnTheDeviceReusesWithoutCreating()
    {
        var token = TestContext.Current.CancellationToken;
        using var device = ShaderPipelineGpuFixture.CreateDevice();
        using var library = new ShaderPipelineLibrary(device);
        var start = NativeSceneResourceCounts.Read(library);
        using (var first = new ShaderPipelineResources(device, 1, library))
        {
            first.Initialize(Root(), cancellationToken: token);
            first.CreateCompute(0, Description(first.RootSignature, token), token);
        }

        var cold = NativeSceneResourceCounts.Read(library).Since(start);
        var middle = NativeSceneResourceCounts.Read(library);
        using var second = new ShaderPipelineResources(device, 1, library);
        second.Initialize(Root(), cancellationToken: token);
        second.CreateCompute(0, Description(second.RootSignature, token), token);
        var warm = NativeSceneResourceCounts.Read(library).Since(middle);

        Assert.Equal(1, cold.PipelinesCreated);
        Assert.Equal(0, cold.PipelinesReused);
        Assert.Equal(0, warm.PipelinesCreated);
        Assert.Equal(1, warm.PipelinesReused);
        Assert.True(warm.ShaderCacheHits >= 1);
    }

    /// <summary>Declares the root UAV at u3/space5 the fixture writes.</summary>
    /// <returns>The root layout.</returns>
    private static VersionedRootSignatureDescription Root()
    {
        return new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [
                new RootParameter1(RootParameterType.UnorderedAccessView,
                    new RootDescriptor1(3, 5, RootDescriptorFlags.DataVolatile), ShaderVisibility.All)
            ], []));
    }

    /// <summary>Compiles the fixture through the shared compiler, as a scene owner does on each adoption.</summary>
    /// <param name="root">The owner's root signature.</param>
    /// <param name="token">The test's cancellation.</param>
    /// <returns>A complete compute description.</returns>
    private static ComputePipelineStateDescription Description(ID3D12RootSignature root, CancellationToken token)
    {
        return new ComputePipelineStateDescription
        {
            RootSignature = root,
            ComputeShader = ShaderCompiler.CompileSource(new ShaderSource("resource-counts-fixture.hlsl",
                ComputeSource), "main", "cs_5_1", cancellationToken: token)
        };
    }
}
