// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Keeps the root signatures and pipelines created on one device, so a later owner on that device reuses them.</summary>
/// <remarks>
///     <para>
///         Memory only, for as long as the device owner keeps the library. A root signature is found again by its exact
///         serialized bytes and node mask. A pipeline is found again by its root signature, the exact bytes of every
///         shader stage and every other field of its description (<see cref="ShaderPipelineKey" />). A hit returns the
///         object the identical earlier request created; native pipeline state and root signatures cannot change after
///         creation, so it is the object a new creation would describe.
///     </para>
///     <para>
///         A description with a cached pipeline blob, or whose root signature this library did not create, is never
///         kept; its owner creates and releases it as before. <see cref="ShaderPipelineResources" /> created with this
///         library borrows what it returns and never releases it. The device owner disposes the library after proving
///         that the GPU has retired every use, and before it releases the device.
///     </para>
///     <para>
///         Nothing is evicted and nothing bounds the library: every distinct root signature and pipeline description
///         created on the device stays resident, with a copy of its shader bytecode and serialized root as its key,
///         until the device owner disposes the library. Owners that build descriptions from a fixed set of shaders and
///         states reach a fixed size; an owner that generates new shaders or states per scene grows the library for as
///         long as the device lives. <see cref="Statistics" /> shows the size and the reuse from any thread. All other
///         access belongs to the creating thread.
///     </para>
/// </remarks>
public sealed class ShaderPipelineLibrary : IDisposable
{
    private readonly ShaderContentIdentities _content = new();
    private readonly Dictionary<ShaderPipelineKey, ID3D12PipelineState> _pipelines = [];
    private readonly RetiredResourceDisposal _resources = new();
    private readonly Dictionary<ID3D12RootSignature, long> _rootIdentities = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(uint NodeMask, long Content), ID3D12RootSignature> _roots = [];
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private bool _disposed;
    private int _pipelineCount;
    private long _pipelineHits;
    private int _rootCount;
    private long _rootHits;

    /// <summary>Creates an empty library without allocating native objects.</summary>
    /// <param name="device">Borrowed device; its owner keeps it alive until this library's disposal succeeds.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    public ShaderPipelineLibrary(ID3D12Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        Device = device;
    }

    /// <summary>Gets the number of root signatures kept; zero once disposal begins.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    public int RootSignatureCount
    {
        get
        {
            VerifyAccess();
            return _roots.Count;
        }
    }

    /// <summary>Gets the number of pipelines kept; zero once disposal begins.</summary>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    public int PipelineCount
    {
        get
        {
            VerifyAccess();
            return _pipelines.Count;
        }
    }

    /// <summary>Gets what the library keeps now and how often it was reused; safe to read from any thread.</summary>
    /// <remarks>
    ///     Each figure is read on its own, so a reading taken while the creating thread adds objects may combine two
    ///     moments. Zero counts and bytes once disposal begins; the hit counts keep their totals.
    /// </remarks>
    public ShaderPipelineLibraryStatistics Statistics => new(Volatile.Read(ref _rootCount),
        Volatile.Read(ref _pipelineCount), Interlocked.Read(ref _rootHits), Interlocked.Read(ref _pipelineHits),
        _content.RetainedBytes);

    /// <summary>Gets the exact borrowed device object every kept object belongs to.</summary>
    internal ID3D12Device Device { get; }

    /// <summary>Closes lookup, then releases kept pipelines before kept root signatures; failures remain for retry.</summary>
    /// <remarks>
    ///     The caller proves first that the GPU has retired every use and that no owner will record with a kept object
    ///     again. Repeated calls retry only failed releases and leave the borrowed device untouched.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Disposal is on another thread.</exception>
    /// <exception cref="AggregateException">A native release failed and remains pending for another call.</exception>
    public void Dispose()
    {
        VerifyAccess();
        _disposed = true;
        Volatile.Write(ref _pipelineCount, 0);
        Volatile.Write(ref _rootCount, 0);
        _pipelines.Clear();
        _roots.Clear();
        _rootIdentities.Clear();
        _content.Clear();
        _resources.Dispose();
    }

    /// <summary>Returns the root signature an identical earlier request created, or creates and keeps one.</summary>
    /// <param name="nodeMask">Explicit native device-node mask.</param>
    /// <param name="signature">The serialized root signature, read during this call only.</param>
    /// <returns>A borrowed root signature that this library releases.</returns>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    internal ID3D12RootSignature GetOrCreateRootSignature(uint nodeMask, Blob signature)
    {
        ArgumentNullException.ThrowIfNull(signature);
        VerifyAvailable();
        var key = (nodeMask, _content.GetOrAdd(signature.AsMemory()));
        if (_roots.TryGetValue(key, out var root))
        {
            Interlocked.Increment(ref _rootHits);
            return root;
        }

        root = Device.CreateRootSignature(nodeMask, signature);
        Retain(root, "shared shader root signature", 1);
        _roots.Add(key, root);
        _rootIdentities.Add(root, _rootIdentities.Count + 1L);
        Volatile.Write(ref _rootCount, _roots.Count);
        return root;
    }

    /// <summary>Returns the pipeline an identical earlier description created, or creates and keeps one.</summary>
    /// <param name="description">A complete description; it is read during this call only.</param>
    /// <param name="pipeline">The borrowed pipeline, or null when the description is not kept here.</param>
    /// <returns>False, creating nothing, when the description has a cached blob or a root this library did not create.</returns>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    /// <remarks>Native creation failures propagate and keep nothing.</remarks>
    internal bool TryGetOrCreateGraphics(GraphicsPipelineStateDescription description,
        [NotNullWhen(true)] out ID3D12PipelineState? pipeline)
    {
        ArgumentNullException.ThrowIfNull(description);
        VerifyAvailable();
        pipeline = null;
        if (description.CachedPSO.CachedBlob != IntPtr.Zero || !TryGetRootIdentity(description.RootSignature,
                out var rootIdentity))
        {
            return false;
        }

        var key = ShaderPipelineKey.ForGraphics(rootIdentity, description, _content);
        if (_pipelines.TryGetValue(key, out pipeline))
        {
            Interlocked.Increment(ref _pipelineHits);
        }
        else
        {
            pipeline = Keep(key, Device.CreateGraphicsPipelineState(description));
        }

        return true;
    }

    /// <summary>Returns the compute pipeline an identical earlier description created, or creates and keeps one.</summary>
    /// <param name="description">A complete description; it is read during this call only.</param>
    /// <param name="pipeline">The borrowed pipeline, or null when the description is not kept here.</param>
    /// <returns>False, creating nothing, when the description has a cached blob or a root this library did not create.</returns>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <exception cref="InvalidOperationException">Access is on another thread.</exception>
    /// <remarks>Native creation failures propagate and keep nothing.</remarks>
    internal bool TryGetOrCreateCompute(ComputePipelineStateDescription description,
        [NotNullWhen(true)] out ID3D12PipelineState? pipeline)
    {
        ArgumentNullException.ThrowIfNull(description);
        VerifyAvailable();
        pipeline = null;
        if (description.CachedPSO.CachedBlob != IntPtr.Zero || !TryGetRootIdentity(description.RootSignature,
                out var rootIdentity))
        {
            return false;
        }

        var key = ShaderPipelineKey.ForCompute(rootIdentity, description, _content);
        if (_pipelines.TryGetValue(key, out pipeline))
        {
            Interlocked.Increment(ref _pipelineHits);
        }
        else
        {
            pipeline = Keep(key, Device.CreateComputePipelineState(description));
        }

        return true;
    }

    /// <summary>Finds the number of a root signature this library created.</summary>
    /// <param name="root">The description's root signature, or null.</param>
    /// <param name="identity">The root's number, or zero.</param>
    /// <returns>True only for the exact root object this library returned.</returns>
    private bool TryGetRootIdentity(ID3D12RootSignature? root, out long identity)
    {
        identity = 0;
        return root is not null && _rootIdentities.TryGetValue(root, out identity);
    }

    /// <summary>Registers a new pipeline's release and publishes it under its key.</summary>
    /// <param name="key">The description's key.</param>
    /// <param name="pipeline">A pipeline just created on the library's device.</param>
    /// <returns>The same pipeline.</returns>
    private ID3D12PipelineState Keep(ShaderPipelineKey key, ID3D12PipelineState pipeline)
    {
        Retain(pipeline, "shared shader pipeline", 0);
        _pipelines.Add(key, pipeline);
        Volatile.Write(ref _pipelineCount, _pipelines.Count);
        return pipeline;
    }

    /// <summary>Transfers a newly created native object to the release collection, releasing it if the transfer fails.</summary>
    /// <param name="created">The new native object.</param>
    /// <param name="label">Diagnostic ownership label.</param>
    /// <param name="stage">Zero for pipelines; one for root signatures, which pipelines depend on.</param>
    private void Retain(IDisposable created, string label, int stage)
    {
        try
        {
            _resources.Add(created, label, stage);
        }
        catch
        {
            created.Dispose();
            throw;
        }
    }

    /// <summary>Rejects lookup after disposal begins and access from another thread.</summary>
    private void VerifyAvailable()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>Enforces the creating thread's ownership before observing or changing state.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Shader pipeline libraries belong to their creating thread.");
        }
    }
}
