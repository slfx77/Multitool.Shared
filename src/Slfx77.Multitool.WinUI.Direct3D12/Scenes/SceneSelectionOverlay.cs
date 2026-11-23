using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws Bethesda's orange selection box from the selected placement's current geometry.</summary>
/// <remarks>
///     The scene owns this fixed upload before initialization and releases it only after GPU retirement.
///     Positions use the same published pose and camera correction as the visible scene. This overlay neither
///     owns selection nor performs picking; depth is disabled so a retained selection stays identifiable.
/// </remarks>
/// <param name="device">Borrowed shared native device whose lifetime encloses this owner.</param>
internal sealed class SceneSelectionOverlay(Direct3D12Device device) : IDisposable
{
    /// <summary>Logical bytes for twelve independent edges with full-float world positions.</summary>
    internal const int ByteLength = SceneSelectionGeometry.EdgeVertexCount * 12;

    /// <summary>Two disjoint ranges share one aligned allocation without doubling its physical footprint.</summary>
    internal const int AllocationByteLength = 2 * ByteLength;

    private readonly SceneBufferUse[] _uses = [new(device), new(device)];

    private readonly SceneUploadBuffer _vertices = new(device);
    private int _publishedSlot;
    private bool _visible;

    /// <summary>Releases the caller-retired upload; failed native release remains owned for retry.</summary>
    public void Dispose()
    {
        _visible = false;
        _vertices.Dispose();
    }

    /// <summary>Creates one fixed allocation already reserved within the scene's geometry budget.</summary>
    internal void Initialize()
    {
        _vertices.Initialize(AllocationByteLength);
    }

    /// <summary>Refreshes the twelve edges before recording, after the previous GPU readers retire.</summary>
    /// <param name="pose">Exact complete pose used by the forthcoming scene draw.</param>
    /// <param name="nodeIndex">Original placement index, or null to hide the retained outline.</param>
    /// <param name="presentation">Matching published camera-dependent visibility and corrections, when present.</param>
    /// <remarks>
    ///     Absent, sky and currently hidden geometry produce no box. Singular transforms use actual
    ///     world bounds supplied by the shared geometry helper, never an invented selection volume.
    /// </remarks>
    internal void Prepare(ScenePoseWorkspace pose, int? nodeIndex, ScenePresentationWorkspace? presentation)
    {
        _visible = false;
        if (nodeIndex is not { } node || !SceneSelectionGeometry.TryGetBounds(pose, node, presentation, out var bounds))
        {
            return;
        }

        Span<Vector3> vertices = stackalloc Vector3[SceneSelectionGeometry.EdgeVertexCount];
        SceneSelectionGeometry.WriteEdges(bounds, vertices);
        var next = 1 - _publishedSlot;
        _vertices.Write(vertices, next * ByteLength, _uses[next]);
        _publishedSlot = next;
        _visible = true;
    }

    /// <summary>Records the final line pass without changing scene materials, selection or the playback clock.</summary>
    /// <param name="commands">Current recorder owned by the enclosing scene frame.</param>
    /// <param name="pipeline">Borrowed initialized scene pipeline family, including its selection variant.</param>
    /// <param name="viewProjection">The same world-to-clip camera matrix used by the visible world.</param>
    /// <param name="colorDomain">The immutable target arithmetic, preserving the selection color's linear UI definition.</param>
    internal unsafe void Draw(ID3D12GraphicsCommandList commands, ScenePipelineResources pipeline,
        Matrix4x4 viewProjection, NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb)
    {
        if (!_visible)
        {
            return;
        }

        device.VerifyRecording(commands);
        _uses[_publishedSlot].EnlistRead();
        var color = NativeSceneColorPolicy.TargetColor(new Vector3(1, 0.6f, 0.1f), colorDomain);
        var constants = new SceneShaderConstants(viewProjection, new Vector4(color, 0.95f),
            default, default, default);
        commands.SetGraphicsRootSignature(pipeline.RootSignature);
        commands.SetPipelineState(pipeline.SelectionPipeline);
        commands.SetGraphicsRoot32BitConstants(ScenePipelineResources.ConstantsRootParameter,
            SceneShaderConstants.DwordCount, &constants, 0);
        commands.IASetPrimitiveTopology(PrimitiveTopology.LineList);
        var view = new VertexBufferView(_vertices.GpuAddress + (ulong)(_publishedSlot * ByteLength), ByteLength, 12);
        commands.IASetVertexBuffers(0, 1, &view);
        commands.DrawInstanced(SceneSelectionGeometry.EdgeVertexCount, 1, 0, 0);
    }
}
