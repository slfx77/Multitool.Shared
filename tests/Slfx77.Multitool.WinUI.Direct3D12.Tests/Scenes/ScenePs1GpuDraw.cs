// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using Range = Vortice.Direct3D12.Range;
using ShaderResourceViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws planned PS1 GPU primitives with the route's production root signature, pipeline descriptions, draw steps,
///     constants and ordering records, and the checkout's program compiled as the pack compiles it, then reads back the
///     colour (top-down BGRA8 rows) and the D32 depth.
/// </summary>
/// <remarks>
///     The harness stands in for Shared's host: it uploads the posed positions it is given (with the authored COLOR_0
///     and base UV, as Shared's vertex holds them), the plan's bound streams and each document image as RGBA8 UNORM
///     level 0 (as <see cref="NativeSceneDrawContext.BindBaseColorLevelZeroAndSampler" />
///     binds it), with one sampler for the fixture. One sample, one submission.
/// </remarks>
internal sealed class ScenePs1GpuDraw : IDisposable
{
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ID3D12Resource _color;
    private readonly ResourceDescription _colorDescription;
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ID3D12Resource _depth;
    private readonly ResourceDescription _depthDescription;
    private readonly ShaderPipelineGpuFixture _fixture;
    private readonly int _height;
    private readonly ReadOnlyMemory<byte> _inspection;
    private readonly ReadOnlyMemory<byte> _pixel;
    private readonly ScenePs1GpuRoutePlan _plan;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ShaderPipelineResources _pipelines;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ID3D12Resource? _records;
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ShaderDescriptorRange _samplers;
    private readonly Dictionary<(int Variant, bool Sky, bool Corners), int> _slots = [];
    [SuppressMessage("Usage", "CA2213", Justification =
        "Owned by the fixture through ShaderPipelineGpuFixture.Own; Dispose disposes the fixture, which disposes it.")]
    private readonly ShaderDescriptorRange _textures;
    private readonly ReadOnlyMemory<byte> _vertex;
    private readonly int _width;
    private ReadOnlyMemory<byte> _cornerVertex;

    /// <summary>Creates the device, pipelines' root, targets, textures and records, and opens recording.</summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="plan">A nonempty plan.</param>
    /// <param name="width">The target width.</param>
    /// <param name="height">The target height.</param>
    /// <param name="clear">The colour the target starts with, as the colour domain's view stores it.</param>
    internal ScenePs1GpuDraw(bool warpOnly, ScenePs1GpuRoutePlan plan, int width, int height, Color4 clear,
        SamplerDescription? textureSampler = null)
    {
        var token = TestContext.Current.CancellationToken;
        _fixture = new ShaderPipelineGpuFixture(warpOnly);
        try
        {
            _plan = plan;
            _width = width;
            _height = height;
            var device = _fixture.Device;
            var commands = _fixture.Commands;
            var ordering = plan.Ordering is not null;
            _pipelines = _fixture.Own(new ShaderPipelineResources(device, 4 * ScenePs1GpuPipelines.VariantsPerLayer));
            _pipelines.Initialize(
                new VersionedRootSignatureDescription(ScenePs1GpuPipelines.CreateRootDescription(ordering)),
                cancellationToken: token);
            // The plan's kind chooses the program and its entries as the route chooses them (ScenePs1GpuEntries); a
            // Display plan's entries take no definition, as it is never ordered.
            var entries = ScenePs1GpuEntries.For(plan.Kind);
            var source = ProgramSource(plan.Kind);
            _vertex = Compile(source, entries.Vertex, ScenePs1GpuPipelines.VertexProfile, false);
            _pixel = Compile(source, entries.Color, ScenePs1GpuPipelines.PixelProfile, ordering);
            _inspection = Compile(source, entries.Inspection, ScenePs1GpuPipelines.PixelProfile, ordering);

            var images = plan.Document.Images.Count;
            var textureHeap = _fixture.Own(new ShaderDescriptorHeap(device,
                DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, Math.Max(images, 1)));
            textureHeap.Initialize(token);
            _textures = _fixture.Own(textureHeap.Allocate(Math.Max(images, 1)));
            for (var image = 0; image < images; image++)
            {
                using var stream = new MemoryStream(plan.Document.Images[image].CopyContent(), false);
                var decoded = ImageFrameDecoder.Decode(stream, 1 << 20, 1024, token);
                UploadTexture(_textures.Cpu(image), decoded.Width, decoded.Height, decoded.Pixels.Span);
            }

            if (images == 0)
            {
                UploadTexture(_textures.Cpu(), 1, 1, [255, 255, 255, 255]);
            }

            var samplerHeap = _fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.Sampler, 1));
            samplerHeap.Initialize(token);
            _samplers = _fixture.Own(samplerHeap.Allocate());
            var sampler = textureSampler ?? new SamplerDescription
            {
                Filter = Filter.MinMagMipPoint,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                MaxAnisotropy = 1,
                ComparisonFunction = ComparisonFunction.Never,
                MinLOD = 0,
                MaxLOD = 0
            };
            device.CreateSampler(ref sampler, _samplers.Cpu());
            _records = plan.Ordering is { } records ? _fixture.Own(records.Upload(device)) : null;

            _colorDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1,
                1, 1, 0, ResourceFlags.AllowRenderTarget);
            _color = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, _colorDescription, ResourceStates.RenderTarget));
            _depthDescription = ResourceDescription.Texture2D(Format.D32_Float, (uint)width, (uint)height, 1, 1, 1, 0,
                ResourceFlags.AllowDepthStencil);
            _depth = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, _depthDescription, ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1f)));
            var colorViews = _fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1,
                false));
            colorViews.Initialize(token);
            var colorView = _fixture.Own(colorViews.Allocate());
            device.CreateRenderTargetView(_color, new RenderTargetViewDescription
            {
                Format = NativeSceneColorPolicy.TargetFormat(plan.ColorDomain),
                ViewDimension = RenderTargetViewDimension.Texture2D
            }, colorView.Cpu());
            var depthViews = _fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1,
                false));
            depthViews.Initialize(token);
            var depthView = _fixture.Own(depthViews.Allocate());
            device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
            {
                Format = Format.D32_Float,
                ViewDimension = DepthStencilViewDimension.Texture2D
            }, depthView.Cpu());

            commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
            commands.RSSetScissorRect(width, height);
            commands.OMSetRenderTargets(colorView.Cpu(), depthView.Cpu());
            commands.ClearRenderTargetView(colorView.Cpu(), clear);
            commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
            commands.SetDescriptorHeaps([textureHeap.Heap, samplerHeap.Heap]);
        }
        catch
        {
            _fixture.Dispose();
            throw;
        }
    }

    /// <summary>Retires the submission's device and every resource.</summary>
    public void Dispose()
    {
        _fixture.Dispose();
    }

    /// <summary>Gets the submission's device, on which a test creates corner streams.</summary>
    internal ID3D12Device Device => _fixture.Device;

    /// <summary>Draws what follows into one rectangle of the target, such as one frame of several side by side.</summary>
    /// <param name="left">The first column.</param>
    /// <param name="top">The first row.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    internal void Viewport(int left, int top, int width, int height)
    {
        _fixture.Commands.RSSetViewport(new Viewport(left, top, width, height, 0, 1));
        _fixture.Commands.RSSetScissorRect(new Vortice.RawRect(left, top, left + width, top + height));
    }

    /// <summary>Records one placed primitive as the route records its colour pass.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="primitive">The primitive.</param>
    /// <param name="node">The placing node (its sky flag selects the layer).</param>
    /// <param name="viewProjection">The draw's view-projection.</param>
    /// <param name="posed">The posed positions the host would stage.</param>
    /// <param name="world">The placing node's world matrix, for the ordering block.</param>
    /// <param name="eye">The uncorrected eye.</param>
    /// <param name="forward">The uncorrected forward axis.</param>
    /// <param name="corners">The channels a corner source replaces, as the route writes them; none for the stock family.</param>
    /// <param name="cornerStream">The placement's corner stream, bound at the corner slot when channels are replaced.</param>
    /// <param name="fillView">The inspection fill's view direction, or null for no fill (O8).</param>
    internal void Draw(int mesh, int primitive, int node, Matrix4x4 viewProjection, IReadOnlyList<Vector3> posed,
        Matrix4x4 world = default, Vector3 eye = default, Vector3 forward = default,
        ScenePs1CornerChannels corners = ScenePs1CornerChannels.None, VertexBufferView cornerStream = default,
        Vector4? fillView = null)
    {
        var document = _plan.Document;
        var source = document.Meshes[mesh].Primitives[primitive];
        var material = document.Materials[source.MaterialIndex!.Value];
        var program = material.Source!.Ps1Gpu!;
        var sky = _plan.SkyNodes[node];
        Span<ScenePs1GpuDrawStep> steps = stackalloc ScenePs1GpuDrawStep[ScenePs1GpuDrawStep.MaximumSteps];
        var count = ScenePs1GpuDrawStep.Plan(material, program, false, false, false, steps,
            _plan.ViewerSettings?.Flags ?? 0u);
        Span<uint> words = stackalloc uint[ScenePs1GpuConstants.Count];
        words.Clear();
        ScenePs1GpuConstants.WriteDraw(words, viewProjection, 1, 0, material.AlphaCutoff);
        ScenePs1GpuConstants.WriteCorners(words, corners);
        var fill = fillView is null ? 0u : ScenePs1GpuConstants.InspectionFill;
        if (fillView is { } view)
        {
            ScenePs1GpuConstants.WriteFill(words, view);
        }
        var commands = _fixture.Commands;
        commands.SetGraphicsRootSignature(_pipelines.RootSignature);
        if (_plan.Ordering is { } ordering)
        {
            ScenePs1GpuConstants.WriteOrdering(words, ordering.Rule, world, eye, forward,
                ordering.FirstRecord(mesh, primitive)!.Value, sky);
            commands.SetGraphicsRootShaderResourceView(ScenePs1GpuPipelines.RecordsRootParameter,
                _records!.GPUVirtualAddress);
        }

        commands.SetGraphicsRootDescriptorTable(ScenePs1GpuPipelines.TextureRootParameter,
            _textures.Gpu(material.Texture?.ImageIndex ?? 0));
        commands.SetGraphicsRootDescriptorTable(ScenePs1GpuPipelines.SamplerRootParameter, _samplers.Gpu());
        var vertices = new byte[checked(source.Vertices.Count * NativeSceneVertexLayout.Stride)];
        for (var index = 0; index < source.Vertices.Count; index++)
        {
            var at = index * NativeSceneVertexLayout.Stride;
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.PositionOffset),
                posed[index].X);
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.PositionOffset + 4),
                posed[index].Y);
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.PositionOffset + 8),
                posed[index].Z);
            var color = source.Vertices[index].Color;
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.ColorOffset), color.X);
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.ColorOffset + 4),
                color.Y);
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.ColorOffset + 8),
                color.Z);
            BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(at + NativeSceneVertexLayout.ColorOffset + 12),
                color.W);
            var uv = source.Vertices[index].TexCoord;
            BinaryPrimitives.WriteSingleLittleEndian(
                vertices.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset), uv.X);
            BinaryPrimitives.WriteSingleLittleEndian(
                vertices.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset + 4), uv.Y);
        }

        var vertexBuffer = Upload(vertices);
        commands.IASetVertexBuffers(0, new VertexBufferView(vertexBuffer.GPUVirtualAddress, (uint)vertices.Length,
            (uint)NativeSceneVertexLayout.Stride));
        foreach (var binding in ScenePs1GpuRoutePlan.Bindings(source, _plan.Kind))
        {
            var bytes = new byte[SceneAttributeVertexPacking.GetByteLength(source, binding.AttributeIndex)];
            SceneAttributeVertexPacking.CopyVertices(source, binding.AttributeIndex, 0, bytes,
                TestContext.Current.CancellationToken);
            var stream = Upload(bytes);
            commands.IASetVertexBuffers((uint)binding.InputSlot, new VertexBufferView(stream.GPUVirtualAddress,
                (uint)bytes.Length, (uint)source.Attributes[binding.AttributeIndex].ByteStride));
        }

        if (corners != ScenePs1CornerChannels.None)
        {
            commands.IASetVertexBuffers(ScenePs1GpuPipelines.CornerSlot, cornerStream);
        }

        var indices = new byte[checked(source.Indices.Count * sizeof(int))];
        for (var index = 0; index < source.Indices.Count; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(indices.AsSpan(index * sizeof(int)), source.Indices[index]);
        }

        var indexBuffer = Upload(indices);
        commands.IASetIndexBuffer(new IndexBufferView(indexBuffer.GPUVirtualAddress, (uint)indices.Length,
            Format.R32_UInt));
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        for (var step = 0; step < count; step++)
        {
            ScenePs1GpuConstants.WriteSurface(words, steps[step].SurfaceFlags | fill);
            for (var index = 0; index < words.Length; index++)
            {
                commands.SetGraphicsRoot32BitConstant(ScenePs1GpuPipelines.ConstantsRootParameter, words[index],
                    (uint)index);
            }

            commands.SetPipelineState(Pipeline(steps[step].Variant, sky, corners != ScenePs1CornerChannels.None));
            commands.DrawIndexedInstanced((uint)source.Indices.Count, 1, 0, 0, 0);
        }
    }

    /// <summary>Submits the recording and reads the colour and depth back.</summary>
    /// <returns>Top-down BGRA8 rows and row-major depths.</returns>
    internal (byte[] Color, float[] Depth) Read()
    {
        var device = _fixture.Device;
        var commands = _fixture.Commands;
        commands.ResourceBarrierTransition(_color, ResourceStates.RenderTarget, ResourceStates.CopySource);
        commands.ResourceBarrierTransition(_depth, ResourceStates.DepthWrite, ResourceStates.CopySource);
        var colorFootprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(_colorDescription, 0, 1, 0, colorFootprints, new uint[1], new ulong[1],
            out var colorBytes);
        var depthFootprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(_depthDescription, 0, 1, 0, depthFootprints, new uint[1], new ulong[1],
            out var depthBytes);
        var colorReadback = ReadbackBuffer(colorBytes);
        var depthReadback = ReadbackBuffer(depthBytes);
        commands.CopyTextureRegion(new TextureCopyLocation(colorReadback, colorFootprints[0]), 0, 0, 0,
            new TextureCopyLocation(_color));
        commands.CopyTextureRegion(new TextureCopyLocation(depthReadback, depthFootprints[0]), 0, 0, 0,
            new TextureCopyLocation(_depth));
        _fixture.ExecuteAndWait();

        var color = new byte[_width * _height * 4];
        var mappedColor = colorReadback.Map<byte>(0, checked((int)colorBytes));
        try
        {
            var pitch = (int)colorFootprints[0].Footprint.RowPitch;
            for (var y = 0; y < _height; y++)
            {
                mappedColor.Slice(y * pitch, _width * 4).CopyTo(color.AsSpan(y * _width * 4, _width * 4));
            }
        }
        finally
        {
            colorReadback.Unmap(0, new Range(0, 0));
        }

        var depth = new float[_width * _height];
        var mappedDepth = depthReadback.Map<byte>(0, checked((int)depthBytes));
        try
        {
            var pitch = (int)depthFootprints[0].Footprint.RowPitch;
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    depth[y * _width + x] =
                        BinaryPrimitives.ReadSingleLittleEndian(mappedDepth.Slice(y * pitch + x * 4, 4));
                }
            }
        }
        finally
        {
            depthReadback.Unmap(0, new Range(0, 0));
        }

        return (color, depth);
    }

    /// <summary>Compiles one entry of the checkout's program as the pack compiles it.</summary>
    private static ReadOnlyMemory<byte> Compile(ShaderSource source, string entry, string profile, bool ordering)
    {
        return ShaderCompiler.CompileSource(source, entry, profile, macros: ScenePs1GpuPipelines.Macros(ordering),
            flags: NeutralShaderCompile.Flags);
    }

    /// <summary>The checkout's program a surface kind draws with, under its manifest name, as the pack reads it.</summary>
    private static ShaderSource ProgramSource(ScenePs1GpuSurfaceKind kind)
    {
        var name = ScenePs1GpuEntries.For(kind).Resource;
        return new ShaderSource(name, NeutralShaderCheckout.ReadProgram(name));
    }

    /// <summary>Creates, once, the pipeline of a variant, layer and family.</summary>
    private ID3D12PipelineState Pipeline(int variant, bool sky, bool corners)
    {
        if (!_slots.TryGetValue((variant, sky, corners), out var slot))
        {
            if (corners && _cornerVertex.IsEmpty)
            {
                _cornerVertex = Compile(ProgramSource(_plan.Kind), ScenePs1GpuEntries.For(_plan.Kind).CornerVertex,
                    ScenePs1GpuPipelines.VertexProfile, false);
            }

            slot = _slots.Count;
            _slots[(variant, sky, corners)] = slot;
            _pipelines.CreateGraphics(slot, ScenePs1GpuPipelines.Describe(_pipelines.RootSignature,
                corners ? _cornerVertex : _vertex, ScenePs1GpuPipelines.IsInspection(variant) ? _inspection : _pixel,
                variant, _plan.Ordering is not null, sky, 1, NativeSceneColorPolicy.TargetFormat(_plan.ColorDomain),
                Format.D32_Float, corners, _plan.Kind == ScenePs1GpuSurfaceKind.Display),
                TestContext.Current.CancellationToken);
        }

        return _pipelines.GetPipeline(slot);
    }

    /// <summary>Copies bytes into a new upload-heap buffer.</summary>
    private ID3D12Resource Upload(byte[] bytes)
    {
        var resource = _fixture.Own(_fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer((ulong)Math.Max(bytes.Length, 16)), ResourceStates.GenericRead));
        var mapped = resource.Map<byte>(0, bytes.Length);
        try
        {
            bytes.CopyTo(mapped);
        }
        finally
        {
            resource.Unmap(0);
        }

        return resource;
    }

    /// <summary>Creates a readback buffer.</summary>
    private ID3D12Resource ReadbackBuffer(ulong bytes)
    {
        return _fixture.Own(_fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.ReadbackHeapProperties, HeapFlags.None, ResourceDescription.Buffer(bytes),
            ResourceStates.CopyDest));
    }

    /// <summary>Uploads RGBA8 rows as an R8G8B8A8 UNORM texture and creates its view.</summary>
    private void UploadTexture(CpuDescriptorHandle descriptor, int width, int height, ReadOnlySpan<byte> rgba)
    {
        var device = _fixture.Device;
        var description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1);
        var texture = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.DefaultHeapProperties, HeapFlags.None, description, ResourceStates.CopyDest));
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        var upload = _fixture.Own(device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties, HeapFlags.None, ResourceDescription.Buffer(bytes),
            ResourceStates.GenericRead));
        var mapped = upload.Map<byte>(0, checked((int)bytes));
        try
        {
            var pitch = (int)footprints[0].Footprint.RowPitch;
            for (var y = 0; y < height; y++)
            {
                rgba.Slice(y * width * 4, width * 4).CopyTo(mapped.Slice(y * pitch));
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
            Format = Format.R8G8B8A8_UNorm,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = 5768,
            Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, descriptor);
    }
}
