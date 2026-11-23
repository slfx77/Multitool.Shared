// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owns immutable, source-exact auxiliary vertex streams shared by placements of each source primitive.</summary>
/// <remarks>
///     Construction preflights packed pages and their actual adapter allocation without creating a GPU resource.
///     The containing renderer registers this owner before Initialize, charges AllocationBytes against its geometry
///     budget, and proves retirement of every GPU reader before Dispose. Failed allocation or release remains owned.
/// </remarks>
internal sealed class SceneAttributeBuffers : IDisposable
{
    private const int ChunkBytes = 64 * 1024;
    private readonly List<(int Mesh, int Primitive, int Attribute)> _attributeKeys = [];
    private readonly Direct3D12Device _device;
    private readonly IReadOnlyList<int> _pageLengths;
    private readonly ScenePoseWorkspace _pose;
    private readonly Dictionary<(int Mesh, int Primitive, int Attribute), SceneUploadPacking.PackedRange> _ranges = [];
    private readonly RetiredResourceDisposal _resources = new();
    private readonly Dictionary<(int Mesh, int Primitive), NativeScenePrimitiveDrawRoute> _routes = [];
    private bool _initializationAttempted;
    private bool _initialized;
    private SceneUploadBuffer[] _pages = [];
    private bool _stopping;

    /// <summary>Checks explicit source coverage and plans one immutable range per selected source attribute identity.</summary>
    /// <param name="device">Initialized borrowed device retained by the renderer through successful retirement.</param>
    /// <param name="pose">Exact selected instance domain whose vertex order remains unchanged.</param>
    /// <param name="routePrimitives">Explicit application routes; source labels never identify a primitive or stream.</param>
    /// <exception cref="ArgumentNullException">A required input or route declaration is null.</exception>
    /// <exception cref="ArgumentException">A source primitive is routed more than once.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A route identity does not name a source primitive.</exception>
    /// <exception cref="InvalidDataException">A selected attribute's declared domain is inconsistent.</exception>
    /// <exception cref="NotSupportedException">Auxiliary geometry has no explicit route or a binding cannot be packed exactly.</exception>
    /// <exception cref="OverflowException">A byte length or complete allocation charge exceeds its native/managed domain.</exception>
    internal SceneAttributeBuffers(Direct3D12Device device, ScenePoseWorkspace pose,
        IReadOnlyList<NativeScenePrimitiveDrawRoute> routePrimitives)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(routePrimitives);
        device.VerifyAccess();
        if (!device.IsInitialized)
        {
            throw new InvalidOperationException("Attribute staging requires an initialized device.");
        }

        _device = device;
        _pose = pose;
        foreach (var route in routePrimitives)
        {
            ArgumentNullException.ThrowIfNull(route);
            if ((uint)route.MeshIndex >= (uint)pose.Document.Meshes.Count ||
                (uint)route.PrimitiveIndex >= (uint)pose.Document.Meshes[route.MeshIndex].Primitives.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(routePrimitives),
                    "A route names an absent source primitive.");
            }

            if (!_routes.TryAdd((route.MeshIndex, route.PrimitiveIndex), route))
            {
                throw new ArgumentException("Each source primitive can have only one draw route.",
                    nameof(routePrimitives));
            }
        }

        var lengths = new List<int>();
        var primitives = new HashSet<(int Mesh, int Primitive)>();
        var attributes = new HashSet<(int Mesh, int Primitive, int Attribute)>();
        foreach (var instance in pose.Instances)
        {
            var key = (instance.MeshIndex, instance.PrimitiveIndex);
            if (!primitives.Add(key))
            {
                continue;
            }

            var primitive = pose.Document.Meshes[key.MeshIndex].Primitives[key.PrimitiveIndex];
            if (!_routes.TryGetValue(key, out var route))
            {
                if (HasAuxiliaryGeometry(primitive))
                {
                    throw new NotSupportedException(
                        "Selected auxiliary source geometry requires an explicit draw route.");
                }

                continue;
            }

            foreach (var attributeIndex in route.Attributes.Select(static binding => binding.AttributeIndex))
            {
                var attributeKey = (key.MeshIndex, key.PrimitiveIndex, attributeIndex);
                if (!attributes.Add(attributeKey))
                {
                    continue;
                }

                var length = SceneAttributeVertexPacking.GetByteLength(primitive, attributeIndex);
                if (length <= 0)
                {
                    throw new InvalidDataException("An attribute draw requires a nonempty primitive vertex domain.");
                }

                _attributeKeys.Add(attributeKey);
                lengths.Add(length);
            }
        }

        var layout = SceneUploadPacking.Pack(lengths, SceneUploadPacking.PageBytes,
            SceneUploadPacking.RangeAlignment, CancellationToken.None);
        _pageLengths = layout.PageLengths;
        for (var index = 0; index < _attributeKeys.Count; index++)
        {
            _ranges.Add(_attributeKeys[index], layout.Ranges[index]);
        }

        ulong allocation = 0;
        foreach (var length in _pageLengths)
        {
            allocation = checked(allocation + SceneUploadBuffer.GetAllocationSize(device, length));
        }

        AllocationBytes = allocation;
    }

    /// <summary>Gets the complete adapter-reported immutable page allocation, available before any native allocation.</summary>
    internal ulong AllocationBytes { get; }

    /// <summary>Releases only caller-retired pages; failed releases remain reachable for explicit retry.</summary>
    /// <exception cref="AggregateException">A native page release failed and retains its original owner.</exception>
    public void Dispose()
    {
        _device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _pages = [];
        _initialized = false;
    }

    /// <summary>Creates owned packed pages and fills each range in bounded vertex-major chunks before publication.</summary>
    /// <param name="cancellationToken">Checked before allocation and before every unpublished chunk copy.</param>
    /// <exception cref="InvalidOperationException">Initialization was attempted before or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication; allocated pages remain owned.</exception>
    internal void Initialize(CancellationToken cancellationToken)
    {
        VerifyAlive();
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Attribute buffer initialization is one-shot.");
        }

        _initializationAttempted = true;
        cancellationToken.ThrowIfCancellationRequested();
        _pages = new SceneUploadBuffer[_pageLengths.Count];
        for (var page = 0; page < _pages.Length; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var buffer = new SceneUploadBuffer(_device);
            _resources.Add(buffer, "source attribute vertices");
            _pages[page] = buffer;
            buffer.Initialize(_pageLengths[page]);
        }

        if (_attributeKeys.Count != 0)
        {
            var chunk = new byte[ChunkBytes];
            foreach (var key in _attributeKeys)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var primitive = _pose.Document.Meshes[key.Mesh].Primitives[key.Primitive];
                var stride = primitive.Attributes[key.Attribute].ByteStride;
                var range = _ranges[key];
                var verticesPerChunk = ChunkBytes / stride;
                for (var firstVertex = 0; firstVertex < primitive.Vertices.Count;)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var count = Math.Min(verticesPerChunk, primitive.Vertices.Count - firstVertex);
                    var length = count * stride;
                    SceneAttributeVertexPacking.CopyVertices(primitive, key.Attribute, firstVertex,
                        chunk.AsSpan(0, length), cancellationToken);
                    _pages[range.Page].Write(chunk.AsSpan(0, length),
                        checked(range.Offset + firstVertex * stride));
                    firstVertex += count;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        _initialized = true;
    }

    /// <summary>Resolves the exact selected primitive's application route, independently of native allocation.</summary>
    /// <param name="instanceIndex">Original selected pose-instance ordinal.</param>
    /// <returns>The explicit primitive route, or null for ordinary stock geometry.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The instance ordinal is invalid.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal NativeScenePrimitiveDrawRoute? GetRoute(int instanceIndex)
    {
        VerifyAlive();
        var instance = GetInstance(instanceIndex);
        return _routes.GetValueOrDefault((instance.MeshIndex, instance.PrimitiveIndex));
    }

    /// <summary>Borrows an immutable full-stride view shared only by placements of the exact source primitive.</summary>
    /// <param name="instanceIndex">Original selected instance whose source primitive owns the stream.</param>
    /// <param name="attributeIndex">The explicitly requested source attribute ordinal.</param>
    /// <returns>The same native address, length and stride for every placement of this source attribute.</returns>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or the stream was not staged.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The instance or source attribute ordinal is invalid.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal VertexBufferView GetVertexView(int instanceIndex, int attributeIndex)
    {
        VerifyAlive();
        if (!_initialized)
        {
            throw new InvalidOperationException("Attribute staging is not initialized.");
        }

        var instance = GetInstance(instanceIndex);
        var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
        if ((uint)attributeIndex >= (uint)primitive.Attributes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(attributeIndex));
        }

        if (!_ranges.TryGetValue((instance.MeshIndex, instance.PrimitiveIndex, attributeIndex), out var range))
        {
            throw new InvalidOperationException("The source attribute was not requested by this draw route.");
        }

        return new VertexBufferView(checked(_pages[range.Page].GpuAddress + (ulong)range.Offset),
            checked((uint)range.Length), checked((uint)primitive.Attributes[attributeIndex].ByteStride));
    }

    /// <summary>Identifies retained source declarations which ordinary stock drawing may not silently discard.</summary>
    /// <param name="primitive">The exact immutable source primitive.</param>
    /// <returns>True when an explicit route must accept this source's auxiliary interpretation.</returns>
    private static bool HasAuxiliaryGeometry(ScenePrimitive primitive)
    {
        return primitive.Attributes.Count != 0 || primitive.PointIndices is not null || primitive.Faces is not null ||
               primitive.PrimaryColorAttributeIndex is not null || primitive.Purpose != ScenePrimitivePurpose.Render ||
               primitive.NormalProvenance is not null;
    }

    /// <summary>Returns only the original instance ordinal, never a name-based or placement-equivalent match.</summary>
    /// <param name="instanceIndex">Caller-selected exact pose instance.</param>
    /// <returns>The original node/mesh/primitive/skin identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The instance ordinal is outside the selected scene.</exception>
    private ScenePoseInstance GetInstance(int instanceIndex)
    {
        if ((uint)instanceIndex >= (uint)_pose.Instances.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        return _pose.Instances[instanceIndex];
    }

    /// <summary>Rejects stale native borrowing and access outside the device's serialized owner thread.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    private void VerifyAlive()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
    }
}
