// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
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

/// <summary>Draws fixture entry points appended to the checkout's production scene shader into one fenced WARP target.</summary>
/// <remarks>
///     The root signature binds what the production shader reads: the 60 scene constants at b0, one table of twelve
///     textures at t0-t11 (eleven material roles and the opaque scene) and twelve static point-clamp samplers. Each
///     role's image is one row of exact Float32 texels; a role without one reads a single white texel. Every draw is one
///     triangle covering its viewport, with no vertex buffer. The submission is one-shot: draw, then read once.
/// </remarks>
internal sealed class SceneShaderGpuHarness : IDisposable
{
    /// <summary>
    ///     A vertex entry, <c>FixtureVS</c>, whose triangle covers its viewport through the production VSMain: depth from
    ///     ViewDepthOffset.x (unused without its variant), normal +Z, tangent +X, bitangent +Y, white vertex color and
    ///     viewport UVs, so pixel x of a viewport n pixels wide samples texel x of an n-texel row.
    /// </summary>
    internal const string FixtureVertex = """

                                          PixelInput FixtureVS(uint vertex : SV_VertexID)
                                          {
                                              float2 uv = float2((vertex << 1) & 2, vertex & 2);
                                              VertexInput input = (VertexInput)0;
                                              input.Position = float3(uv * float2(2.0f, -2.0f) + float2(-1.0f, 1.0f),
                                                  ViewDepthOffset.x);
                                              input.Normal = float3(0.0f, 0.0f, 1.0f);
                                              input.Tangent = float3(1.0f, 0.0f, 0.0f);
                                              input.Bitangent = float3(0.0f, 1.0f, 0.0f);
                                              input.Color = float4(1.0f, 1.0f, 1.0f, 1.0f);
                                              input.TexCoord = uv;
                                              input.NormalTexCoord = uv;
                                              return VSMain(input);
                                          }

                                          """;

    private const int TextureCount = 12;
    private static readonly Vector4[] White = [Vector4.One];
    private readonly ResourceDescription _colorDescription;
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ID3D12Resource _color;
    private readonly bool _depth;
    private readonly ShaderPipelineGpuFixture _fixture;
    private readonly Format _format;
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ShaderPipelineResources _pipelines;
    private readonly uint _sampleCount;
    private readonly ShaderSource _source;
    private int _nextSlot;

    /// <summary>Creates the device, root signature, textures and target, clears it and opens recording.</summary>
    /// <param name="wrapper">Fixture entry points appended to the production shader text.</param>
    /// <param name="definitions">Lines prefixed to the production text, such as a sample-count definition.</param>
    /// <param name="width">The target width in pixels.</param>
    /// <param name="height">The target height in pixels.</param>
    /// <param name="format">The target format; a multisampled target must be resolvable.</param>
    /// <param name="sampleCount">One or four samples.</param>
    /// <param name="depth">Whether a D32 depth target with the same sample count is attached and cleared to one.</param>
    /// <param name="images">Rows of texels by texture role; absent roles read one white texel.</param>
    /// <param name="clear">The color the target starts with.</param>
    /// <param name="cancellationToken">Cancellation observed while compiling and creating resources.</param>
    internal SceneShaderGpuHarness(string wrapper, string definitions, int width, int height, Format format,
        uint sampleCount, bool depth, IReadOnlyDictionary<int, Vector4[]> images, Color4 clear,
        CancellationToken cancellationToken)
    {
        _fixture = new ShaderPipelineGpuFixture(true);
        try
        {
            _format = format;
            _sampleCount = sampleCount;
            _depth = depth;
            _source = ProductionSource(definitions, wrapper);
            var device = _fixture.Device;
            _pipelines = _fixture.Own(new ShaderPipelineResources(device, 8));
            var samplers = Enumerable.Range(0, TextureCount).Select(static index => new StaticSamplerDescription(
                (uint)index, Filter.MinMagMipPoint, TextureAddressMode.Clamp, TextureAddressMode.Clamp,
                TextureAddressMode.Clamp, 0, 1, ComparisonFunction.Never, StaticBorderColor.OpaqueBlack, 0,
                float.MaxValue, ShaderVisibility.Pixel)).ToArray();
            _pipelines.Initialize(new VersionedRootSignatureDescription(new RootSignatureDescription1(
                RootSignatureFlags.None,
                [
                    new RootParameter1(new RootConstants(0, 0, SceneShaderConstants.DwordCount), ShaderVisibility.All),
                    new RootParameter1(new RootDescriptorTable1(
                        new DescriptorRange1(DescriptorRangeType.ShaderResourceView, TextureCount, 0)),
                        ShaderVisibility.Pixel)
                ],
                samplers)), cancellationToken: cancellationToken);
            var textures = _fixture.Own(new ShaderDescriptorHeap(device,
                DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, TextureCount));
            textures.Initialize(cancellationToken);
            var table = _fixture.Own(textures.Allocate(TextureCount));
            for (var role = 0; role < TextureCount; role++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                UploadTexture(table.Cpu(role), images.TryGetValue(role, out var texels) ? texels : White);
            }

            _colorDescription = ResourceDescription.Texture2D(format, (uint)width, (uint)height, 1, 1, sampleCount,
                0, ResourceFlags.AllowRenderTarget);
            _color = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, _colorDescription, ResourceStates.RenderTarget));
            var colorViews = _fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1,
                false));
            colorViews.Initialize(cancellationToken);
            var colorView = _fixture.Own(colorViews.Allocate());
            device.CreateRenderTargetView(_color, new RenderTargetViewDescription
            {
                Format = format,
                ViewDimension = sampleCount > 1
                    ? RenderTargetViewDimension.Texture2DMultisampled
                    : RenderTargetViewDimension.Texture2D
            }, colorView.Cpu());
            var commands = _fixture.Commands;
            commands.SetGraphicsRootSignature(_pipelines.RootSignature);
            commands.SetDescriptorHeaps([textures.Heap]);
            commands.SetGraphicsRootDescriptorTable(1, table.Gpu());
            commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
            commands.RSSetScissorRect(width, height);
            if (depth)
            {
                var depthTarget = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
                    HeapProperties.DefaultHeapProperties, HeapFlags.None,
                    ResourceDescription.Texture2D(Format.D32_Float, (uint)width, (uint)height, 1, 1, sampleCount, 0,
                        ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite,
                    new ClearValue(Format.D32_Float, 1f)));
                var depthViews = _fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1,
                    false));
                depthViews.Initialize(cancellationToken);
                var depthView = _fixture.Own(depthViews.Allocate());
                device.CreateDepthStencilView(depthTarget, new DepthStencilViewDescription
                {
                    Format = Format.D32_Float,
                    ViewDimension = sampleCount > 1
                        ? DepthStencilViewDimension.Texture2DMultisampled
                        : DepthStencilViewDimension.Texture2D
                }, depthView.Cpu());
                commands.OMSetRenderTargets(colorView.Cpu(), depthView.Cpu());
                commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
            }
            else
            {
                commands.OMSetRenderTargets(colorView.Cpu());
            }

            commands.ClearRenderTargetView(colorView.Cpu(), clear);
        }
        catch
        {
            _fixture.Dispose();
            throw;
        }
    }

    /// <summary>Retires the single submission's device and every resource.</summary>
    public void Dispose()
    {
        _fixture.Dispose();
    }

    /// <summary>Compiles two entries and creates their pipeline for this target.</summary>
    /// <param name="vertexEntry">The vertex entry, normally a fixture triangle that calls the production VSMain.</param>
    /// <param name="pixelEntry">A fixture or production pixel entry.</param>
    /// <param name="blend">The fixed-function blend of render target zero.</param>
    /// <param name="frontCounterClockwise">Whether counterclockwise screen triangles are front faces.</param>
    /// <param name="cancellationToken">Cancellation observed while compiling.</param>
    /// <returns>The owned pipeline; culling is off and depth, when attached, tests LessEqual and writes.</returns>
    internal ID3D12PipelineState Pipeline(string vertexEntry, string pixelEntry, RenderTargetBlendDescription blend,
        bool frontCounterClockwise, CancellationToken cancellationToken)
    {
        var description = new BlendDescription { AlphaToCoverageEnable = false, IndependentBlendEnable = false };
        description.RenderTarget[0] = blend;
        return _pipelines.CreateGraphics(_nextSlot++, new GraphicsPipelineStateDescription
        {
            RootSignature = _pipelines.RootSignature,
            VertexShader = ShaderCompiler.CompileSource(_source, vertexEntry, "vs_5_1",
                cancellationToken: cancellationToken),
            PixelShader = ShaderCompiler.CompileSource(_source, pixelEntry, "ps_5_1",
                cancellationToken: cancellationToken),
            BlendState = description,
            RasterizerState = new RasterizerDescription
            {
                FillMode = FillMode.Solid,
                CullMode = CullMode.None,
                FrontCounterClockwise = frontCounterClockwise,
                DepthClipEnable = true,
                MultisampleEnable = _sampleCount > 1
            },
            DepthStencilState = _depth
                ? new DepthStencilDescription
                {
                    DepthEnable = true,
                    DepthWriteMask = DepthWriteMask.All,
                    DepthFunc = ComparisonFunction.LessEqual,
                    StencilEnable = false
                }
                : new DepthStencilDescription { DepthEnable = false, StencilEnable = false },
            InputLayout = new InputLayoutDescription(Array.Empty<InputElementDescription>()),
            PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
            RenderTargetFormats = [_format],
            DepthStencilFormat = _depth ? Format.D32_Float : Format.Unknown,
            SampleDescription = new SampleDescription(_sampleCount, 0),
            SampleMask = uint.MaxValue
        }, cancellationToken);
    }

    /// <summary>Records one covering triangle inside a viewport with the complete production constant payload.</summary>
    /// <param name="pipeline">A pipeline of this harness.</param>
    /// <param name="constants">The draw's 60 constants, uploaded lane by lane.</param>
    /// <param name="x">The viewport's left pixel.</param>
    /// <param name="y">The viewport's top pixel.</param>
    /// <param name="width">The viewport width.</param>
    /// <param name="height">The viewport height.</param>
    internal void Draw(ID3D12PipelineState pipeline, in SceneShaderConstants constants, int x, int y, int width,
        int height)
    {
        var commands = _fixture.Commands;
        commands.SetPipelineState(pipeline);
        var values = MemoryMarshal.Cast<SceneShaderConstants, uint>(MemoryMarshal.CreateReadOnlySpan(in constants, 1));
        for (var lane = 0; lane < values.Length; lane++)
        {
            commands.SetGraphicsRoot32BitConstant(0, values[lane], (uint)lane);
        }

        commands.RSSetViewport(new Viewport(x, y, width, height, 0, 1));
        commands.DrawInstanced(3, 1, 0, 0);
    }

    /// <summary>Resolves a multisampled target, submits once, waits and copies the pixels out.</summary>
    /// <typeparam name="T">The texel component type: float, byte or uint, matching the target format.</typeparam>
    /// <returns>The pixels and the row pitch in components.</returns>
    internal (T[] Pixels, int RowPitch) Read<T>() where T : unmanaged
    {
        var device = _fixture.Device;
        var commands = _fixture.Commands;
        var source = _color;
        var description = _colorDescription;
        if (_sampleCount > 1)
        {
            description = ResourceDescription.Texture2D(_format, (uint)_colorDescription.Width,
                _colorDescription.Height, 1, 1);
            source = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, description, ResourceStates.ResolveDest));
            commands.ResourceBarrierTransition(_color, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
            commands.ResolveSubresource(source, 0, _color, 0, _format);
            commands.ResourceBarrierTransition(source, ResourceStates.ResolveDest, ResourceStates.CopySource);
        }
        else
        {
            commands.ResourceBarrierTransition(_color, ResourceStates.RenderTarget, ResourceStates.CopySource);
        }

        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        Assert.InRange(bytes, 1UL, 1UL << 20);
        var readback = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None, ResourceDescription.Buffer(bytes),
            ResourceStates.CopyDest));
        commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0,
            new TextureCopyLocation(source));
        _fixture.ExecuteAndWait();
        var size = Marshal.SizeOf<T>();
        var mapped = readback.Map<T>(0, checked((int)bytes / size));
        try
        {
            return (mapped.ToArray(), checked((int)footprints[0].Footprint.RowPitch / size));
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>A source-over blend of render target zero: RGB by source alpha, alpha by one and inverse source alpha.</summary>
    /// <param name="dualSource">Whether the coverage comes from the second output, as the production pipelines blend.</param>
    /// <returns>The blend description.</returns>
    internal static RenderTargetBlendDescription SourceOver(bool dualSource = false)
    {
        return new RenderTargetBlendDescription
        {
            BlendEnable = true,
            SourceBlend = dualSource ? Blend.Source1Alpha : Blend.SourceAlpha,
            DestinationBlend = dualSource ? Blend.InverseSource1Alpha : Blend.InverseSourceAlpha,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = dualSource ? Blend.Source1Alpha : Blend.One,
            DestinationBlendAlpha = dualSource ? Blend.InverseSource1Alpha : Blend.InverseSourceAlpha,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
    }

    /// <summary>A replacing write of render target zero.</summary>
    /// <returns>The blend description.</returns>
    internal static RenderTargetBlendDescription Replace()
    {
        return new RenderTargetBlendDescription
        {
            BlendEnable = false,
            SourceBlend = Blend.One,
            DestinationBlend = Blend.Zero,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.Zero,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All
        };
    }

    /// <summary>A row of white texels whose alpha is each byte divided by 255, as a single.</summary>
    /// <param name="alphaBytes">The eight-bit alpha values.</param>
    /// <returns>The texel row.</returns>
    internal static Vector4[] AlphaRow(params int[] alphaBytes)
    {
        return alphaBytes.Select(static value => new Vector4(1, 1, 1, Normalized(value))).ToArray();
    }

    /// <summary>The single nearest an eight-bit value divided by 255, the cutoff an adapter declares for it.</summary>
    /// <param name="value">The byte value.</param>
    /// <returns>The normalized single.</returns>
    internal static float Normalized(int value)
    {
        return (float)(value / 255d);
    }

    /// <summary>Uploads one row of exact Float32 texels and creates its view in the table.</summary>
    /// <param name="descriptor">The role's slot.</param>
    /// <param name="texels">The texel row.</param>
    private void UploadTexture(CpuDescriptorHandle descriptor, Vector4[] texels)
    {
        var device = _fixture.Device;
        var description = ResourceDescription.Texture2D(Format.R32G32B32A32_Float, (uint)texels.Length, 1, 1, 1);
        var texture = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None, description, ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        Assert.InRange(bytes, 1UL, 1UL << 20);
        var upload = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties, HeapFlags.None, ResourceDescription.Buffer(bytes),
            ResourceStates.GenericRead));
        var mapped = upload.Map<float>(0, checked((int)bytes / sizeof(float)));
        try
        {
            mapped.Clear();
            for (var texel = 0; texel < texels.Length; texel++)
            {
                for (var lane = 0; lane < 4; lane++)
                {
                    mapped[texel * 4 + lane] = texels[texel][lane];
                }
            }
        }
        finally
        {
            upload.Unmap(0);
        }

        _fixture.Commands.CopyTextureRegion(new TextureCopyLocation(texture), 0, 0, 0,
            new TextureCopyLocation(upload, footprints[0]));
        _fixture.Commands.ResourceBarrierTransition(texture, ResourceStates.CopyDest,
            ResourceStates.PixelShaderResource);
        device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
        {
            Format = Format.R32G32B32A32_Float,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768,
            Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, descriptor);
    }

    /// <summary>Reads the checkout's production scene shader and adds only the fixture's definitions and entries.</summary>
    /// <param name="definitions">Lines placed before the production text.</param>
    /// <param name="wrapper">Entries placed after it.</param>
    /// <returns>The complete source.</returns>
    /// <exception cref="FileNotFoundException">The checkout's production Scene.hlsl is unavailable.</exception>
    private static ShaderSource ProductionSource(string definitions, string wrapper)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "src", "Slfx77.Multitool.WinUI.Direct3D12", "Scenes", "Shaders",
                "Scene.hlsl");
            if (File.Exists(path))
            {
                return new ShaderSource(path, definitions + File.ReadAllText(path) + wrapper);
            }
        }

        throw new FileNotFoundException("The scene shader fixture requires the checkout's production Scene.hlsl.");
    }
}
