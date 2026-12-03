// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using Range = Vortice.Direct3D12.Range;
using ShaderResourceViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Executes the production scene shader with independent linear coat maps and reads fenced Float32 pixels.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class ClearcoatRenderingTests
{
    private const string WindowsReason = "The clearcoat regression requires Windows D3D12 and D3DCompiler.";
    private const int CaseCount = 7;

    private const string Wrapper = """

                                   PixelInput ClearcoatTestVS(uint vertex : SV_VertexID)
                                   {
                                       float2 uv = float2((vertex << 1) & 2, vertex & 2);
                                       VertexInput input = (VertexInput)0;
                                       input.Position = float3(uv * float2(2, -2) + float2(-1, 1), .5f);
                                       input.Normal = float3(0, 0, 1);
                                       input.Tangent = float3(1, 0, 0);
                                       input.Bitangent = float3(0, 1, 0);
                                       input.Color = float4(1, 1, 1, .375f);
                                       input.TexCoord = float2(.25f, .5f);
                                       input.NormalTexCoord = float2(.75f, .5f);
                                       input.ClearcoatTexCoord = float2(.75f, .5f);
                                       input.ClearcoatRoughnessTexCoord = float2(.75f, .5f);
                                       input.ClearcoatNormalTexCoord = float2(.75f, .5f);
                                       return VSMain(input);
                                   }
                                   float4 ClearcoatTestPS(PixelInput input) : SV_Target
                                   {
                                       float coverage, maskCoverage;
                                       float4 result = ShadeSurface(input, true, coverage, maskCoverage);
                                       // Separate rows retain authored coverage and physical backing alpha without conflating them.
                                       if (input.Position.y < 1) result.a = coverage;
                                       return result;
                                   }
                                   """;

    /// <summary>Native failures on Windows remain failures rather than being converted to skips.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Coat uses linear R/G, its own normal and scale, and attenuates emission and transmission without losing
    ///     coverage.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ProductionShaderPreservesIndependentCoatAndBaseEnergy()
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(true);
        var pipelines = fixture.Own(new ShaderPipelineResources(fixture.Device, 1));
        var samplers = Enumerable.Range(0, 12).Select(index => new StaticSamplerDescription((uint)index,
            Filter.MinMagMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp,
            0, 1, ComparisonFunction.Never, StaticBorderColor.OpaqueBlack, 0, float.MaxValue,
            ShaderVisibility.Pixel)).ToArray();
        pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
            RootSignatureFlags.None,
            [
                new RootParameter1(new RootConstants(0, 0, SceneShaderConstants.DwordCount), ShaderVisibility.All),
                new RootParameter1(new RootDescriptorTable1(
                    new DescriptorRange1(DescriptorRangeType.ShaderResourceView, 12, 0)), ShaderVisibility.Pixel)
            ],
            samplers)), cancellationToken: token);
        var source = ProductionSource();
        var pipeline = pipelines.CreateGraphics(0, new GraphicsPipelineStateDescription
        {
            RootSignature = pipelines.RootSignature,
            VertexShader = ShaderCompiler.CompileSource(source, "ClearcoatTestVS", "vs_5_1", cancellationToken: token),
            PixelShader = ShaderCompiler.CompileSource(source, "ClearcoatTestPS", "ps_5_1", cancellationToken: token),
            BlendState = BlendDescription.Opaque,
            RasterizerState = new RasterizerDescription
                { FillMode = FillMode.Solid, CullMode = CullMode.None, DepthClipEnable = true },
            DepthStencilState = new DepthStencilDescription { DepthEnable = false, StencilEnable = false },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [Format.R32G32B32A32_Float],
            SampleDescription = new SampleDescription(1, 0), SampleMask = uint.MaxValue
        }, token);
        var textures = fixture.Own(new ShaderDescriptorHeap(fixture.Device,
            DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 12));
        textures.Initialize(token);
        var table = fixture.Own(textures.Allocate(12));
        for (var role = 0; role < 12; role++)
        {
            var actual = role switch
            {
                1 => new Vector4(1, .5f, .5f, 1), // Base normal points along X, deliberately unlike the coat.
                8 => new Vector4(.5f, .125f, .75f, 1),
                9 => new Vector4(.125f, .5f, .75f, 1),
                10 => new Vector4(1, .5f, 1, 1),
                11 => new Vector4(.25f, .5f, .75f, 0),
                _ => Vector4.One
            };
            // All coat UVs select the second texel; sampling the base UV gives a distinct wrong result.
            UploadTexture(fixture, table.Cpu(role), role is 0 or 11 ? actual : Vector4.Zero, actual);
        }

        var colorDescription = ResourceDescription.Texture2D(Format.R32G32B32A32_Float, CaseCount, 2,
            1, 1, 1, 0, ResourceFlags.AllowRenderTarget);
        var color = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, ResourceStates.RenderTarget));
        var targets =
            fixture.Own(new ShaderDescriptorHeap(fixture.Device, DescriptorHeapType.RenderTargetView, 1, false));
        targets.Initialize(token);
        var target = fixture.Own(targets.Allocate());
        fixture.Device.CreateRenderTargetView(color, null, target.Cpu());
        var commands = fixture.Commands;
        commands.SetPipelineState(pipeline);
        commands.SetGraphicsRootSignature(pipelines.RootSignature);
        commands.SetDescriptorHeaps([textures.Heap]);
        commands.SetGraphicsRootDescriptorTable(1, table.Gpu());
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.RSSetScissorRect(CaseCount, 2);
        commands.OMSetRenderTargets(target.Cpu());
        commands.ClearRenderTargetView(target.Cpu(), new Color4(0, 0, 0, 0));
        for (var index = 0; index < CaseCount; index++)
        {
            token.ThrowIfCancellationRequested();
            var constants = Constants(index);
            var values =
                MemoryMarshal.Cast<SceneShaderConstants, uint>(MemoryMarshal.CreateReadOnlySpan(in constants, 1));
            for (var lane = 0; lane < values.Length; lane++)
            {
                commands.SetGraphicsRoot32BitConstant(0, values[lane], (uint)lane);
            }

            commands.RSSetViewport(new Viewport(index, 0, 1, 2, 0, 1));
            commands.DrawInstanced(3, 1, 0, 0);
        }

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
        try
        {
            var emission = new Vector3(.2f, .4f, .6f);
            var tiltedFresnel = .04f + .96f * MathF.Pow(1 - 1 / MathF.Sqrt(2), 5);
            Vector3[] expected =
            [
                emission, emission * .96f, emission * .98f,
                emission * (1 - tiltedFresnel), emission * .96f,
                new(.04f / (4 * MathF.PI * MathF.Pow(.4f, 4))), new Vector3(.25f, .5f, .75f) * (.96f * .96f)
            ];
            for (var row = 0; row < 2; row++)
            {
                for (var index = 0; index < CaseCount; index++)
                {
                    var offset = checked(row * (int)footprints[0].Footprint.RowPitch / sizeof(float) + index * 4);
                    for (var channel = 0; channel < 3; channel++)
                    {
                        Assert.InRange(MathF.Abs(mapped[offset + channel] - expected[index][channel]), 0, .0001f);
                    }

                    var alpha = index == 6 ? 1 - .96f * .96f : 1;
                    if (row == 0)
                    {
                        alpha = .375f;
                    }

                    Assert.InRange(MathF.Abs(mapped[offset + 3] - alpha), 0, .00001f);
                }
            }
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Supplies seven independent physical configurations without changing the production shader.</summary>
    /// <param name="index">Baseline, coat, strength map, coat normal, zero scale, roughness map or transmission.</param>
    /// <returns>The complete production constant ABI, with no undeclared bytes.</returns>
    private static SceneShaderConstants Constants(int index)
    {
        var emission = index < 5 ? new Vector3(.2f, .4f, .6f) : Vector3.Zero;
        var mapBits = index switch { 2 => 32, 5 => 64, _ => 0 };
        return new SceneShaderConstants(Matrix4x4.Identity, index == 6 ? Vector4.One : new Vector4(0, 0, 0, 1),
            new Vector4(0, 0, 1, index == 5 ? 1 : 0), Vector4.Zero, new Vector4(2, .5f, 0, 0),
            new Vector4(index < 5 ? 1 : 0, 1, 0, 1), new Vector4(1.5f, 0, 1, index == 6 ? 1 : 0),
            new Vector4(0, 0, 1, 0), new Vector4(emission, mapBits),
            transmissionFactor: index == 6 ? 1 : 0,
            clearcoat: new Vector4(index == 0 ? 0 : 1, .8f, index == 4 ? 0 : 1, index is 3 or 4 ? 1 : 0));
    }

    /// <summary>Uploads two exact linear texels and retains both upload and image until the single fence completes.</summary>
    /// <param name="fixture">The complete native lifetime owner.</param>
    /// <param name="descriptor">The exact role slot in the visible descriptor table.</param>
    /// <param name="first">A distinguishable wrong-domain value.</param>
    /// <param name="second">The selected role's authored sample.</param>
    private static void UploadTexture(ShaderPipelineGpuFixture fixture, CpuDescriptorHandle descriptor,
        Vector4 first, Vector4 second)
    {
        var description = ResourceDescription.Texture2D(Format.R32G32B32A32_Float, 2, 1);
        var texture = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[1];
        fixture.Device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1],
            out var bytes);
        Assert.InRange(bytes, 1UL, 4096UL);
        var upload = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.GenericRead));
        var mapped = upload.Map<float>(0, checked((int)bytes / sizeof(float)));
        try
        {
            mapped.Clear();
            for (var lane = 0; lane < 4; lane++)
            {
                mapped[lane] = first[lane];
                mapped[4 + lane] = second[lane];
            }
        }
        finally
        {
            upload.Unmap(0);
        }

        fixture.Commands.CopyTextureRegion(new TextureCopyLocation(texture), 0, 0, 0,
            new TextureCopyLocation(upload, footprints[0]));
        fixture.Commands.ResourceBarrierTransition(texture, ResourceStates.CopyDest,
            ResourceStates.PixelShaderResource);
        fixture.Device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
        {
            Format = Format.R32G32B32A32_Float, ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768, Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, descriptor);
    }

    /// <summary>Reads the actual checkout shader and appends only synthetic positioning and readback entry points.</summary>
    /// <returns>Production shading, without a second implementation of its coat formula.</returns>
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

        throw new FileNotFoundException("The clearcoat regression requires the checkout's production Scene.hlsl.");
    }
}
