// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Provides callback-scoped posed geometry, exact source attributes and sampled draw policy.</summary>
/// <remarks>
///     All native handles are borrowed until this synchronous callback ends. Bind a complete pipeline, root and
///     descriptors and issue the draw without submitting, closing or resetting the recorder. Preserve posed positions,
///     index order and coverage in inspection. Geometry displacement is not admitted by this contract: CPU bounds,
///     collision and candidate filtering still describe the supplied pose. Inspection writes uint4(instance+1,
///     original triangle+1, asuint(projected depth), asuint(raster tested depth)), with finite zero-to-one depths.
///     Do not evaluate or mutate the borrowed pose or retain it for later access.
///     Shared restores its own bindings afterward. Failures fault the operation rather than attempting stock fallback.
/// </remarks>
public readonly ref struct NativeSceneDrawContext
{
    private readonly Direct3D12FrameContext _frame;
    private readonly ScenePoseWorkspace _pose;
    private readonly SceneGeometryBuffers _geometry;
    private readonly SceneAttributeBuffers _attributes;
    private readonly NativeScenePrimitiveDrawRoute _route;
    private readonly int _instanceIndex;
    private readonly NativeSceneDrawState _state;
    private readonly ulong _screenBackgroundAllocationBytes;

    /// <summary>Borrows one exact native draw and its currently published CPU sample.</summary>
    /// <param name="frame">Active recorder context; every public borrow verifies this callback.</param>
    /// <param name="pose">Unchanged published source-instance domain.</param>
    /// <param name="geometry">Current staged pose and original triangle indices.</param>
    /// <param name="attributes">Immutable source stream bank.</param>
    /// <param name="route">Snapshotted binding declarations for this exact source primitive.</param>
    /// <param name="instanceIndex">Original pose-instance ordinal.</param>
    /// <param name="state">Coherent corrected camera, material and pass values.</param>
    /// <param name="screenBackgroundAllocationBytes">Actual initialized background texture and upload-bank bytes.</param>
    internal NativeSceneDrawContext(in Direct3D12FrameContext frame, ScenePoseWorkspace pose,
        SceneGeometryBuffers geometry, SceneAttributeBuffers attributes, NativeScenePrimitiveDrawRoute route,
        int instanceIndex, in NativeSceneDrawState state, ulong screenBackgroundAllocationBytes)
    {
        _frame = frame;
        _pose = pose;
        _geometry = geometry;
        _attributes = attributes;
        _route = route;
        _instanceIndex = instanceIndex;
        _state = state;
        _screenBackgroundAllocationBytes = screenBackgroundAllocationBytes;
    }

    /// <summary>Copies initialized texture allocation facts only within this active draw callback.</summary>
    internal SceneTextureResources.AllocationSnapshot TextureAllocationSnapshot
    {
        get
        {
            VerifyActive();
            return _state.Textures.GetAllocationSnapshot();
        }
    }

    /// <summary>Copies the actual background allocation scalar only within this active draw callback.</summary>
    internal ulong ScreenBackgroundAllocationBytes
    {
        get
        {
            VerifyActive();
            return _screenBackgroundAllocationBytes;
        }
    }

    /// <summary>Gets the active borrowed recorder context; its target is the host submission target.</summary>
    /// <remarks>
    ///     Color draws use Shared's internal target in the declared color domain and sample count, already bound.
    ///     Do not replace those targets using Frame.ColorTarget, which can instead be the final resolve target.
    /// </remarks>
    public Direct3D12FrameContext Frame
    {
        get
        {
            VerifyActive();
            return _frame;
        }
    }

    /// <summary>Gets the borrowed open command list owned and submitted by Shared.</summary>
    public ID3D12GraphicsCommandList Commands => _frame.CommandList;

    /// <summary>Gets the already resolved content rectangle in the complete visible surface's pixels.</summary>
    /// <remarks>
    ///     Use this value for screen projection rather than deriving another aspect from Frame dimensions.
    ///     During inspection Frame describes the two-by-two query target; this rectangle still describes the visible scene.
    /// </remarks>
    public SceneViewportFraming Framing
    {
        get
        {
            VerifyActive();
            return _state.Framing;
        }
    }

    /// <summary>Gets the translation from visible-surface pixels to the currently bound target's pixels.</summary>
    /// <remarks>
    ///     Zero for color; minus the original even derivative-quad origin for inspection. The bound viewport origin is
    ///     Framing.X/Y plus this translation. Preserve its scissor, or intersect that translated rectangle with the target.
    /// </remarks>
    public Vector2 ViewportTranslation
    {
        get
        {
            VerifyActive();
            return _state.ViewportTranslation;
        }
    }

    /// <summary>Gets the coherent normal outcome; unlit, undefined and surface-derived normals are not authored vectors.</summary>
    /// <remarks>
    ///     Applications must implement the declared fallback or reject that profile. An unlit material can have
    ///     zero prepared normals even when its original source carried normal components. A route can request
    ///     NativeSceneNormalPolicy.Source for its exact primitive without rewriting that material; undefined and
    ///     unsupported outcomes still require an explicit application policy.
    /// </remarks>
    public SceneNormalStatus NormalStatus
    {
        get
        {
            VerifyActive();
            return _state.NormalStatus;
        }
    }

    /// <summary>Gets the unchanged published pose for synchronous source interpretation.</summary>
    public ScenePoseWorkspace Pose
    {
        get
        {
            VerifyActive();
            return _pose;
        }
    }

    /// <summary>Gets the original selected pose-instance ordinal used by integer picking.</summary>
    public int InstanceIndex
    {
        get
        {
            VerifyActive();
            return _instanceIndex;
        }
    }

    /// <summary>Gets the original node, mesh, primitive and optional skin identity.</summary>
    public ScenePoseInstance Instance
    {
        get
        {
            VerifyActive();
            return _pose.Instances[_instanceIndex];
        }
    }

    /// <summary>Gets the exact immutable source primitive, including attributes and source metadata.</summary>
    public ScenePrimitive Primitive
    {
        get
        {
            var instance = Instance;
            return _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
        }
    }

    /// <summary>Gets the immutable source-ordinal to input-slot declarations.</summary>
    public IReadOnlyList<NativeSceneVertexAttributeBinding> Bindings
    {
        get
        {
            VerifyActive();
            return _route.Attributes;
        }
    }

    /// <summary>Gets the final row-vector world-to-clip transform, including presentation correction.</summary>
    public Matrix4x4 ViewProjection
    {
        get
        {
            VerifyActive();
            return _state.ViewProjection;
        }
    }

    /// <summary>Gets corrected unit light XYZ and nonnegative intensity W.</summary>
    public Vector4 LightDirection
    {
        get
        {
            VerifyActive();
            return _state.LightDirection;
        }
    }

    /// <summary>Gets corrected eye/direction XYZ, with W equal to one for perspective and zero otherwise.</summary>
    public Vector4 ViewDirection
    {
        get
        {
            VerifyActive();
            return _state.ViewDirection;
        }
    }

    /// <summary>Gets the uncorrected camera position in world space, under both lenses.</summary>
    /// <remarks>
    ///     Unlike <see cref="ViewDirection" />, this is never rotated into a sky or billboard node's pre-correction frame:
    ///     it is the frame camera every draw of the frame shares.
    /// </remarks>
    public Vector3 UncorrectedEye
    {
        get
        {
            VerifyActive();
            return _state.Parameters.Eye;
        }
    }

    /// <summary>Gets the uncorrected camera forward axis in world space, shared by every draw of the frame.</summary>
    public Vector3 UncorrectedForward
    {
        get
        {
            VerifyActive();
            return _state.Parameters.Forward;
        }
    }

    /// <summary>Gets whether the frame camera uses a perspective lens.</summary>
    public bool IsPerspective
    {
        get
        {
            VerifyActive();
            return _state.Parameters.IsPerspective;
        }
    }

    /// <summary>Gets linear RGB ambient intensity; W is reserved.</summary>
    public Vector4 Ambient
    {
        get
        {
            VerifyActive();
            return _state.Parameters.Ambient;
        }
    }

    /// <summary>Gets whether this draw requires the material-bearing wireframe policy.</summary>
    public bool Wireframe
    {
        get
        {
            VerifyActive();
            return _state.Parameters.Wireframe;
        }
    }

    /// <summary>Gets the sampled linear RGBA material factor.</summary>
    public Vector4 BaseColor
    {
        get
        {
            VerifyActive();
            return _state.BaseColor;
        }
    }

    /// <summary>Gets the sampled linear emissive factor.</summary>
    public Vector3 Emission
    {
        get
        {
            VerifyActive();
            return _state.Emission;
        }
    }

    /// <summary>Gets the sampled linear specular factor.</summary>
    public Vector3 SpecularColor
    {
        get
        {
            VerifyActive();
            return _state.SpecularColor;
        }
    }

    /// <summary>Gets whether clockwise projected triangles are front-facing after host compensation.</summary>
    public bool WindingClockwise
    {
        get
        {
            VerifyActive();
            return _state.WindingClockwise;
        }
    }

    /// <summary>Gets the exact host pass to preserve.</summary>
    public NativeSceneDrawPass Pass
    {
        get
        {
            VerifyActive();
            return _state.Pass;
        }
    }

    /// <summary>Gets the compensated raster-facing filter for integer inspection.</summary>
    public InspectionTriangleFaces InspectionFaces
    {
        get
        {
            VerifyActive();
            return _state.InspectionFaces;
        }
    }

    /// <summary>Gets one for inspection or the admitted color sample count.</summary>
    public uint SampleCount
    {
        get
        {
            VerifyActive();
            return _state.SampleCount;
        }
    }

    /// <summary>Gets the view format required by the currently bound scene color target.</summary>
    public Format ColorFormat
    {
        get
        {
            VerifyActive();
            return _state.Pass == NativeSceneDrawPass.Inspection
                ? Format.R32G32B32A32_UInt
                : NativeSceneColorPolicy.TargetFormat(_state.ColorDomain);
        }
    }

    /// <summary>Gets the immutable whole-scene color arithmetic; inspection still writes original integer identities.</summary>
    public NativeSceneColorDomain ColorDomain
    {
        get
        {
            VerifyActive();
            return _state.ColorDomain;
        }
    }

    /// <summary>Gets the format required by the currently bound depth target.</summary>
    public Format DepthFormat
    {
        get
        {
            VerifyActive();
            return NativeSceneDepthPolicy.TargetFormat(_state.DepthFormat);
        }
    }

    /// <summary>Gets Shared's current posed vertex view with the exact NativeSceneVertexLayout fields and stride.</summary>
    public VertexBufferView VertexBufferView
    {
        get
        {
            VerifyActive();
            return _geometry.GetVertexView(_instanceIndex);
        }
    }

    /// <summary>Gets original indexed triangles; their primitive ordinals remain the inspection identities.</summary>
    public IndexBufferView IndexBufferView
    {
        get
        {
            VerifyActive();
            return _geometry.GetIndexView(_instanceIndex);
        }
    }

    /// <summary>
    ///     Gets the actually admitted native maximum for an exact prepared binding; zero means ordinary declared
    ///     filtering.
    /// </summary>
    /// <param name="binding">An original image/sampler identity, or null for the white fallback.</param>
    /// <returns>The effective maximum, distinct from any nullable authored source maximum.</returns>
    /// <remarks>
    ///     Existing application shaders retain N=1 for display-only point magnification; authored unsupported point
    ///     sampling refuses preparation.
    /// </remarks>
    public int GetTextureMaximumAnisotropy(SceneTextureBinding? binding)
    {
        VerifyActive();
        return _state.Textures.GetMaximumAnisotropy(binding);
    }

    /// <summary>Binds Shared's existing prepared texture/sampler tables to the application's active root signature.</summary>
    /// <param name="textureRootParameter">Root table containing NativeSceneMaterialLayout.TextureCount contiguous SRVs.</param>
    /// <param name="samplerRootParameter">Distinct root table containing NativeSceneMaterialLayout.SamplerCount samplers.</param>
    /// <exception cref="ArgumentOutOfRangeException">A root-parameter ordinal exceeds Direct3D12's maximum root-word count.</exception>
    /// <exception cref="ArgumentException">Both tables target the same root parameter.</exception>
    /// <remarks>
    ///     Set the application's root signature before this call. The tables retain NativeSceneTextureRole ordering;
    ///     the application chooses compatible shader registers. This binds Shared's shader-visible heaps and invalidates
    ///     descriptors from different heaps. Do not combine these tables with another CBV/SRV/UAV or sampler heap.
    ///     No image upload, sampler allocation, pose change or source acquisition occurs here. Resources remain borrowed.
    /// </remarks>
    public void BindMaterialTexturesAndSamplers(uint textureRootParameter, uint samplerRootParameter)
    {
        var commands = _frame.CommandList;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(textureRootParameter, 64u);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(samplerRootParameter, 64u);
        if (textureRootParameter == samplerRootParameter)
        {
            throw new ArgumentException("Texture and sampler tables require distinct root parameters.",
                nameof(samplerRootParameter));
        }

        var binding = _state.Textures.GetMaterialBinding(Primitive.MaterialIndex);
        _state.Textures.Bind(commands);
        commands.SetGraphicsRootDescriptorTable(textureRootParameter, binding.Texture);
        commands.SetGraphicsRootDescriptorTable(samplerRootParameter, binding.Sampler);
    }

    /// <summary>Binds one ordinary prepared color or data view and source sampler to application roots.</summary>
    /// <param name="textureRootParameter">Root table containing one texture SRV.</param>
    /// <param name="samplerRootParameter">Distinct root table containing one sampler.</param>
    /// <param name="binding">Prepared nonnegative image and sampler indices, or null for the white/default fallback.</param>
    /// <param name="linear">True for linear data; false for sRGB color. Prepared float views retain their float format.</param>
    /// <exception cref="ArgumentOutOfRangeException">A root ordinal exceeds Direct3D12's maximum root-word count.</exception>
    /// <exception cref="ArgumentException">Both roots are equal, or the binding names negative or unprepared indices.</exception>
    /// <remarks>
    ///     Set the application's root signature first. Any independently prepared image and sampler from this selected
    ///     scene may be paired; this does not prepare additional source identities. The effective sampler policy selects
    ///     the role's visible mip levels. Null uses the existing one-level white image and default sampler.
    ///     This binds the same Shared-owned descriptor heaps as the material tables and allocates or uploads nothing.
    ///     Do not combine these roots with another texture or sampler heap. Resources remain borrowed only through this
    ///     active callback; no descriptor handle or owner is exposed.
    /// </remarks>
    public void BindTextureAndSampler(uint textureRootParameter, uint samplerRootParameter,
        SceneTextureBinding? binding, bool linear = false)
    {
        var commands = _frame.CommandList;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(textureRootParameter, 64u);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(samplerRootParameter, 64u);
        if (textureRootParameter == samplerRootParameter)
        {
            throw new ArgumentException("Texture and sampler tables require distinct root parameters.",
                nameof(samplerRootParameter));
        }

        var selected = _state.Textures.GetBinding(binding, linear);
        _state.Textures.Bind(commands);
        commands.SetGraphicsRootDescriptorTable(textureRootParameter, selected.Texture);
        commands.SetGraphicsRootDescriptorTable(samplerRootParameter, selected.Sampler);
    }

    /// <summary>Binds one prepared base-color level's raw components and its existing sampler to application roots.</summary>
    /// <param name="textureRootParameter">Root table containing one texture SRV.</param>
    /// <param name="samplerRootParameter">Distinct root table containing one sampler.</param>
    /// <exception cref="ArgumentOutOfRangeException">A root ordinal exceeds Direct3D12's maximum root-word count.</exception>
    /// <exception cref="ArgumentException">Both tables target the same root parameter.</exception>
    /// <remarks>
    ///     Set the application's root signature first. RGBA8 uses UNORM without hardware sRGB decoding; float images
    ///     retain their prepared float components. Only level zero is exposed, so minification cannot sample a mip chain
    ///     prepared in another color domain. Missing base color uses white. The application's shader owns color-domain
    ///     interpretation and output encoding; these components are not automatically linear lighting values.
    ///     This borrows Shared's existing upload and sampler, allocates nothing during the callback and binds Shared's
    ///     descriptor heaps. It cannot be combined with tables from other heaps. All handles expire with this callback.
    /// </remarks>
    public void BindBaseColorLevelZeroAndSampler(uint textureRootParameter, uint samplerRootParameter)
    {
        var commands = _frame.CommandList;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(textureRootParameter, 64u);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(samplerRootParameter, 64u);
        if (textureRootParameter == samplerRootParameter)
        {
            throw new ArgumentException("Texture and sampler tables require distinct root parameters.",
                nameof(samplerRootParameter));
        }

        var binding = _state.Textures.GetBaseColorLevelZeroBinding(Primitive.MaterialIndex);
        _state.Textures.Bind(commands);
        commands.SetGraphicsRootDescriptorTable(textureRootParameter, binding.Texture);
        commands.SetGraphicsRootDescriptorTable(samplerRootParameter, binding.Sampler);
    }

    /// <summary>Borrows the exact padded source bytes explicitly declared for one input slot.</summary>
    /// <param name="inputSlot">Requested additional slot from one through thirty-one.</param>
    /// <returns>The immutable source vertex/point stream without conversion or normalization.</returns>
    /// <exception cref="ArgumentOutOfRangeException">This route did not declare the requested input slot.</exception>
    public VertexBufferView GetAttributeView(int inputSlot)
    {
        VerifyActive();
        foreach (var binding in _route.Attributes)
        {
            if (binding.InputSlot == inputSlot)
            {
                return _attributes.GetVertexView(_instanceIndex, binding.AttributeIndex);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(inputSlot), "The draw route did not declare this input slot.");
    }

    /// <summary>Binds the current posed slot zero, declared source slots and original indexed triangles.</summary>
    /// <remarks>The application remains responsible for its matching input layout and triangle-list draw.</remarks>
    public void BindGeometry()
    {
        var commands = _frame.CommandList;
        var posed = VertexBufferView;
        commands.IASetVertexBuffers(0, posed);
        foreach (var binding in _route.Attributes)
        {
            var view = _attributes.GetVertexView(_instanceIndex, binding.AttributeIndex);
            commands.IASetVertexBuffers(checked((uint)binding.InputSlot), view);
        }

        commands.IASetIndexBuffer(IndexBufferView);
    }

    /// <summary>Rejects default or expired contexts and access outside the native callback thread.</summary>
    private void VerifyActive()
    {
        _ = _frame.Device;
    }
}
