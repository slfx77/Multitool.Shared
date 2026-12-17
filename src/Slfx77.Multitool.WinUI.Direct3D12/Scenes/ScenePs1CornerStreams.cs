// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The per-frame corner streams of the primitives a corner source touches: a bounded upload ring of one block per
///     frame slot, restaging only those primitives' placements.
/// </summary>
/// <remarks>
///     <para>
///         Each frame slot owns one persistently mapped upload block (<see cref="NativeBufferBlocks" />) of
///         <see cref="SlotBytes" />: room for every placement of every touched primitive, twice (a colour and an
///         inspection view in one recording), at <see cref="ScenePs1Corner.Stride" /> bytes a corner. The budget is the
///         device's whole allocation of such a block, measured with GetResourceAllocationInfo, times the slots
///         (<see cref="BudgetBytes" />); a rounded size would misjudge an adapter whose committed buffers align otherwise.
///         The host's frame slot is reused only after its previous submission completed, so a recording writes its slot
///         from the start (<see cref="BeginFrame" />) and the recording's end (<see cref="OnSubmissionOutcome" />, after
///         the route enlists this owner) closes it. Within one recording a placement drawn again with the same view
///         binds the range already written.
///     </para>
///     <para>
///         The source writes into managed scratch that is cleared first; the route checks the replaced channels are
///         finite and copies them into the slot. Untouched primitives are never written: Shared's posed geometry and
///         the stored streams draw them. A frame that needs more than its slot holds faults by name.
///     </para>
/// </remarks>
internal sealed class ScenePs1CornerStreams : IDisposable, ISubmissionParticipant
{
    /// <summary>The views one placement may be written for in one recording before the slot is full.</summary>
    internal const int ViewsPerPlacement = 2;

    private const ScenePs1CornerChannels AllChannels =
        ScenePs1CornerChannels.ClipPosition | ScenePs1CornerChannels.Color | ScenePs1CornerChannels.TexCoord;

    private readonly NativeBufferBlocks? _blocks;
    private readonly ModelDocument _document;
    private readonly int _frameSlots;
    private readonly byte[] _scratch;
    private readonly INativeScenePs1CornerSource _source;
    private readonly Dictionary<int, (Matrix4x4 ViewProjection, long Offset, int Bytes)> _staged = [];
    private readonly IReadOnlyDictionary<(int Mesh, int Primitive), ScenePs1CornerChannels> _targets;
    private long _corners;
    private long _cursor;
    private long _frames;
    private long _omitted;
    private long _placements;
    private long _reused;
    private int _slot = -1;

    /// <summary>Measures the ring and creates its blocks' owner; nothing is allocated until a slot is first written.</summary>
    /// <param name="device">The preparation device, borrowed until disposal.</param>
    /// <param name="document">The route's document.</param>
    /// <param name="source">The corner source.</param>
    /// <param name="targets">The checked targets (<see cref="ReadTargets" />).</param>
    /// <param name="frameSlots">The host's frame slots.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The slot count is not positive.</exception>
    /// <exception cref="InvalidOperationException">The adapter rejects the block description.</exception>
    internal ScenePs1CornerStreams(ID3D12Device device, ModelDocument document, INativeScenePs1CornerSource source,
        IReadOnlyDictionary<(int Mesh, int Primitive), ScenePs1CornerChannels> targets, int frameSlots)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frameSlots);
        _document = document;
        _source = source;
        _targets = targets;
        _frameSlots = frameSlots;
        var largest = 0;
        foreach (var (mesh, primitive) in targets.Keys)
        {
            largest = Math.Max(largest, document.Meshes[mesh].Primitives[primitive].Vertices.Count);
        }

        _scratch = new byte[checked(largest * ScenePs1Corner.Stride)];
        SlotBytes = CapacityOf(document, targets);
        if (SlotBytes == 0)
        {
            return;
        }

        var allocation = device.GetResourceAllocationInfo(0, ResourceDescription.Buffer((ulong)SlotBytes)).SizeInBytes;
        if (allocation is 0 or ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the PS1 corner stream block description.");
        }

        BudgetBytes = checked((long)allocation * frameSlots);
        _blocks = new NativeBufferBlocks(device, HeapType.Upload, BudgetBytes, frameSlots);
    }

    /// <summary>The usable bytes of one slot's block; zero when no node places a touched primitive.</summary>
    internal long SlotBytes { get; }

    /// <summary>The physical budget: the measured allocation of one block times the slots.</summary>
    internal long BudgetBytes { get; }

    /// <summary>The bytes the slots' blocks hold now.</summary>
    internal long AllocatedBytes => _blocks?.AllocatedBytes ?? 0;

    /// <summary>Whether a recording has begun and not yet ended.</summary>
    internal bool IsFrameOpen { get; private set; }

    /// <summary>What has been restaged so far.</summary>
    internal ScenePs1CornerStatistics Statistics => new(_frames, _placements, _corners, _reused, _omitted);

    /// <summary>Releases the blocks after Shared's retirement of their last draw.</summary>
    public void Dispose()
    {
        _blocks?.Dispose();
    }

    /// <summary>Closes the recording whose draws the slot served; its slot is reused only after it completes.</summary>
    /// <param name="outcome">The recording's outcome; every outcome closes it.</param>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        IsFrameOpen = false;
    }

    /// <summary>Checks a source's targets against the document the route plans.</summary>
    /// <remarks>
    ///     Every channel is accepted for either program kind. On a <see cref="ScenePs1GpuSurfaceKind.Display" /> surface
    ///     the corner colour is the linear colour that replaces COLOR_0 before the vertex stage converts it to display
    ///     values; the clip position and the texel address mean what they mean on a packet surface.
    /// </remarks>
    /// <param name="document">The document.</param>
    /// <param name="targets">The source's targets.</param>
    /// <param name="routed">Whether the route draws the document's primitives (it has PS1 GPU programs).</param>
    /// <returns>Each touched primitive's channels.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="NotSupportedException">A target names no routed primitive, repeats one or replaces nothing.</exception>
    internal static IReadOnlyDictionary<(int Mesh, int Primitive), ScenePs1CornerChannels> ReadTargets(
        ModelDocument document, IReadOnlyList<ScenePs1CornerTarget> targets, bool routed)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(targets);
        var read = new Dictionary<(int Mesh, int Primitive), ScenePs1CornerChannels>();
        foreach (var target in targets)
        {
            var label = $"The PS1 corner source's target mesh {target.MeshIndex} primitive {target.PrimitiveIndex}";
            if ((uint)target.MeshIndex >= (uint)document.Meshes.Count ||
                (uint)target.PrimitiveIndex >= (uint)document.Meshes[target.MeshIndex].Primitives.Count)
            {
                throw new NotSupportedException($"{label} is not a primitive of the document.");
            }

            if (!routed)
            {
                throw new NotSupportedException(
                    $"{label} is not drawn by the PS1 GPU route: the document has no PS1 GPU program.");
            }

            if (target.Channels == ScenePs1CornerChannels.None || (target.Channels & ~AllChannels) != 0)
            {
                throw new NotSupportedException(
                    $"{label} replaces {target.Channels}; a target replaces one or more of {AllChannels}.");
            }

            if (document.Meshes[target.MeshIndex].Primitives[target.PrimitiveIndex].Vertices.Count == 0)
            {
                throw new NotSupportedException($"{label} has no corners.");
            }

            if (!read.TryAdd((target.MeshIndex, target.PrimitiveIndex), target.Channels))
            {
                throw new NotSupportedException($"{label} is named twice.");
            }
        }

        return read.AsReadOnly();
    }

    /// <summary>The usable bytes of one slot: every placement of every touched primitive, for two views.</summary>
    /// <param name="document">The document.</param>
    /// <param name="targets">The touched primitives.</param>
    /// <returns>The bytes; zero when no node places a touched primitive.</returns>
    internal static long CapacityOf(ModelDocument document,
        IReadOnlyDictionary<(int Mesh, int Primitive), ScenePs1CornerChannels> targets)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(targets);
        long corners = 0;
        foreach (var node in document.Nodes)
        {
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            var primitives = document.Meshes[mesh].Primitives;
            for (var primitive = 0; primitive < primitives.Count; primitive++)
            {
                if (targets.ContainsKey((mesh, primitive)))
                {
                    corners = checked(corners + primitives[primitive].Vertices.Count);
                }
            }
        }

        return checked(corners * ScenePs1Corner.Stride * ViewsPerPlacement);
    }

    /// <summary>The channels a primitive's target replaces, or null when the source does not touch it.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="primitive">The primitive.</param>
    /// <returns>The channels or null.</returns>
    internal ScenePs1CornerChannels? ChannelsOf(int mesh, int primitive)
    {
        return _targets.TryGetValue((mesh, primitive), out var channels) ? channels : null;
    }

    /// <summary>Begins a recording on a frame slot whose previous submission has completed.</summary>
    /// <param name="slot">The host's frame slot.</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot is outside the ring.</exception>
    internal void BeginFrame(int slot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, _frameSlots);
        _slot = slot;
        _cursor = 0;
        _staged.Clear();
        IsFrameOpen = true;
        _frames++;
    }

    /// <summary>Has the source write one placement into the open slot, or binds what it wrote for the same view.</summary>
    /// <param name="placement">The draw of a touched primitive.</param>
    /// <returns>The placement's corner stream, or null when the source leaves the placement out.</returns>
    /// <exception cref="InvalidOperationException">
    ///     No recording is open, the source wrote a value that is not finite, or the frame needs more than the slot.
    /// </exception>
    /// <exception cref="ArgumentException">The placement's primitive is not a target.</exception>
    internal VertexBufferView? Stage(in ScenePs1CornerPlacement placement)
    {
        if (!IsFrameOpen)
        {
            throw new InvalidOperationException("The PS1 corner streams have no open recording.");
        }

        if (ChannelsOf(placement.MeshIndex, placement.PrimitiveIndex) is not { } channels)
        {
            throw new ArgumentException(
                $"Mesh {placement.MeshIndex} primitive {placement.PrimitiveIndex} is not a corner source target.",
                nameof(placement));
        }

        if (_staged.TryGetValue(placement.InstanceIndex, out var known) &&
            known.ViewProjection.Equals(placement.ViewProjection))
        {
            _reused++;
            return known.Bytes == 0 ? null : View(known.Offset, known.Bytes);
        }

        var primitive = _document.Meshes[placement.MeshIndex].Primitives[placement.PrimitiveIndex];
        var bytes = checked(primitive.Vertices.Count * ScenePs1Corner.Stride);
        var scratch = _scratch.AsSpan(0, bytes);
        scratch.Clear();
        var corners = MemoryMarshal.Cast<byte, ScenePs1Corner>(scratch);
        if (!_source.Write(new ScenePs1CornerFrame(_document, placement, channels, corners)))
        {
            _omitted++;
            _staged[placement.InstanceIndex] = (placement.ViewProjection, 0, 0);
            return null;
        }

        Check(corners, channels, placement);
        if (_cursor + bytes > SlotBytes)
        {
            throw new InvalidOperationException(
                $"The PS1 corner streams hold {SlotBytes} bytes a frame ({ViewsPerPlacement} views of every placement of every touched primitive); this recording needs more.");
        }

        var block = _blocks!.EnsureBlock(_slot, SlotBytes);
        Marshal.Copy(_scratch, 0, block.MappedPointer + checked((nint)_cursor), bytes);
        var offset = _cursor;
        _cursor += bytes;
        _placements++;
        _corners += primitive.Vertices.Count;
        _staged[placement.InstanceIndex] = (placement.ViewProjection, offset, bytes);
        return View(offset, bytes);
    }

    /// <summary>Faults a placement whose replaced channels are not finite.</summary>
    private static void Check(ReadOnlySpan<ScenePs1Corner> corners, ScenePs1CornerChannels channels,
        in ScenePs1CornerPlacement placement)
    {
        for (var index = 0; index < corners.Length; index++)
        {
            var corner = corners[index];
            var position = corner.ClipPosition;
            var surface = corner.SurfacePosition;
            var color = corner.Color;
            var finite = ((channels & ScenePs1CornerChannels.ClipPosition) == 0 ||
                          Finite(position.X, position.Y, position.Z, position.W, surface.X, surface.Y, surface.Z)) &&
                         ((channels & ScenePs1CornerChannels.Color) == 0 ||
                          Finite(color.X, color.Y, color.Z, color.W)) &&
                         ((channels & ScenePs1CornerChannels.TexCoord) == 0 ||
                          Finite(corner.TexCoord.X, corner.TexCoord.Y));
            if (!finite)
            {
                throw new InvalidOperationException(
                    $"The PS1 corner source wrote a value that is not finite at corner {index} of mesh {placement.MeshIndex} primitive {placement.PrimitiveIndex} (node {placement.NodeIndex}).");
            }
        }
    }

    /// <summary>Whether every value is finite.</summary>
    private static bool Finite(params ReadOnlySpan<float> values)
    {
        foreach (var value in values)
        {
            if (!float.IsFinite(value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The vertex view of a written range of the open slot.</summary>
    private VertexBufferView View(long offset, int bytes)
    {
        var block = _blocks!.EnsureBlock(_slot, SlotBytes);
        return new VertexBufferView(checked(block.Resource.GPUVirtualAddress + (ulong)offset), (uint)bytes,
            ScenePs1Corner.Stride);
    }
}
