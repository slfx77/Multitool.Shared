// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Owns a bounded pipeline family and either its root signature or a dependency on another family's root.</summary>
/// <remarks>
///     The caller retains this owner before initialization and keeps the borrowed device alive until disposal succeeds.
///     All access is on the creating thread. This class neither submits work nor proves GPU retirement: callers must
///     drain every recorded/submitted user, or establish device removal, before disposal. Handles returned here are
///     borrowed and must not be disposed separately. Layouts, shader stages, formats and render state are application
///     declarations; no scene ABI, fallback shader or implicit command binding is imposed. Given a
///     <see cref="ShaderPipelineLibrary" />, the root signature and every pipeline the library keeps are borrowed from it,
///     so an identical earlier owner's objects are reused instead of created again, and disposal leaves them to the
///     library. Without one, this owner creates and releases every native object itself.
/// </remarks>
public sealed class ShaderPipelineResources : IDisposable
{
    private readonly bool[] _borrowed;
    private readonly ID3D12Device _device;
    private readonly ShaderPipelineLibrary? _library;
    private readonly ID3D12PipelineState?[] _pipelines;
    private readonly bool[] _published;
    private readonly RetiredResourceDisposal _resources = new();
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private int _dependentFamilies;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _rootBorrowed;
    private ID3D12RootSignature? _rootSignature;
    private ShaderPipelineResources? _sharedRootOwner;
    private bool _stopping;

    /// <summary>Registers every release slot before any native allocation can fail.</summary>
    /// <param name="device">Borrowed device whose lifetime encloses this owner and all submitted uses.</param>
    /// <param name="capacity">Maximum graphics-plus-compute allocations, from zero through 65,536; zero owns only a root.</param>
    /// <exception cref="ArgumentNullException">The borrowed device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The explicit allocation capacity is outside the supported range.</exception>
    public ShaderPipelineResources(ID3D12Device device, int capacity) : this(device, capacity, null)
    {
    }

    /// <summary>Registers every release slot, borrowing native objects from a device library when one is given.</summary>
    /// <param name="device">Borrowed device whose lifetime encloses this owner and all submitted uses.</param>
    /// <param name="capacity">Maximum graphics-plus-compute allocations, from zero through 65,536; zero owns only a root.</param>
    /// <param name="library">
    ///     Borrowed library of the exact same device object, outliving this owner; null creates and releases every
    ///     native object here.
    /// </param>
    /// <exception cref="ArgumentNullException">The borrowed device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The explicit allocation capacity is outside the supported range.</exception>
    /// <exception cref="ArgumentException">The library belongs to another device object.</exception>
    public ShaderPipelineResources(ID3D12Device device, int capacity, ShaderPipelineLibrary? library)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(capacity, 65536);
        if (library is not null && !ReferenceEquals(library.Device, device))
        {
            throw new ArgumentException("A pipeline library must belong to the exact same borrowed device object.",
                nameof(library));
        }

        _device = device;
        _library = library;
        _pipelines = new ID3D12PipelineState?[capacity];
        _published = new bool[capacity];
        _borrowed = new bool[capacity];
        for (var index = 0; index < capacity; index++)
        {
            var slot = index;
            _resources.Add(() => ReleasePipeline(slot), "shader pipeline");
        }

        _resources.Add(ReleaseRootSignature, "shader root signature", 1);
    }

    /// <summary>The fixed maximum number of independently owned pipeline handles.</summary>
    public int Capacity => _pipelines.Length;

    /// <summary>The borrowed root signature after successful initialization and before retirement begins.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public ID3D12RootSignature RootSignature
    {
        get
        {
            VerifyReady();
            return _rootSignature!;
        }
    }

    /// <summary>Disposes caller-retired pipelines before their root; failed releases remain owned for retry.</summary>
    /// <exception cref="InvalidOperationException">Disposal is attempted on another thread.</exception>
    /// <exception cref="AggregateException">
    ///     A native release failed or dependent families still retain the root;
    ///     retain this owner and retry after those resources are retired and released.
    /// </exception>
    public void Dispose()
    {
        VerifyAccess();
        _stopping = true;
        _resources.Dispose();
    }

    /// <summary>Serializes the supplied layout and creates its checked native root signature once.</summary>
    /// <param name="description">Borrowed complete root declaration, including registers, spaces, flags and samplers.</param>
    /// <param name="nodeMask">Explicit native device-node mask; zero selects the default node.</param>
    /// <param name="cancellationToken">
    ///     Checked before allocation and after native creation; native calls cannot be
    ///     interrupted.
    /// </param>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was attempted before, access is on another thread, or
    ///     serialization fails.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation prevents publication; any allocated handle remains owned for
    ///     disposal.
    /// </exception>
    public void Initialize(VersionedRootSignatureDescription description, uint nodeMask = 0,
        CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Root-signature initialization is one-shot.");
        }

        _initializationAttempted = true;
        Blob? signature = null;
        Blob? errors = null;
        try
        {
            // The pinned convenience overload can return success with a null root on serializer failure.
            var result = _device.SerializeRootSignature(description, out signature, out errors);
            if (result.Failure || signature is null)
            {
                throw new InvalidOperationException($"Root-signature serialization failed ({result}): " +
                                                    (errors?.AsString() ??
                                                     "No root-signature diagnostic blob was returned."));
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (_library is not null)
            {
                _rootSignature = _library.GetOrCreateRootSignature(nodeMask, signature);
                _rootBorrowed = true;
            }
            else
            {
                _rootSignature = _device.CreateRootSignature(nodeMask, signature);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            try
            {
                errors?.Dispose();
            }
            finally
            {
                signature?.Dispose();
            }
        }

        _initialized = true;
    }

    /// <summary>Attaches this pipeline family to the exact root of an initialized direct root owner.</summary>
    /// <param name="rootOwner">Nonclosing signature owner using this family's exact borrowed device object and thread.</param>
    /// <param name="cancellationToken">Checked before acquiring the dependency; no native allocation occurs.</param>
    /// <exception cref="ArgumentNullException">The root owner is null.</exception>
    /// <exception cref="ArgumentException">The owner is this family, borrows another root, or uses a different device object.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Either owner is on another thread, the parent is uninitialized, or this
    ///     family was initialized before.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Either owner has begun disposal.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents attachment and leaves initialization available.</exception>
    /// <remarks>
    ///     The parent cannot release its root while this dependency remains. This family releases the dependency only
    ///     after all its pipelines are released, including retry after a failed release. Existing children remain usable
    ///     after an early parent disposal fails; new attachments are rejected. Releasing the last dependency does not
    ///     dispose the parent or prove GPU retirement. The caller retires each family and retries parent disposal explicitly.
    ///     Borrowing from another dependent family is rejected, keeping ownership a direct root with independent children.
    /// </remarks>
    public void InitializeSharedRoot(ShaderPipelineResources rootOwner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rootOwner);
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Root-signature initialization is one-shot.");
        }

        if (ReferenceEquals(rootOwner, this))
        {
            throw new ArgumentException("A family cannot borrow its own root.", nameof(rootOwner));
        }

        rootOwner.VerifyReady();
        if (!ReferenceEquals(_device, rootOwner._device))
        {
            throw new ArgumentException("Shared roots require the exact same borrowed device object.",
                nameof(rootOwner));
        }

        if (rootOwner._sharedRootOwner is not null)
        {
            throw new ArgumentException("Shared roots require a direct signature owner.", nameof(rootOwner));
        }

        if (rootOwner._dependentFamilies == int.MaxValue)
        {
            throw new InvalidOperationException("The root's dependent-family count is exhausted.");
        }

        // All fallible checks precede this transfer; publication performs only field assignments.
        _initializationAttempted = true;
        _sharedRootOwner = rootOwner;
        _rootSignature = rootOwner._rootSignature;
        rootOwner._dependentFamilies++;
        _initialized = true;
    }

    /// <summary>Creates one graphics pipeline using the caller's complete stage and fixed-function declaration.</summary>
    /// <param name="slot">An unallocated slot in this owner's explicit capacity.</param>
    /// <param name="description">
    ///     Borrowed synchronous description referring to this exact root; stages, input layout,
    ///     topology, blend/depth/raster state, target formats, samples and flags pass through unchanged.
    /// </param>
    /// <param name="cancellationToken">Checked before and after native creation without interrupting driver work.</param>
    /// <returns>A borrowed published PSO; depth-only pipelines may omit the pixel stage and color attachments.</returns>
    /// <exception cref="ArgumentException">The description refers to a different root-signature owner.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The slot exceeds the fixed capacity.</exception>
    /// <exception cref="InvalidOperationException">The owner is unavailable, the thread differs, or the slot is occupied.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation prevents publication; a completed native allocation remains
    ///     owned.
    /// </exception>
    public ID3D12PipelineState CreateGraphics(int slot, GraphicsPipelineStateDescription description,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(description);
        VerifyAvailableSlot(slot, description.RootSignature, cancellationToken);
        if (_library is not null && _library.TryGetOrCreateGraphics(description, out var shared))
        {
            _pipelines[slot] = shared;
            _borrowed[slot] = true;
        }
        else
        {
            _pipelines[slot] = _device.CreateGraphicsPipelineState(description);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _published[slot] = true;
        return _pipelines[slot]!;
    }

    /// <summary>Creates one compute pipeline without substituting a graphics stage or binding any command list.</summary>
    /// <param name="slot">An unallocated slot shared with this owner's graphics allocations.</param>
    /// <param name="description">Borrowed synchronous compute declaration referring to this exact root signature.</param>
    /// <param name="cancellationToken">Checked before and after native driver work.</param>
    /// <returns>A borrowed published compute PSO retained through caller-proven GPU retirement.</returns>
    /// <exception cref="ArgumentException">The declaration refers to a foreign root signature.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The slot exceeds the fixed capacity.</exception>
    /// <exception cref="InvalidOperationException">The owner is unavailable, the thread differs, or the slot is occupied.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Cancellation prevents publication while preserving ownership of completed
    ///     work.
    /// </exception>
    public ID3D12PipelineState CreateCompute(int slot, ComputePipelineStateDescription description,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(description);
        VerifyAvailableSlot(slot, description.RootSignature, cancellationToken);
        if (_library is not null && _library.TryGetOrCreateCompute(description, out var shared))
        {
            _pipelines[slot] = shared;
            _borrowed[slot] = true;
        }
        else
        {
            _pipelines[slot] = _device.CreateComputePipelineState(description);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _published[slot] = true;
        return _pipelines[slot]!;
    }

    /// <summary>Returns one successfully published slot without creating, compiling or rebinding anything.</summary>
    /// <param name="slot">The exact graphics or compute ownership slot.</param>
    /// <returns>The same borrowed native handle returned by its creation call.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The slot exceeds the fixed capacity.</exception>
    /// <exception cref="InvalidOperationException">The owner is unavailable or the slot was never published.</exception>
    public ID3D12PipelineState GetPipeline(int slot)
    {
        if (!TryGetPipeline(slot, out var pipeline))
        {
            throw new InvalidOperationException("The pipeline slot has not been published.");
        }

        return pipeline;
    }

    /// <summary>Looks up an already published slot without duplicating native ownership or creating a pipeline.</summary>
    /// <param name="slot">A valid slot within this family's capacity.</param>
    /// <param name="pipeline">The borrowed published handle, or null when no successful publication exists.</param>
    /// <returns>True only when this slot was successfully published.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The slot exceeds the fixed capacity.</exception>
    /// <exception cref="InvalidOperationException">The owner is uninitialized or accessed on another thread.</exception>
    /// <exception cref="ObjectDisposedException">Disposal has begun.</exception>
    public bool TryGetPipeline(int slot, [NotNullWhen(true)] out ID3D12PipelineState? pipeline)
    {
        VerifyReady();
        ValidateSlot(slot);
        pipeline = _published[slot] ? _pipelines[slot] : null;
        return pipeline is not null;
    }

    /// <summary>Rejects foreign roots, occupied slots and cancellation before changing native ownership.</summary>
    /// <param name="slot">The requested bounded allocation slot.</param>
    /// <param name="root">The exact root object borrowed from this owner.</param>
    /// <param name="token">Cancellation observed before any driver work.</param>
    private void VerifyAvailableSlot(int slot, ID3D12RootSignature? root, CancellationToken token)
    {
        VerifyReady();
        token.ThrowIfCancellationRequested();
        ValidateSlot(slot);
        if (!ReferenceEquals(root, _rootSignature))
        {
            throw new ArgumentException("Pipeline creation requires this owner's exact root signature.", nameof(root));
        }

        if (_pipelines[slot] is not null)
        {
            throw new InvalidOperationException("The pipeline slot is already allocated.");
        }
    }

    /// <summary>Checks the explicit fixed allocation domain.</summary>
    /// <param name="slot">A caller-selected graphics or compute slot.</param>
    private void ValidateSlot(int slot)
    {
        if ((uint)slot >= (uint)_pipelines.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }

    /// <summary>Requires complete initialization and prevents access after retirement begins.</summary>
    private void VerifyReady()
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The root signature is not initialized.");
        }
    }

    /// <summary>Rejects use outside the allocation owner's serialized thread.</summary>
    private void VerifyAccess()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
        {
            throw new InvalidOperationException("Shader pipeline resources belong to their creating thread.");
        }
    }

    /// <summary>Releases an already-retired pipeline, retaining its slot if native release throws.</summary>
    /// <param name="slot">A release slot registered before any native allocation.</param>
    /// <remarks>A pipeline borrowed from the library is only forgotten; the library releases it.</remarks>
    private void ReleasePipeline(int slot)
    {
        if (!_borrowed[slot])
        {
            _pipelines[slot]?.Dispose();
        }

        _pipelines[slot] = null;
        _borrowed[slot] = false;
        _published[slot] = false;
    }

    /// <summary>Releases the root or its dependency only after every dependent pipeline/family has released ownership.</summary>
    /// <remarks>A root borrowed from the library is only forgotten; the library releases it.</remarks>
    private void ReleaseRootSignature()
    {
        if (_dependentFamilies != 0)
        {
            throw new InvalidOperationException("The root signature still has dependent pipeline families.");
        }

        if (_sharedRootOwner is not null)
        {
            _sharedRootOwner._dependentFamilies--;
            _sharedRootOwner = null;
        }
        else if (!_rootBorrowed)
        {
            _rootSignature?.Dispose();
        }

        _rootSignature = null;
        _rootBorrowed = false;
    }
}
