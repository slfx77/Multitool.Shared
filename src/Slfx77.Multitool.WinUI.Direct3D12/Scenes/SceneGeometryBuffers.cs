using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns transactional posed vertex banks and source-exact 32-bit indices for a selected scene.</summary>
/// <remarks>
///     Register this owner before Initialize. Retirement of GPU users must precede disposal.
///     Each node/primitive placement has separate posed vertices in each bank; immutable index ranges are shared
///     only for the same source mesh/primitive identity. A failed upload never publishes a partial pose.
///     Ranges are packed into upload pages (<see cref="SceneUploadPacking" />): each bank packs every placement's
///     vertex range in instance order, and one page set packs every distinct index range in first-use order, each
///     range starting on a 256-byte boundary, a page holding at most 64 MiB unless one range alone is larger. Every
///     placement keeps its own range, and so its own address, in each bank. The budget charges the adapter-reported
///     allocation of every page, so a scene of thousands of small placements is charged its bytes and not one
///     placement granule per range.
/// </remarks>
/// <param name="device">Borrowed native device retained by the containing viewport session.</param>
/// <param name="pose">Exact immutable document and selected instance domain supplied by its pose workspace.</param>
internal sealed class SceneGeometryBuffers(Direct3D12Device device, ScenePoseWorkspace pose) : IDisposable
{
    private readonly SceneBufferUse[] _bankUses = [new(device), new(device)];
    private readonly Dictionary<(int Mesh, int Primitive), SceneUploadPacking.PackedRange> _indices = [];
    private readonly RetiredResourceDisposal _resources = new();
    private SceneUploadBuffer[] _indexPages = [];
    private bool _initializationAttempted;
    private bool _initialized;
    private int _nextInstance;
    private int _publishedBank;
    private bool _staging;
    private int _stagingBank;
    private CancellationToken _stagingCancellationToken;
    private long _stagingVersion;
    private bool _stopping;
    private SceneUploadBuffer[][] _vertexPages = [];
    private IReadOnlyList<SceneUploadPacking.PackedRange> _vertexRanges = [];

    /// <summary>Gets the caller's positive sample revision whose entire vertex bank has been published.</summary>
    internal long PoseVersion { get; private set; }

    /// <summary>Gets whether one complete pose can be drawn.</summary>
    internal bool HasPose => PoseVersion != 0;

    /// <summary>Gets adapter-reported committed buffer bytes for both vertex banks' pages and the index pages.</summary>
    /// <remarks>
    ///     This excludes the device, swap chain, descriptors, texture/depth resources, CPU pose/normal
    ///     workspaces, managed object headers and driver bookkeeping; those require separate owner budgets.
    /// </remarks>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>Releases only after the containing native session has proved all GPU users retired.</summary>
    /// <exception cref="AggregateException">A native release failed; the resource graph remains owned for retry.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _vertexPages = [];
        _vertexRanges = [];
        _indexPages = [];
        _indices.Clear();
        PoseVersion = 0;
    }

    /// <summary>Checks the complete aligned allocation budget before creating any native scene buffer.</summary>
    /// <param name="maximumAllocationBytes">Maximum adapter-reported committed bytes for this buffer graph.</param>
    /// <param name="cancellationToken">Cancellation checked during preflight, allocations and index upload.</param>
    /// <exception cref="InvalidOperationException">Initialization was already attempted or vertex layout differs.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The admitted graph exceeds the supplied budget.</exception>
    /// <exception cref="OverflowException">Any byte count exceeds its checked managed/native domain.</exception>
    /// <exception cref="OperationCanceledException">Cancellation occurs; incomplete allocations remain owned.</exception>
    internal void Initialize(ulong maximumAllocationBytes, CancellationToken cancellationToken)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Scene buffer initialization is one-shot.");
        }

        _initializationAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        if (Unsafe.SizeOf<SceneGpuVertex>() != SceneGpuVertex.Stride)
        {
            throw new InvalidOperationException("The native scene vertex layout differs from its declared stride.");
        }

        var instances = pose.Instances;
        var vertexLengths = new int[instances.Count];
        var indexKeys = new List<(int Mesh, int Primitive)>();
        var indexLengths = new List<int>();
        var known = new HashSet<(int Mesh, int Primitive)>();
        for (var instanceIndex = 0; instanceIndex < instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = instances[instanceIndex];
            var primitive = GetPrimitive(instance);
            vertexLengths[instanceIndex] = checked(primitive.Vertices.Count * SceneGpuVertex.Stride);
            var key = (instance.MeshIndex, instance.PrimitiveIndex);
            if (!known.Add(key))
            {
                continue;
            }

            indexKeys.Add(key);
            indexLengths.Add(checked(primitive.Indices.Count * sizeof(uint)));
        }

        var vertexLayout = SceneUploadPacking.Pack(vertexLengths, SceneUploadPacking.PageBytes,
            SceneUploadPacking.RangeAlignment,
            cancellationToken);
        var indexLayout = SceneUploadPacking.Pack(indexLengths, SceneUploadPacking.PageBytes,
            SceneUploadPacking.RangeAlignment,
            cancellationToken);
        ulong total = 0;
        foreach (var length in vertexLayout.PageLengths)
        {
            total = Charge(total, checked(2 * SceneUploadBuffer.GetAllocationSize(device, length)),
                maximumAllocationBytes);
        }

        foreach (var length in indexLayout.PageLengths)
        {
            total = Charge(total, SceneUploadBuffer.GetAllocationSize(device, length), maximumAllocationBytes);
        }

        AllocationBytes = total;
        _vertexRanges = vertexLayout.Ranges;
        _vertexPages =
        [
            new SceneUploadBuffer[vertexLayout.PageLengths.Count], new SceneUploadBuffer[vertexLayout.PageLengths.Count]
        ];
        for (var bank = 0; bank < _vertexPages.Length; bank++)
        {
            for (var page = 0; page < vertexLayout.PageLengths.Count; page++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var buffer = new SceneUploadBuffer(device);
                _resources.Add(buffer, "posed scene vertices");
                _vertexPages[bank][page] = buffer;
                buffer.Initialize(vertexLayout.PageLengths[page]);
            }
        }

        _indexPages = new SceneUploadBuffer[indexLayout.PageLengths.Count];
        for (var page = 0; page < _indexPages.Length; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new SceneUploadBuffer(device);
            _resources.Add(buffer, "source triangle indices");
            _indexPages[page] = buffer;
            buffer.Initialize(indexLayout.PageLengths[page]);
        }

        Span<uint> chunk = stackalloc uint[256];
        for (var entry = 0; entry < indexKeys.Count; entry++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = indexKeys[entry];
            var range = indexLayout.Ranges[entry];
            _indices.Add(key, range);
            var buffer = _indexPages[range.Page];
            var source = pose.Document.Meshes[key.Mesh].Primitives[key.Primitive].Indices;
            for (var offset = 0; offset < source.Count;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(chunk.Length, source.Count - offset);
                for (var index = 0; index < count; index++)
                {
                    chunk[index] = checked((uint)source[offset + index]);
                }

                buffer.Write(chunk[..count], checked(range.Offset + offset * sizeof(uint)));
                offset += count;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        _initialized = true;
    }

    /// <summary>Starts a new private bank, replacing any canceled or failed unpublished upload.</summary>
    /// <param name="poseVersion">
    ///     Positive complete sample revision; paired workspaces use their owner's revision, not a
    ///     pair-local pose version.
    /// </param>
    /// <param name="cancellationToken">One token retained through staging and checked immediately before publication.</param>
    /// <exception cref="ArgumentOutOfRangeException">The version is not positive.</exception>
    /// <exception cref="InvalidOperationException">Native initialization or prior GPU retirement is not proven.</exception>
    /// <exception cref="OperationCanceledException">The new transaction is canceled before staging begins.</exception>
    internal void BeginPose(long poseVersion, CancellationToken cancellationToken)
    {
        VerifyReady();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(poseVersion);
        cancellationToken.ThrowIfCancellationRequested();
        var stagingBank = HasPose ? 1 - _publishedBank : 0;
        _bankUses[stagingBank].PrepareWrite(device);
        cancellationToken.ThrowIfCancellationRequested();
        _stagingBank = stagingBank;
        _stagingVersion = poseVersion;
        _stagingCancellationToken = cancellationToken;
        _nextInstance = 0;
        _staging = true;
    }

    /// <summary>Packs one complete original-order instance using a fixed 28 KiB CPU chunk.</summary>
    /// <param name="instanceIndex">Next exact instance index in ascending selected-scene order.</param>
    /// <param name="positions">World positions from the complete source pose named in BeginPose.</param>
    /// <param name="normals">World normals from that exact same pose, including explicit zero sentinels.</param>
    /// <param name="sampledWorld">
    ///     The exact sampled node transform for a rigid authored basis. Null borrows
    ///     the retained workspace's current transform and is valid only when it produced the supplied positions/normals.
    /// </param>
    /// <param name="worldTangents">Optional complete forward-transformed tangent domain from the same normal sample.</param>
    /// <param name="worldBitangents">Matching complete bitangent domain from that sample.</param>
    /// <param name="sampledPose">
    ///     The exact published pose for animated texture-layer transforms; null retains immutable
    ///     coordinates.
    /// </param>
    /// <exception cref="InvalidOperationException">
    ///     No upload is active, the instance is out of sequence, or a deformed
    ///     authored basis is absent.
    /// </exception>
    /// <param name="surface">Color and primary coordinates sampled once for this entire pose.</param>
    /// <exception cref="ArgumentException">Vertex domains differ from the primitive or a sampled surface is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">The upload is canceled before completing this instance.</exception>
    /// <remarks>
    ///     Production rendering supplies the same published normal workspace's complete basis.
    ///     Rigid callers may still supply the exact sampled world matrix. Deformed authored bases require
    ///     their evaluated vectors; no current-workspace matrix is substituted for a different sample.
    /// </remarks>
    internal void StageInstance(int instanceIndex, ReadOnlySpan<Vector3> positions,
        ReadOnlySpan<Vector3> normals, Matrix4x4? sampledWorld = null,
        ReadOnlySpan<Vector3> worldTangents = default, ReadOnlySpan<Vector3> worldBitangents = default,
        ScenePoseWorkspace? sampledPose = null, NativeSceneSurfaceFrame? surface = null)
    {
        VerifyReady();
        if (!_staging || instanceIndex != _nextInstance || (uint)instanceIndex >= (uint)pose.Instances.Count)
        {
            throw new InvalidOperationException("Scene instances must be staged once in their exact source order.");
        }

        var instance = pose.Instances[instanceIndex];
        var primitive = GetPrimitive(instance);
        if (positions.Length != primitive.Vertices.Count || normals.Length != positions.Length)
        {
            throw new ArgumentException("Posed attributes differ from the original vertex domain.");
        }

        var hasSampledBasis = !worldTangents.IsEmpty || !worldBitangents.IsEmpty;
        if (hasSampledBasis && (worldTangents.Length != positions.Length || worldBitangents.Length != positions.Length))
        {
            throw new ArgumentException("The sampled tangent basis differs from the original vertex domain.");
        }

        if (hasSampledBasis && primitive.Tangents is null)
        {
            throw new ArgumentException("A sampled tangent basis requires authored source tangents.");
        }

        var tangents = primitive.Tangents;
        if (!hasSampledBasis && tangents is not null &&
            (instance.SkinIndex is not null || primitive.MorphTargets.Count != 0))
        {
            throw new InvalidOperationException("Deformed authored tangents require their complete sampled basis.");
        }

        var world = Matrix4x4.Identity;
        if (!hasSampledBasis && tangents is not null)
        {
            if (tangents.Values.Count != primitive.Vertices.Count)
            {
                throw new ArgumentException("Authored tangents differ from the original vertex domain.");
            }

            if (sampledWorld is { } supplied)
            {
                world = supplied;
            }
            else
            {
                if (!pose.HasPose)
                {
                    throw new InvalidOperationException("A rigid tangent basis requires a sampled world transform.");
                }

                world = pose.WorldMatrices.Span[instance.NodeIndex];
            }
        }

        var material = primitive.MaterialIndex is { } materialIndex ? pose.Document.Materials[materialIndex] : null;
        if (sampledPose is not null && (!ReferenceEquals(sampledPose.Document, pose.Document) ||
                                        sampledPose.SceneIndex != pose.SceneIndex))
        {
            throw new ArgumentException("Texture sampling requires the same exact scene document and selection.",
                nameof(sampledPose));
        }

        var sampled = surface is null ? default : surface(instance.MeshIndex, instance.PrimitiveIndex).Span;
        if (!sampled.IsEmpty && sampled.Length != positions.Length)
        {
            throw new ArgumentException("Sampled surfaces must cover the primitive's complete vertex domain.", nameof(surface));
        }

        var textureCoordinates =
            new SceneTextureCoordinateSelection(primitive, material, sampledPose, primitive.MaterialIndex ?? -1);
        Span<SceneGpuVertex> chunk = stackalloc SceneGpuVertex[256];
        for (var offset = 0; offset < positions.Length;)
        {
            _stagingCancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(chunk.Length, positions.Length - offset);
            for (var index = 0; index < count; index++)
            {
                var sourceIndex = offset + index;
                var vertex = primitive.Vertices[sourceIndex];
                if (!sampled.IsEmpty)
                {
                    vertex = sampled[sourceIndex].Apply(vertex);
                }

                var selectedCoordinates = textureCoordinates.Read(sourceIndex, vertex.TexCoord);
                chunk[index] = hasSampledBasis
                    ? new SceneGpuVertex(positions[sourceIndex], normals[sourceIndex], vertex.Color, vertex.TexCoord,
                        worldTangents[sourceIndex], worldBitangents[sourceIndex], selectedCoordinates)
                    : tangents is null
                        ? new SceneGpuVertex(positions[sourceIndex], normals[sourceIndex], vertex.Color,
                            vertex.TexCoord,
                            textureCoordinates: selectedCoordinates)
                        : SceneGpuVertex.FromRigidBasis(vertex, positions[sourceIndex], normals[sourceIndex],
                            tangents.Values[sourceIndex], world, selectedCoordinates);
            }

            var range = _vertexRanges[instanceIndex];
            _vertexPages[_stagingBank][range.Page].Write(chunk[..count],
                checked(range.Offset + offset * SceneGpuVertex.Stride), _bankUses[_stagingBank]);
            offset += count;
        }

        _stagingCancellationToken.ThrowIfCancellationRequested();
        _nextInstance++;
    }

    /// <summary>Publishes only after every selected instance has a complete matching posed buffer.</summary>
    /// <exception cref="InvalidOperationException">No upload is active or an instance is incomplete.</exception>
    /// <exception cref="OperationCanceledException">The retained token is canceled at the final publication check.</exception>
    internal void CommitPose()
    {
        VerifyReady();
        if (!_staging || _nextInstance != pose.Instances.Count)
        {
            throw new InvalidOperationException("A partial scene pose cannot be published.");
        }

        _stagingCancellationToken.ThrowIfCancellationRequested();
        _publishedBank = _stagingBank;
        PoseVersion = _stagingVersion;
        _staging = false;
    }

    /// <summary>Retains the published bank's exact last-use fence before recording any of its draw or copy commands.</summary>
    internal void EnlistRead()
    {
        VerifyReady();
        if (!HasPose)
        {
            throw new InvalidOperationException("No complete pose bank is available for recording.");
        }

        _bankUses[_publishedBank].EnlistRead();
    }

    /// <summary>Returns the full-float vertex view for an exact placement in the complete published bank.</summary>
    /// <param name="instanceIndex">Selected source instance index.</param>
    /// <returns>A borrowed native view valid until the bank is reused after a later publication.</returns>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The instance is outside the selected scene.</exception>
    internal VertexBufferView GetVertexView(int instanceIndex)
    {
        VerifyReady();
        if (!HasPose)
        {
            throw new InvalidOperationException("The scene has no complete native pose.");
        }

        if ((uint)instanceIndex >= (uint)pose.Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        var range = _vertexRanges[instanceIndex];
        var page = _vertexPages[_publishedBank][range.Page];
        return new VertexBufferView(checked(page.GpuAddress + (ulong)range.Offset), checked((uint)range.Length),
            SceneGpuVertex.Stride);
    }

    /// <summary>Returns the original triangle order as R32_UINT without narrowing high vertex indices.</summary>
    /// <param name="instanceIndex">Exact selected placement whose source primitive defines the index buffer.</param>
    /// <returns>The borrowed immutable native index view.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The instance is outside the selected scene.</exception>
    internal IndexBufferView GetIndexView(int instanceIndex)
    {
        VerifyReady();
        if ((uint)instanceIndex >= (uint)pose.Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        var instance = pose.Instances[instanceIndex];
        var range = _indices[(instance.MeshIndex, instance.PrimitiveIndex)];
        var page = _indexPages[range.Page];
        return new IndexBufferView(checked(page.GpuAddress + (ulong)range.Offset), checked((uint)range.Length),
            Format.R32_UInt);
    }

    /// <summary>Returns the upload page and range one bank holds a placement's posed vertices in, for native readback probes.</summary>
    /// <param name="bank">The bank, 0 or 1.</param>
    /// <param name="instanceIndex">Selected source instance index.</param>
    /// <returns>The borrowed page, valid until disposal, and the placement's range in it.</returns>
    /// <exception cref="InvalidOperationException">The graph is not initialized.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The bank or instance is outside the graph.</exception>
    internal (SceneUploadBuffer Page, SceneUploadPacking.PackedRange Range) GetVertexStorage(int bank,
        int instanceIndex)
    {
        VerifyReady();
        if ((uint)bank >= (uint)_vertexPages.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(bank));
        }

        if ((uint)instanceIndex >= (uint)_vertexRanges.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        var range = _vertexRanges[instanceIndex];
        return (_vertexPages[bank][range.Page], range);
    }

    /// <summary>Returns the upload page and range of a placement's immutable source indices, for native readback probes.</summary>
    /// <param name="instanceIndex">Selected source instance index; placements of one primitive share the range.</param>
    /// <returns>The borrowed page, valid until disposal, and the primitive's index range in it.</returns>
    /// <exception cref="InvalidOperationException">The graph is not initialized.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The instance is outside the selected scene.</exception>
    internal (SceneUploadBuffer Page, SceneUploadPacking.PackedRange Range) GetIndexStorage(int instanceIndex)
    {
        VerifyReady();
        if ((uint)instanceIndex >= (uint)pose.Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        var instance = pose.Instances[instanceIndex];
        var range = _indices[(instance.MeshIndex, instance.PrimitiveIndex)];
        return (_indexPages[range.Page], range);
    }

    /// <summary>Adds one charge to the running total, refusing before any resource exists once it passes the budget.</summary>
    /// <param name="total">The bytes charged so far.</param>
    /// <param name="bytes">The adapter-reported bytes of the next allocation.</param>
    /// <param name="maximumAllocationBytes">The budget.</param>
    /// <returns>The new total.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The total passes the budget.</exception>
    /// <exception cref="OverflowException">The total exceeds UInt64.</exception>
    private static ulong Charge(ulong total, ulong bytes, ulong maximumAllocationBytes)
    {
        var next = checked(total + bytes);
        if (next > maximumAllocationBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumAllocationBytes),
                "The complete scene buffer graph exceeds its native allocation budget.");
        }

        return next;
    }

    /// <summary>Resolves only exact source indices; duplicate labels never participate in resource identity.</summary>
    /// <param name="instance">Instance already validated by the exact pose workspace.</param>
    /// <returns>The immutable source primitive.</returns>
    private ScenePrimitive GetPrimitive(ScenePoseInstance instance)
    {
        return pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
    }

    /// <summary>Rejects use outside the owner thread or after partial initialization or retirement.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The complete allocation graph is unavailable.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The scene buffer graph is not initialized.");
        }
    }
}
