// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns one line buffer for an admitted static collision wireframe.</summary>
internal sealed class SceneCollisionOverlay(Direct3D12Device device, NativeSceneCollisionOverlay source) : IDisposable
{
    private readonly SceneBufferUse _use = new(device);
    private readonly SceneUploadBuffer _vertices = new(device);

    internal void Initialize()
    {
        _vertices.Initialize(source.ByteLength);
        _vertices.Write(source.Vertices, use: _use);
    }

    internal void Draw(ID3D12GraphicsCommandList commands, ScenePipelineResources pipelines,
        Matrix4x4 viewProjection, NativeSceneColorDomain colorDomain, bool useRasterDepth)
    {
        device.VerifyRecording(commands);
        _use.EnlistRead();
        var pipeline = useRasterDepth ? pipelines.CollisionPipeline : pipelines.SelectionPipeline;
        SceneOverlayLines.Bind(commands, pipelines.RootSignature, pipeline, _vertices.GpuAddress, source.ByteLength);
        var startVertex = 0;
        foreach (var run in source.ColorRuns)
        {
            var color = NativeSceneColorPolicy.TargetColor(run.Color, colorDomain);
            SceneOverlayLines.Draw(commands, viewProjection, new Vector4(color, 1), run.VertexCount, startVertex);
            startVertex += run.VertexCount;
        }
    }

    public void Dispose() => _vertices.Dispose();
}
