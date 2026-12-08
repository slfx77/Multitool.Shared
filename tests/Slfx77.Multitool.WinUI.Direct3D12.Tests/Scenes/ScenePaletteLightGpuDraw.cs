// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Draws an indexed primitive through the palette-light color pipeline with an explicit camera.</summary>
internal static class ScenePaletteLightGpuDraw
{
    private static readonly Format ColorFormat = Format.B8G8R8A8_UNorm_SRgb;

    /// <summary>World camera inputs to the route's constants, before any vertex depth scaling.</summary>
    internal readonly record struct Camera(Matrix4x4 ViewProjection, Vector3 Eye, Vector3 Forward, bool Perspective);

    /// <summary>Returns top-down BGRA8 rows with the D3D12 row-pitch padding removed.</summary>
    internal static byte[] Draw(bool warpOnly, byte[] png, ScenePaletteLightProgram program,
        ScenePaletteLightEnvironment environment, ScenePrimitive primitive, Camera camera, int width, int height,
        uint samples, float lensFade = 0f, Vector3 lensAhead = default, float lensArtFade = 0f)
    {
        var token = TestContext.Current.CancellationToken;
        using var fixture = new ShaderPipelineGpuFixture(warpOnly);
        var device = fixture.Device;
        var commands = fixture.Commands;
        var material = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program, true);
        var document = Document([material], [png], [primitive]);
        var layout = ScenePaletteLightInputLayout.Create(program);
        var data = ScenePaletteLightGpuData.Build(document, environment, [0], [(0, 0)], [], token);

        var pipelines = fixture.Own(new ShaderPipelineResources(device, 1));
        pipelines.Initialize(new VersionedRootSignatureDescription(ScenePaletteLightPipelines.CreateRootDescription()),
            cancellationToken: token);
        var source = ScenePaletteLightShaderCompileTests.Source();
        var vertex = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.VertexEntry,
            ScenePaletteLightPipelines.VertexProfile, ScenePaletteLightPipelines.Macros(layout.Signature));
        var pixel = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.ColorEntry,
            ScenePaletteLightPipelines.PixelProfile);
        var pipeline = pipelines.CreateGraphics(0, ScenePaletteLightPipelines.Describe(pipelines.RootSignature, vertex,
            pixel, layout.Signature, false, false, true, false, samples, ColorFormat, Format.D32_Float), token);

        var arena = Upload(fixture, data.Bytes);
        var posed = new byte[checked(primitive.Vertices.Count * NativeSceneVertexLayout.Stride)];
        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            var vertexData = primitive.Vertices[index];
            var at = index * NativeSceneVertexLayout.Stride;
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at), vertexData.Position.X);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 4), vertexData.Position.Y);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 8), vertexData.Position.Z);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset),
                vertexData.TexCoord.X);
            BinaryPrimitives.WriteSingleLittleEndian(
                posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset + 4), vertexData.TexCoord.Y);
        }

        var vertices = Upload(fixture, posed);
        var indices = new byte[checked(primitive.Indices.Count * sizeof(int))];
        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(indices.AsSpan(index * sizeof(int)), primitive.Indices[index]);
        }

        var indexBuffer = Upload(fixture, indices);
        // The color PSO shares the production root signature with the diagnostic UAV, even when capture is disabled.
        var capture = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(256, ResourceFlags.AllowUnorderedAccess),
            ResourceStates.UnorderedAccess));
        var colorDescription = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1, 1,
            samples, 0, ResourceFlags.AllowRenderTarget);
        var color = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, colorDescription, ResourceStates.RenderTarget));
        var depth = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Texture2D(Format.D32_Float, (uint)width, (uint)height, 1, 1, samples, 0,
                ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1f)));
        var colorViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1, false));
        colorViews.Initialize(token);
        var colorView = fixture.Own(colorViews.Allocate());
        device.CreateRenderTargetView(color, new RenderTargetViewDescription
        {
            Format = ColorFormat,
            ViewDimension = samples > 1
                ? RenderTargetViewDimension.Texture2DMultisampled
                : RenderTargetViewDimension.Texture2D
        }, colorView.Cpu());
        var depthViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1, false));
        depthViews.Initialize(token);
        var depthView = fixture.Own(depthViews.Allocate());
        device.CreateDepthStencilView(depth, new DepthStencilViewDescription
        {
            Format = Format.D32_Float,
            ViewDimension = samples > 1
                ? DepthStencilViewDimension.Texture2DMultisampled
                : DepthStencilViewDimension.Texture2D
        }, depthView.Cpu());

        commands.RSSetViewport(new Viewport(0, 0, width, height, 0, 1));
        commands.RSSetScissorRect(width, height);
        commands.OMSetRenderTargets(colorView.Cpu(), depthView.Cpu());
        commands.ClearRenderTargetView(colorView.Cpu(), new Color4(1, 0, 1, 0));
        commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
        var drawFlags = camera.Perspective ? ScenePaletteLightConstants.Perspective : 0u;
        var words = ScenePaletteLightConstants.Pack(camera.ViewProjection, environment.EngineFromWorld, camera.Eye,
            camera.Forward, environment.ToEngine(camera.Eye), drawFlags, 0, data.MaterialOffsets[0],
            data.FaceTables.TryGetValue((0, 0), out var faces) ? faces : ScenePaletteLightConstants.None,
            ScenePaletteLightConstants.None, ScenePaletteLightConstants.None, 1, 0, 0, 0, 0, lensFade, lensAhead,
            lensArtFade);
        commands.SetGraphicsRootSignature(pipelines.RootSignature);
        commands.SetPipelineState(pipeline);
        for (var index = 0; index < words.Length; index++)
        {
            commands.SetGraphicsRoot32BitConstant(ScenePaletteLightPipelines.ConstantsRootParameter, words[index],
                (uint)index);
        }

        commands.SetGraphicsRootShaderResourceView(ScenePaletteLightPipelines.ArenaRootParameter,
            arena.GPUVirtualAddress);
        commands.SetGraphicsRootUnorderedAccessView(ScenePaletteLightPipelines.CaptureRootParameter,
            capture.GPUVirtualAddress);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        commands.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)posed.Length,
            (uint)NativeSceneVertexLayout.Stride));
        foreach (var binding in ScenePaletteLightRoutePlan.Bindings(primitive, layout))
        {
            var bytes = new byte[SceneAttributeVertexPacking.GetByteLength(primitive, binding.AttributeIndex)];
            SceneAttributeVertexPacking.CopyVertices(primitive, binding.AttributeIndex, 0, bytes, token);
            var stream = Upload(fixture, bytes);
            var stride = primitive.Attributes[binding.AttributeIndex].ByteStride;
            commands.IASetVertexBuffers((uint)binding.InputSlot,
                new VertexBufferView(stream.GPUVirtualAddress, (uint)bytes.Length, (uint)stride));
        }

        commands.IASetIndexBuffer(new IndexBufferView(indexBuffer.GPUVirtualAddress, (uint)indices.Length,
            Format.R32_UInt));
        commands.DrawIndexedInstanced((uint)primitive.Indices.Count, 1, 0, 0, 0);
        return ReadBack(fixture, color, colorDescription, samples, width, height);
    }

    /// <summary>Copies bytes into a new upload-heap buffer.</summary>
    private static ID3D12Resource Upload(ShaderPipelineGpuFixture fixture, byte[] bytes)
    {
        var resource = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
            HeapProperties.UploadHeapProperties, HeapFlags.None,
            ResourceDescription.Buffer((ulong)Math.Max(bytes.Length, 16)),
            ResourceStates.GenericRead));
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

    /// <summary>Resolves multisampled color and copies only the active bytes of each BGRA row.</summary>
    private static byte[] ReadBack(ShaderPipelineGpuFixture fixture, ID3D12Resource color,
        ResourceDescription colorDescription, uint samples, int width, int height)
    {
        var device = fixture.Device;
        var commands = fixture.Commands;
        var source = color;
        var description = colorDescription;
        if (samples > 1)
        {
            description = ResourceDescription.Texture2D(Format.B8G8R8A8_Typeless, (uint)width, (uint)height, 1, 1);
            source = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
                HeapFlags.None, description, ResourceStates.ResolveDest));
            commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
            commands.ResolveSubresource(source, 0, color, 0, ColorFormat);
            commands.ResourceBarrierTransition(source, ResourceStates.ResolveDest, ResourceStates.CopySource);
        }
        else
        {
            commands.ResourceBarrierTransition(color, ResourceStates.RenderTarget, ResourceStates.CopySource);
        }

        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(description, 0, 1, 0, footprints, new uint[1], new ulong[1], out var bytes);
        var readback = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest));
        commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0,
            new TextureCopyLocation(source));
        fixture.ExecuteAndWait();

        var pitch = checked((int)footprints[0].Footprint.RowPitch);
        var rowBytes = checked(width * 4);
        var result = new byte[checked(rowBytes * height)];
        var mapped = readback.Map<byte>(0, checked((int)bytes));
        try
        {
            for (var y = 0; y < height; y++)
            {
                mapped.Slice(y * pitch, rowBytes).CopyTo(result.AsSpan(y * rowBytes, rowBytes));
            }
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }

        return result;
    }
}
