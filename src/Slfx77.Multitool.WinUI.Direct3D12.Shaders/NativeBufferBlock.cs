// SPDX-License-Identifier: 0BSD

using Vortice.Direct3D12;
using MapRange = Vortice.Direct3D12.Range;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Provides borrowed access to one committed buffer owned by NativeBufferBlocks.</summary>
/// <remarks>
///     Callers must retain the enclosing owner and every GPU user, and must not dispose this object or its
///     borrowed Resource. Explicit IDisposable exists only for the owner's residency ledger. Release through
///     NativeBufferBlocks.ReleaseBlockAfterRetirement after proving all users have retired. A later block at
///     the same slot is a different object; released objects never become usable again.
/// </remarks>
public sealed unsafe class NativeBufferBlock : IDisposable
{
    private readonly NativeBufferBlocks _owner;
    private bool _initializationAttempted;
    private bool _initialized;
    private bool _mapped;
    private IntPtr _mappedPointer;
    private ID3D12Resource? _resource;
    private bool _stopping;

    /// <summary>Creates an empty native owner for attachment before resource creation or mapping.</summary>
    /// <param name="owner">Exact creating-thread owner controlling admission and retirement.</param>
    internal NativeBufferBlock(NativeBufferBlocks owner)
    {
        _owner = owner;
    }

    /// <summary>Gets the borrowed initialized native buffer without transferring disposal or retirement responsibility.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">This block or its enclosing owner has begun retirement.</exception>
    public ID3D12Resource Resource
    {
        get
        {
            VerifyReady();
            return _resource!;
        }
    }

    /// <summary>Gets the persistent UPLOAD mapping, or zero for DEFAULT backing, while the exact block is live.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or access is outside the creating thread.</exception>
    /// <exception cref="ObjectDisposedException">This block or its enclosing owner has begun retirement.</exception>
    /// <remarks>The pointer is borrowed; callers must not use it after release or overwrite bytes still read by the GPU.</remarks>
    public IntPtr MappedPointer
    {
        get
        {
            VerifyReady();
            return _mappedPointer;
        }
    }

    /// <summary>
    ///     Releases through the enclosing residency ledger after caller-proven retirement; direct borrower disposal is
    ///     unsupported.
    /// </summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    /// <remarks>Failed native unmapping or release retains the unfinished step for a later owner retry.</remarks>
    void IDisposable.Dispose()
    {
        Release();
    }

    /// <summary>Creates and optionally maps the native buffer after its complete physical charge is reserved.</summary>
    /// <param name="device">Borrowed creating device.</param>
    /// <param name="description">Buffer description used to measure the admitted allocation.</param>
    /// <param name="heapType">Validated UPLOAD or DEFAULT heap policy.</param>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was already attempted or mapping provides no writable
    ///     address.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize(ID3D12Device device, ResourceDescription description, HeapType heapType)
    {
        _owner.VerifyOpen();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Native buffer initialization is one-shot.");
        }

        _initializationAttempted = true;
        var upload = heapType == HeapType.Upload;
        _resource = device.CreateCommittedResource<ID3D12Resource>(
            upload ? HeapProperties.UploadHeapProperties : HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, upload ? ResourceStates.GenericRead : ResourceStates.Common);
        if (upload)
        {
            void* mapped = null;
            _resource.Map(0, new MapRange(0, 0), &mapped).CheckError();
            _mapped = true;
            _mappedPointer = (IntPtr)mapped;
            if (mapped == null)
            {
                throw new InvalidOperationException("The native buffer has no mapped CPU address.");
            }
        }

        _initialized = true;
    }

    /// <summary>Unmaps and releases once, preserving native ownership until each fallible step succeeds.</summary>
    /// <exception cref="InvalidOperationException">Access is outside the creating thread.</exception>
    internal void Release()
    {
        _owner.VerifyAccess();
        _stopping = true;
        if (_resource is null)
        {
            return;
        }

        if (_mapped)
        {
            _resource.Unmap(0);
            _mapped = false;
            _mappedPointer = IntPtr.Zero;
        }

        _resource.Dispose();
        _resource = null;
        _initialized = false;
    }

    /// <summary>Rejects native access before complete initialization or after either owner starts retirement.</summary>
    /// <exception cref="InvalidOperationException">Initialization is incomplete or the current thread is wrong.</exception>
    /// <exception cref="ObjectDisposedException">The exact block or its enclosing owner has retired.</exception>
    private void VerifyReady()
    {
        _owner.VerifyOpen();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized || _resource is null)
        {
            throw new InvalidOperationException("The native buffer block is not initialized.");
        }
    }
}
