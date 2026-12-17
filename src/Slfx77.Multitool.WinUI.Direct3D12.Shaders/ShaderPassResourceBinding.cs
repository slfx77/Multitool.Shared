// SPDX-License-Identifier: 0BSD

using SharpGen.Runtime;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Describes one borrowed native resource and its complete subresource domain for shader passes.</summary>
/// <remarks>
///     Construction queries the resource description, native format plane count and canonical COM identities once.
///     Temporary queried interfaces are released before construction completes; this object owns no COM reference
///     and does not dispose the resource. The caller serializes access and retains the resource and its device
///     through every recorded use and GPU retirement. Replacing or disposing the borrowed wrapper invalidates this
///     binding. Texture arrays include each array slice and plane; a 3D texture's depth slices are not array slices.
///     Native shape and creation flags are checked against declared states. Heap-specific fixed states, typed-view
///     format support and shader ABI compatibility remain caller responsibilities; no heap or shader inspection is
///     performed.
/// </remarks>
public sealed class ShaderPassResourceBinding
{
    private readonly nint _borrowedPointer;
    private readonly ResourceDescription _description;

    /// <summary>Captures immutable resource metadata without retaining an additional native owner.</summary>
    /// <param name="resource">Borrowed resource whose lifetime encloses binding, recording and submitted GPU use.</param>
    /// <exception cref="ArgumentNullException">The resource is null.</exception>
    /// <exception cref="ObjectDisposedException">The borrowed resource has already been disposed.</exception>
    /// <exception cref="NotSupportedException">The native dimension, plane query or subresource count is unsupported.</exception>
    /// <exception cref="InvalidOperationException">A native device or canonical COM identity is unavailable.</exception>
    public ShaderPassResourceBinding(ID3D12Resource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ObjectDisposedException.ThrowIf(resource.NativePointer == 0, resource);
        Resource = resource;
        _borrowedPointer = resource.NativePointer;

        using var resourceIdentity = resource.QueryInterface<ComObject>();
        using var device = resource.GetDevice<ID3D12Device>();
        using var deviceIdentity = device.QueryInterface<ComObject>();
        ResourceIdentity = resourceIdentity.NativePointer;
        DeviceIdentity = deviceIdentity.NativePointer;
        if (ResourceIdentity == 0 || DeviceIdentity == 0)
        {
            throw new InvalidOperationException(
                "The shader-pass resource has no canonical resource or device identity.");
        }

        _description = resource.Description;
        SubresourceCount = CountSubresources(_description, device);
    }

    /// <summary>The borrowed wrapper; callers must not dispose it while a binding or submitted use remains active.</summary>
    public ID3D12Resource Resource { get; }

    /// <summary>The native mip-by-array-by-plane count, or one for a buffer; computed once at construction.</summary>
    public uint SubresourceCount { get; }

    /// <summary>The canonical resource IUnknown identity used to detect aliases across distinct borrowed wrappers.</summary>
    internal nint ResourceIdentity { get; }

    /// <summary>The canonical device IUnknown identity used to reject cross-device command recording.</summary>
    internal nint DeviceIdentity { get; }

    /// <summary>Rejects disposal or replacement of the borrowed wrapper without repeating native metadata queries.</summary>
    /// <exception cref="ObjectDisposedException">The borrowed wrapper no longer refers to its original native resource.</exception>
    internal void Validate()
    {
        ObjectDisposedException.ThrowIf(Resource.NativePointer == 0 || Resource.NativePointer != _borrowedPointer,
            Resource);
    }

    /// <summary>Checks a declared state against the resource's cached dimension, creation flags and sample count.</summary>
    /// <param name="state">A conventional state or compatible read combination already admitted by the pass plan.</param>
    /// <exception cref="ObjectDisposedException">The borrowed wrapper no longer refers to its original native resource.</exception>
    /// <exception cref="ArgumentException">The native shape, flags or sample count cannot support the declared state.</exception>
    /// <remarks>Heap-specific fixed states and typed-view format support are not inferred from these creation fields.</remarks>
    internal void ValidateState(ResourceStates state)
    {
        Validate();
        var buffer = _description.Dimension == ResourceDimension.Buffer;
        var flags = _description.Flags;
        const ResourceStates bufferStates = ResourceStates.VertexAndConstantBuffer | ResourceStates.IndexBuffer |
                                            ResourceStates.IndirectArgument | ResourceStates.StreamOut;
        if (!buffer && (state & bufferStates) != 0)
        {
            throw new ArgumentException("Vertex, index, indirect and stream-output states require a buffer.",
                nameof(state));
        }

        if ((state & ResourceStates.RenderTarget) != 0 && (buffer || (flags & ResourceFlags.AllowRenderTarget) == 0))
        {
            throw new ArgumentException("Render-target state requires a texture created with render-target support.",
                nameof(state));
        }

        if ((state & (ResourceStates.DepthRead | ResourceStates.DepthWrite)) != 0 &&
            (buffer || (flags & ResourceFlags.AllowDepthStencil) == 0))
        {
            throw new ArgumentException("Depth states require a texture created with depth-stencil support.",
                nameof(state));
        }

        if ((state & ResourceStates.UnorderedAccess) != 0 && (flags & ResourceFlags.AllowUnorderedAccess) == 0)
        {
            throw new ArgumentException(
                "Unordered-access state requires a resource created with unordered-access support.", nameof(state));
        }

        if ((state & (ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource)) != 0 &&
            (flags & ResourceFlags.DenyShaderResource) != 0)
        {
            throw new ArgumentException("Shader-read states cannot use a resource that denies shader access.",
                nameof(state));
        }

        if ((state & ResourceStates.ResolveSource) != 0 && (buffer || _description.SampleDescription.Count <= 1))
        {
            throw new ArgumentException("Resolve-source state requires a multisampled texture.", nameof(state));
        }

        if ((state & ResourceStates.ResolveDest) != 0 && (buffer || _description.SampleDescription.Count != 1))
        {
            throw new ArgumentException("Resolve-destination state requires a single-sample texture.", nameof(state));
        }
    }

    /// <summary>Combines actual native mip, array and format-plane counts without treating volume depth as an array.</summary>
    /// <param name="description">The native resource description returned by the constructed resource.</param>
    /// <param name="device">Temporary owning device interface used only for its native format-plane query.</param>
    /// <returns>The nonzero native subresource count, representable by the pass contract's unsigned index.</returns>
    /// <exception cref="NotSupportedException">Native dimensions or counts cannot form a supported subresource domain.</exception>
    private static uint CountSubresources(ResourceDescription description, ID3D12Device device)
    {
        if (description.Dimension == ResourceDimension.Buffer)
        {
            return 1;
        }

        if (description.Dimension is not (ResourceDimension.Texture1D or ResourceDimension.Texture2D
            or ResourceDimension.Texture3D))
        {
            throw new NotSupportedException("The shader-pass resource dimension is unsupported.");
        }

        if (description.MipLevels == 0 || description.DepthOrArraySize == 0)
        {
            throw new NotSupportedException("The shader-pass texture has an invalid native mip or array count.");
        }

        var format = new FeatureDataFormatInfo { Format = description.Format };
        if (!device.CheckFeatureSupport(Feature.FormatInfo, ref format) || format.PlaneCount == 0)
        {
            throw new NotSupportedException("The shader-pass texture's native format-plane count is unavailable.");
        }

        var arraySize = description.Dimension == ResourceDimension.Texture3D ? 1u : description.DepthOrArraySize;
        var count = (ulong)description.MipLevels * arraySize * format.PlaneCount;
        if (count == 0 || count > uint.MaxValue)
        {
            throw new NotSupportedException(
                "The shader-pass texture's native subresource count exceeds the supported domain.");
        }

        return (uint)count;
    }
}
