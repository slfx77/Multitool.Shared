// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Executes the production alpha partition in a fenced native color/depth fixture with deliberately adverse
///     triangle order.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class SceneBlendFragmentGpuTests
{
    private const string WindowsReason =
        "The production scene alpha regression requires Windows D3D12 and D3DCompiler.";

    private const string Wrapper = """

                                   PixelInput AlphaRegressionVS(uint vertex : SV_VertexID)
                                   {
                                       float2 uv = float2((vertex << 1) & 2, vertex & 2);
                                       VertexInput input = (VertexInput)0;
                                       input.Position = float3(uv * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f), Maps.x);
                                       input.Color = BaseColor;
                                       PixelInput output = VSMain(input);
                                       // Same screen triangle, unequal clip W: exercise actual perspective color interpolation.
                                       output.Position *= vertex == 0 ? 1.371f : (vertex == 1 ? 2.123f : 0.819f);
                                       return output;
                                   }
                                   float4 AlphaRegressionPS(PixelInput input) : SV_Target
                                   {
                                       float4 surface = Maps.y == 1.0f ? InterpolatedVertexColor(input) : BaseColor;
                                       ApplySurfaceAlpha(surface);
                                       return surface;
                                   }
                                   """;

    /// <summary>Reports whether native calls are available; Windows device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Opaque rear faces cannot overwrite the front, and a later opaque replay cannot erase a nearer soft fragment.</summary>
    /// <param name="frontAlpha">The exact effective alpha of the nearer red fragment.</param>
    /// <param name="interpolate">Exercises production vertex interpolation instead of supplying an exact uniform surface.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(1f, false)]
    [InlineData(.5f, false)]
    [InlineData(0f, false)]
    [InlineData(.99999994f, false)]
    [InlineData(1f, true)]
    [InlineData(.5f, true)]
    [InlineData(0f, true)]
    [InlineData(.99999994f, true)]
    [InlineData(.0000000149011612f, true)]
    public void ComplementaryPassesRetainFrontCoverage(float frontAlpha, bool interpolate)
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(true);
        var pipelines = fixture.Own(new ShaderPipelineResources(fixture.Device, 2));
        pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
                RootSignatureFlags.None,
                [new RootParameter1(new RootConstants(0, 0, SceneShaderConstants.DwordCount), ShaderVisibility.All)],
                [])),
            cancellationToken: token);
        var source = ProductionSource();
        var vertex = ShaderCompiler.CompileSource(source, "AlphaRegressionVS", "vs_5_1", cancellationToken: token);
        var pixel = ShaderCompiler.CompileSource(source, "AlphaRegressionPS", "ps_5_1", cancellationToken: token);
        var opaque = pipelines.CreateGraphics(0, Description(pipelines.RootSignature, vertex, pixel, false), token);
        var soft = pipelines.CreateGraphics(1, Description(pipelines.RootSignature, vertex, pixel, true), token);

        var colorDescription = ResourceDescription.Texture2D(Format.R32G32B32A32_Float, 4, 4,
            1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
        var color = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, ResourceStates.RenderTarget));
        var depth = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties,
            HeapFlags.None,
            ResourceDescription.Texture2D(Format.D32_Float, 4, 4, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil),
            ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1f)));
        var colorHeap = fixture.Own(fixture.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(
            new DescriptorHeapDescription
                { Type = DescriptorHeapType.RenderTargetView, DescriptorCount = 1 }));
        var depthHeap = fixture.Own(fixture.Device.CreateDescriptorHeap<ID3D12DescriptorHeap>(
            new DescriptorHeapDescription
                { Type = DescriptorHeapType.DepthStencilView, DescriptorCount = 1 }));
        var colorHandle = colorHeap.GetCPUDescriptorHandleForHeapStart();
        var depthHandle = depthHeap.GetCPUDescriptorHandleForHeapStart();
        fixture.Device.CreateRenderTargetView(color, null, colorHandle);
        fixture.Device.CreateDepthStencilView(depth, new DepthStencilViewDescription
            { Format = Format.D32_Float, ViewDimension = DepthStencilViewDimension.Texture2D }, depthHandle);
        var commands = fixture.Commands;
        commands.SetGraphicsRootSignature(pipelines.RootSignature);
        for (uint lane = 0; lane < SceneShaderConstants.DwordCount; lane++)
        {
            commands.SetGraphicsRoot32BitConstant(0, 0, lane);
        }

        for (uint lane = 0; lane < 16; lane += 5)
        {
            commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(1), lane);
        }

        commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(interpolate ? 1 : 0), 33);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.RSSetViewport(new Viewport(0, 0, 4, 4, 0, 1));
        commands.RSSetScissorRect(4, 4);
        commands.OMSetRenderTargets(colorHandle, depthHandle);
        commands.ClearRenderTargetView(colorHandle, new Color4(0, 0, 0));
        commands.ClearDepthStencilView(depthHandle, ClearFlags.Depth, 1, 0);

        // Keep the original near-then-far order in both passes. Sorting these draws would hide the regression.
        commands.SetPipelineState(opaque);
        Draw(commands, new Vector4(1, 0, 0, frontAlpha), .2f, 4);
        Draw(commands, new Vector4(0, 0, 1, 1), .8f, 4);
        commands.SetPipelineState(soft);
        Draw(commands, new Vector4(1, 0, 0, frontAlpha), .2f, 5);
        Draw(commands, new Vector4(0, 0, 1, 1), .8f, 5);

        var footprints = new PlacedSubresourceFootPrint[1];
        fixture.Device.GetCopyableFootprints(colorDescription, 0, 1, 0, footprints, new uint[1], new ulong[1],
            out var bytes);
        Assert.InRange(bytes, 1UL, 4096UL);
        var readback = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest));
        commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.CopySource);
        commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0,
            new TextureCopyLocation(color));
        fixture.ExecuteAndWait();
        var mapped = readback.Map<float>(0, checked((int)bytes / sizeof(float)));
        // Perspective interpolation and fixed-function blending can each round an otherwise constant color.
        // Uniform-surface cases retain their original tighter bound and exact nonzero-backing check.
        var colorTolerance = interpolate ? 2 * (MathF.BitIncrement(1) - 1) : 1e-7f;
        try
        {
            for (var row = 0; row < 4; row++)
            for (var column = 0; column < 4; column++)
            {
                var start = checked((int)((footprints[0].Offset + (ulong)row * footprints[0].Footprint.RowPitch) /
                                          sizeof(float))) + column * 4;
                Assert.InRange(MathF.Abs(mapped[start] - frontAlpha), 0, colorTolerance);
                Assert.Equal(0, mapped[start + 1]);
                Assert.InRange(MathF.Abs(mapped[start + 2] - (1 - frontAlpha)), 0, colorTolerance);
                Assert.Equal(1, mapped[start + 3]);
                if (frontAlpha is > 0 and < .5f)
                {
                    Assert.True(mapped[start] > 0, "Tiny positive vertex alpha must retain a foreground contribution.");
                }

                if (frontAlpha < .999f || (!interpolate && frontAlpha < 1))
                {
                    Assert.True(mapped[start + 2] > 0, "Soft coverage must retain a nonzero rear contribution.");
                }
            }
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Loads the actual scene shader from a parent checkout and appends only fixture entry points.</summary>
    /// <returns>The production alpha function and a wrapper without duplicated partition logic.</returns>
    /// <exception cref="FileNotFoundException">The source checkout needed for shader correspondence is unavailable.</exception>
    private static ShaderSource ProductionSource()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "src", "Slfx77.Multitool.WinUI.Direct3D12", "Scenes", "Shaders",
                "Scene.hlsl");
            if (File.Exists(path))
            {
                return new ShaderSource(path, File.ReadAllText(path) + Wrapper);
            }
        }

        throw new FileNotFoundException("The native alpha test requires the checkout's production Scene.hlsl.");
    }

    /// <summary>
    ///     Creates complementary fixed-function passes while leaving the production shader responsible for alpha
    ///     acceptance.
    /// </summary>
    /// <param name="root">The fixture's retained production constant layout.</param>
    /// <param name="vertex">Compiled fixture positioning entry.</param>
    /// <param name="pixel">Compiled wrapper calling the production alpha function.</param>
    /// <param name="soft">Selects blending without depth writes.</param>
    /// <returns>The finite single-sample graphics declaration.</returns>
    private static GraphicsPipelineStateDescription Description(ID3D12RootSignature root, byte[] vertex, byte[] pixel,
        bool soft)
    {
        var blend = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        blend.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = soft, SourceBlend = Blend.SourceAlpha, DestinationBlend = Blend.InverseSourceAlpha,
            BlendOperation = BlendOperation.Add, SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.InverseSourceAlpha, BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
        return new GraphicsPipelineStateDescription
        {
            RootSignature = root, VertexShader = vertex, PixelShader = pixel, BlendState = blend,
            RasterizerState = new RasterizerDescription
                { FillMode = FillMode.Solid, CullMode = CullMode.None, DepthClipEnable = true },
            DepthStencilState = new DepthStencilDescription
            {
                DepthEnable = true, DepthWriteMask = soft ? DepthWriteMask.Zero : DepthWriteMask.All,
                DepthFunc = ComparisonFunction.LessEqual, StencilEnable = false
            },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [Format.R32G32B32A32_Float], DepthStencilFormat = Format.D32_Float,
            SampleDescription = new SampleDescription(1, 0), SampleMask = uint.MaxValue
        };
    }

    /// <summary>
    ///     Supplies one effective surface color and depth through the production constant layout and emits one
    ///     full-target triangle.
    /// </summary>
    /// <param name="commands">The fixture's open native recorder.</param>
    /// <param name="color">Effective linear RGBA after material sampling.</param>
    /// <param name="depth">Strict interior depth in the fixture's clip space.</param>
    /// <param name="mode">Production opaque-only or soft-only shader mode.</param>
    private static void Draw(ID3D12GraphicsCommandList commands, Vector4 color, float depth, float mode)
    {
        for (uint lane = 0; lane < 4; lane++)
        {
            commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(color[(int)lane]), 16 + lane);
        }

        commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(mode), 28);
        commands.SetGraphicsRoot32BitConstant(0, BitConverter.SingleToUInt32Bits(depth), 32);
        commands.DrawInstanced(3, 1, 0, 0);
    }
}
