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
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;
using Range = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>
///     Draws one palette light quad through the route's production inspection pipeline and constants, as the
///     whole-frame inspection pass binds them, for <see cref="NativeSceneInspectionCaptureGpuTests" />.
/// </summary>
/// <remarks>The route itself is not linked into these portable tests; this follows its Record for the inspection pass.</remarks>
internal static class ScenePaletteLightInspectionDraw
{
    /// <summary>
    ///     Draws the palette route's production inspection pipeline over one full-target quad into an integer target with
    ///     a D32 depth target, as the whole-frame pass binds them, and decodes the copy at the adapter's row pitch.
    /// </summary>
    /// <param name="warpOnly">Whether WARP is selected explicitly.</param>
    /// <param name="png">The palettized base image.</param>
    /// <param name="program">The program.</param>
    /// <param name="environment">The environment.</param>
    /// <param name="size">The target's width and height, one texel a pixel.</param>
    /// <param name="instancePlusOne">The instance word packed for the draw.</param>
    /// <param name="instances">The instance table the decoded words index.</param>
    /// <param name="token">Cancellation while preparing and decoding.</param>
    /// <param name="lensFade">The lens fade packed by the route.</param>
    /// <param name="viewportTranslation">The click viewport translation, zero for a whole-frame pass.</param>
    /// <returns>The decoded image.</returns>
    internal static NativeSceneInspectionImage Inspect(bool warpOnly, byte[] png, ScenePaletteLightProgram program,
        ScenePaletteLightEnvironment environment, int size, uint instancePlusOne,
        IReadOnlyList<ScenePoseInstance> instances, CancellationToken token, float lensFade = 0f,
        Vector2 viewportTranslation = default)
    {
        using var fixture = new ShaderPipelineGpuFixture(warpOnly);
        var device = fixture.Device;
        var commands = fixture.Commands;
        var material = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program, true);
        var document = Document([material], [png], [Quad(0)]);
        var layout = ScenePaletteLightInputLayout.Create(program);
        var data = ScenePaletteLightGpuData.Build(document, environment, [0], [(0, 0)], [], token);
        var pipelines = fixture.Own(new ShaderPipelineResources(device, 1));
        pipelines.Initialize(new VersionedRootSignatureDescription(ScenePaletteLightPipelines.CreateRootDescription()),
            cancellationToken: token);
        var source = ScenePaletteLightShaderCompileTests.Source();
        var vertex = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.VertexEntry,
            ScenePaletteLightPipelines.VertexProfile, ScenePaletteLightPipelines.Macros(layout.Signature));
        var pixel = ScenePaletteLightPipelines.Compile(source, ScenePaletteLightPipelines.InspectionEntry,
            ScenePaletteLightPipelines.PixelProfile);
        var pipeline = pipelines.CreateGraphics(0, ScenePaletteLightPipelines.Describe(pipelines.RootSignature, vertex,
            pixel, layout.Signature, true, false, true, false, 1, Format.B8G8R8A8_UNorm_SRgb, Format.D32_Float), token);
        var arena = Upload(fixture, data.Bytes);
        var vertices = Upload(fixture, Posed(document.Meshes[0].Primitives[0]));
        var indices = new byte[24];
        int[] order = [0, 1, 2, 0, 2, 3];
        for (var index = 0; index < order.Length; index++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(indices.AsSpan(index * 4), order[index]);
        }

        var indexBuffer = Upload(fixture, indices);
        var capture = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(256, ResourceFlags.AllowUnorderedAccess),
            ResourceStates.UnorderedAccess));
        var targetDescription = ResourceDescription.Texture2D(Format.R32G32B32A32_UInt, (uint)size, (uint)size, 1, 1,
            1, 0, ResourceFlags.AllowRenderTarget);
        var target = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, targetDescription, ResourceStates.RenderTarget));
        var depth = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, ResourceDescription.Texture2D(Format.D32_Float, (uint)size, (uint)size, 1, 1, 1, 0,
                ResourceFlags.AllowDepthStencil), ResourceStates.DepthWrite, new ClearValue(Format.D32_Float, 1f)));
        var targetViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.RenderTargetView, 1, false));
        targetViews.Initialize(token);
        var targetView = fixture.Own(targetViews.Allocate());
        device.CreateRenderTargetView(target, null, targetView.Cpu());
        var depthViews = fixture.Own(new ShaderDescriptorHeap(device, DescriptorHeapType.DepthStencilView, 1, false));
        depthViews.Initialize(token);
        var depthView = fixture.Own(depthViews.Allocate());
        device.CreateDepthStencilView(depth, new DepthStencilViewDescription
        {
            Format = Format.D32_Float, ViewDimension = DepthStencilViewDimension.Texture2D
        }, depthView.Cpu());

        commands.RSSetViewport(new Viewport(viewportTranslation.X, viewportTranslation.Y, size, size, 0, 1));
        commands.RSSetScissorRect(size, size);
        commands.OMSetRenderTargets(targetView.Cpu(), depthView.Cpu());
        commands.ClearRenderTargetView(targetView.Cpu(), new Color4(0, 0, 0, 0));
        commands.ClearDepthStencilView(depthView.Cpu(), ClearFlags.Depth, 1, 0);
        var words = ScenePaletteLightConstants.Pack(Matrix4x4.Identity, environment.EngineFromWorld, Vector3.Zero,
            -Vector3.UnitZ, Vector3.Zero, ScenePaletteLightConstants.Inspection, 0, data.MaterialOffsets[0],
            data.FaceTables.TryGetValue((0, 0), out var faces) ? faces : ScenePaletteLightConstants.None,
            ScenePaletteLightConstants.None, ScenePaletteLightConstants.None, instancePlusOne, 0, 0, 0, 0, lensFade,
            viewportTranslation: viewportTranslation);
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
        commands.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress,
            (uint)(4 * NativeSceneVertexLayout.Stride), (uint)NativeSceneVertexLayout.Stride));
        commands.IASetIndexBuffer(new IndexBufferView(indexBuffer.GPUVirtualAddress, 24, Format.R32_UInt));
        commands.DrawIndexedInstanced(6, 1, 0, 0, 0);

        commands.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.CopySource);
        var footprints = new PlacedSubresourceFootPrint[1];
        device.GetCopyableFootprints(targetDescription, 0, 1, 0, footprints, new uint[1], new ulong[1],
            out var bytes);
        var readback = fixture.Own(device.CreateCommittedResource<ID3D12Resource>(HeapProperties.ReadbackHeapProperties,
            HeapFlags.None, ResourceDescription.Buffer(bytes), ResourceStates.CopyDest));
        commands.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0,
            new TextureCopyLocation(target));
        fixture.ExecuteAndWait();
        var mapped = readback.Map<byte>(0, checked((int)bytes));
        try
        {
            return NativeSceneInspectionImage.Decode(mapped, checked((int)footprints[0].Offset),
                checked((int)footprints[0].Footprint.RowPitch), size, size, instances, token);
        }
        finally
        {
            readback.Unmap(0, new Range(0, 0));
        }
    }

    /// <summary>Writes the quad's corners into the posed vertex layout at depth one half.</summary>
    /// <param name="quad">The unit quad primitive.</param>
    /// <returns>Four posed vertices.</returns>
    private static byte[] Posed(ScenePrimitive quad)
    {
        var posed = new byte[4 * NativeSceneVertexLayout.Stride];
        for (var index = 0; index < 4; index++)
        {
            var vertex = quad.Vertices[index];
            var at = index * NativeSceneVertexLayout.Stride;
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at), vertex.Position.X);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 4), vertex.Position.Y);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + 8), .5f);
            BinaryPrimitives.WriteSingleLittleEndian(posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset),
                vertex.TexCoord.X);
            BinaryPrimitives.WriteSingleLittleEndian(
                posed.AsSpan(at + NativeSceneVertexLayout.BaseColorTexCoordOffset + 4), vertex.TexCoord.Y);
        }

        return posed;
    }

    /// <summary>Copies bytes into a new upload-heap buffer owned by the fixture.</summary>
    /// <param name="fixture">The owning fixture.</param>
    /// <param name="bytes">The contents.</param>
    /// <returns>The buffer.</returns>
    private static ID3D12Resource Upload(ShaderPipelineGpuFixture fixture, byte[] bytes)
    {
        var resource = fixture.Own(fixture.Device.CreateCommittedResource<ID3D12Resource>(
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
}
