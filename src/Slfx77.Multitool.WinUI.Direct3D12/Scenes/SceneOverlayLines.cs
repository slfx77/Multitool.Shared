// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws world-space line pairs with the native scene's overlay shader layout.</summary>
internal static class SceneOverlayLines
{
    internal static unsafe void Draw(ID3D12GraphicsCommandList commands, ID3D12RootSignature rootSignature,
        ID3D12PipelineState pipeline, Matrix4x4 viewProjection, Vector4 color, ulong gpuAddress,
        int byteLength, int vertexCount)
    {
        var constants = new SceneShaderConstants(viewProjection, color, default, default, default);
        commands.SetGraphicsRootSignature(rootSignature);
        commands.SetPipelineState(pipeline);
        commands.SetGraphicsRoot32BitConstants(ScenePipelineResources.ConstantsRootParameter,
            SceneShaderConstants.DwordCount, &constants, 0);
        commands.IASetPrimitiveTopology(PrimitiveTopology.LineList);
        var view = new VertexBufferView(gpuAddress, (uint)byteLength, 12);
        commands.IASetVertexBuffers(0, 1, &view);
        commands.DrawInstanced((uint)vertexCount, 1, 0, 0);
    }
}
