// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using ShaderResourceViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws a consumer's screen background image first in every frame, behind all scene geometry.</summary>
/// <remarks>
///     <para>
///         The owning renderer registers this owner before <see cref="Initialize" /> and creates it only for a scene that
///         declares a source. Staging (<see cref="Prepare" />) asks the source for the frame's image, grows the texture
///         when the image does not fit, and fills one of two upload banks only when the image differs from the one the
///         texture holds (<see cref="SceneScreenBackgroundUploadState" />). Recording (<see cref="Record" />) copies a
///         staged fill into the texture, then draws one full-target triangle that maps every target pixel to one texel
///         through the integer map of <see cref="ScreenBackgroundSampling.SourceIndex" />.
///     </para>
///     <para>
///         The texture's view lives in the descriptor the scene's texture graph reserved for it, so drawing never
///         changes descriptor heaps. Texture and banks only grow, in whole 64-texel columns and 16-row bands and by at
///         least a quarter. Their exact allocation is reserved before optional scene mip chains. Growing waits for every
///         submitted GPU use before it releases the old resources and rewrites the view. GPU retirement precedes disposal,
///         as for every renderer child.
///     </para>
/// </remarks>
internal sealed class SceneScreenBackgroundPass : IDisposable, ISubmissionParticipant
{
    /// <summary>D3D12's explicit default RGBA component mapping, as the scene's own views use.</summary>
    private const uint DefaultShaderComponentMapping = 5768;

    private readonly Func<ulong, CancellationToken, SceneTextureResources> _admitTextures;

    private readonly SceneBufferUse[] _bankUses;
    private readonly SceneUploadBuffer?[] _banks = new SceneUploadBuffer?[2];
    private readonly NativeSceneDepthFormat _depthFormat;
    private readonly Direct3D12Device _device;
    private readonly PlacedSubresourceFootPrint[] _footprints = new PlacedSubresourceFootPrint[1];
    private readonly RetiredResourceDisposal _pipelineResources = new();
    private readonly ulong[] _rowBytes = new ulong[1];
    private readonly uint[] _rows = new uint[1];
    private readonly uint _sampleCount;
    private readonly SceneScreenBackgroundUploadState _state = new();
    private int _capacityHeight;
    private int _capacityWidth;
    private ScreenBackgroundImage _drawn;
    private RetiredResourceDisposal _imageResources = new();
    private bool _initializationAttempted;
    private bool _initialized;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This borrowed PSO belongs to _pipelines. The constructor registers ReleasePipelines before native initialization; retired disposal drains that callback and preserves failed pipeline/root releases for retry.")]
    private ID3D12PipelineState? _pipeline;

    [SuppressMessage("Usage", "CA2213", Justification =
        "The constructor registers ReleasePipelines in _pipelineResources before initialization. Dispose drains that retained callback after caller-proven GPU retirement; the family and fields clear only after its disposal succeeds.")]
    private ShaderPipelineResources? _pipelines;

    private bool _prepared;
    private uint[] _staging = [];
    private bool _stopping;

    [SuppressMessage("Usage", "CA2213", Justification =
        "EnsureCapacity registers the texture in _imageResources before writing its view or publishing this field. Replacement drains GPU work first; Dispose drains that collection after retirement and retains failed releases for retry.")]
    private ID3D12Resource? _texture;

    /// <summary>Retains the device and sample count; no native resource is created yet.</summary>
    /// <param name="device">The renderer's borrowed device, on its owning thread.</param>
    /// <param name="sampleCount">The renderer's admitted color and depth sample count, one or four.</param>
    /// <param name="admitTextures">Reserves the exact background allocation before creating its replacement storage.</param>
    /// <param name="depthFormat">Exact depth storage shared by the bound view and pipeline.</param>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sample count is neither one nor four.</exception>
    internal SceneScreenBackgroundPass(Direct3D12Device device, uint sampleCount,
        Func<ulong, CancellationToken, SceneTextureResources> admitTextures,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(admitTextures);
        if (sampleCount is not (1 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        _device = device;
        _sampleCount = sampleCount;
        _ = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        _depthFormat = depthFormat;
        _admitTextures = admitTextures;
        _bankUses = [new SceneBufferUse(device), new SceneBufferUse(device)];
        _pipelineResources.Add(ReleasePipelines, "screen background pipeline");
    }

    /// <summary>Gets the aligned texture and upload-bank bytes currently allocated.</summary>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>Releases already-retired resources; failed releases stay owned for a retry.</summary>
    /// <exception cref="AggregateException">A native release failed; its owner remains reachable.</exception>
    public void Dispose()
    {
        _device.VerifyAccess();
        _stopping = true;
        try
        {
            _imageResources.Dispose();
        }
        finally
        {
            _pipelineResources.Dispose();
        }

        _texture = null;
        Array.Clear(_banks);
        _staging = [];
        _capacityWidth = 0;
        _capacityHeight = 0;
        AllocationBytes = 0;
        _state.Forget();
    }

    /// <summary>Publishes the staged copy only when the recording that copied it was submitted.</summary>
    /// <param name="outcome">The recording's final submission classification.</param>
    void ISubmissionParticipant.OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        _state.Publish(outcome);
    }

    /// <summary>Compiles the embedded program and creates the root signature and the one pipeline state.</summary>
    /// <exception cref="InvalidOperationException">Initialization was attempted before, or compilation fails.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    internal void Initialize()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Screen background initialization is one-shot.");
        }

        _initializationAttempted = true;
        _device.PrepareResourceUpdates();
        var source = SceneShaderCompiler.ReadSource(SceneScreenBackgroundPipeline.ResourceName);
        var vertexShader = SceneShaderCompiler.Compile(SceneScreenBackgroundPipeline.ResourceName, source,
            SceneScreenBackgroundPipeline.VertexEntry, SceneScreenBackgroundPipeline.VertexProfile);
        var pixelShader = SceneShaderCompiler.Compile(SceneScreenBackgroundPipeline.ResourceName, source,
            SceneScreenBackgroundPipeline.PixelEntry, SceneScreenBackgroundPipeline.PixelProfile);
        _pipelines = new ShaderPipelineResources(_device.Device, 1, _device.PipelineLibrary);
        _pipelines.Initialize(
            new VersionedRootSignatureDescription(SceneScreenBackgroundPipeline.CreateRootDescription()));
        _pipeline = _pipelines.CreateGraphics(0, SceneScreenBackgroundPipeline.CreatePipelineDescription(
            _pipelines.RootSignature, vertexShader, pixelShader, _sampleCount, _depthFormat));
        _initialized = true;
    }

    /// <summary>Asks the source for this frame's image and stages its upload before the frame is recorded.</summary>
    /// <param name="source">The scene's borrowed source.</param>
    /// <param name="request">The target size, camera frame and background frame of the frame being staged.</param>
    /// <param name="maximumBytes">The complete scene texture budget, including this pass's required capacity.</param>
    /// <param name="cancellationToken">Cancellation around source callbacks and throughout capacity preparation.</param>
    /// <exception cref="InvalidOperationException">
    ///     The source describes an image outside the limits, the image exceeds the scene texture budget, the
    ///     adapter returns an unexpected copy layout, or the pass is not initialized. The source's own exceptions
    ///     propagate unchanged. The caller faults its frame either way.
    /// </exception>
    internal void Prepare(IScreenBackgroundSource source, in ScreenBackgroundRequest request, ulong maximumBytes,
        CancellationToken cancellationToken)
    {
        VerifyReady();
        ArgumentNullException.ThrowIfNull(source);
        _prepared = false;
        cancellationToken.ThrowIfCancellationRequested();
        var image = source.Describe(in request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!image.IsValid)
        {
            throw new InvalidOperationException(
                $"The screen background source {source.GetType().FullName} described an image without a valid size.");
        }

        EnsureCapacity(image, maximumBytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var bank = _state.Stage(image);
        if (bank >= 0)
        {
            Fill(source, in request, image, bank, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _drawn = image;
        _prepared = true;
    }

    /// <summary>Records a staged copy and the background draw on the scene's open recorder.</summary>
    /// <param name="commands">The scene's current recorder, with the scene's descriptor heaps bound.</param>
    /// <param name="textures">The scene's texture graph holding the reserved view.</param>
    /// <param name="targetWidth">The bound target's width in pixels.</param>
    /// <param name="targetHeight">The bound target's height in pixels.</param>
    /// <param name="targetX">The content's left edge in full-target pixels.</param>
    /// <param name="targetY">The content's top edge in full-target pixels.</param>
    /// <exception cref="InvalidOperationException">Nothing was staged for this frame, or the recorder is foreign.</exception>
    /// <remarks>The root signature changes, so the caller restores the scene's bindings before any further draw.</remarks>
    internal void Record(ID3D12GraphicsCommandList commands, SceneTextureResources textures, uint targetWidth,
        uint targetHeight, uint targetX = 0, uint targetY = 0)
    {
        VerifyReady();
        _device.VerifyRecording(commands);
        ArgumentNullException.ThrowIfNull(textures);
        if (!_prepared || _texture is null)
        {
            throw new InvalidOperationException("The screen background has no staged image for this frame.");
        }

        _prepared = false;
        if (_state.HasStagedFill)
        {
            var bank = _state.StagedBank;
            // Retain the bank's use and this publication before the copy can consume the bank.
            _bankUses[bank].EnlistRead();
            _device.EnlistCurrentFrame(this);
            commands.ResourceBarrierTransition(_texture, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
            commands.CopyTextureRegion(new TextureCopyLocation(_texture), 0, 0, 0,
                new TextureCopyLocation(_banks[bank]!.Resource, _footprints[0]));
            commands.ResourceBarrierTransition(_texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
        }

        SceneScreenBackgroundPipeline.RecordDraw(commands, _pipelines!.RootSignature, _pipeline!,
            textures.GetScreenBackgroundGpuDescriptor(), _drawn, targetWidth, targetHeight, targetX, targetY);
    }

    /// <summary>Replaces the texture, banks and staging with larger ones when the image does not fit the capacity.</summary>
    /// <param name="image">The described image.</param>
    /// <param name="maximumBytes">The complete scene texture allowance checked before retiring existing capacity.</param>
    /// <param name="cancellationToken">Cancellation before retirement, readmission and each allocation.</param>
    private void EnsureCapacity(ScreenBackgroundImage image, ulong maximumBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_texture is not null && image.Width <= _capacityWidth && image.Height <= _capacityHeight)
        {
            return;
        }

        var width = SceneScreenBackgroundPipeline.GrowCapacity(_capacityWidth, image.Width,
            SceneScreenBackgroundPipeline.CapacityColumnAlignment);
        var height = SceneScreenBackgroundPipeline.GrowCapacity(_capacityHeight, image.Height,
            SceneScreenBackgroundPipeline.CapacityRowAlignment);
        var description = ResourceDescription.Texture2D(SceneScreenBackgroundPipeline.TextureFormat, (uint)width,
            (uint)height, 1, 1);
        var textureBytes = _device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (textureBytes == 0 || textureBytes == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the screen background texture.");
        }

        // Capacity columns are whole 64-texel multiples, so a capacity row is a whole 256-byte copy pitch.
        var bankLength = checked(width * height * sizeof(uint));
        var bankBytes = SceneUploadBuffer.GetAllocationSize(_device, bankLength);
        var total = checked(textureBytes + 2 * bankBytes);
        if (total > maximumBytes)
        {
            throw new InvalidOperationException("The screen background exceeds the scene texture budget.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        // The old texture, view and banks may still be read by submitted frames: retire them first.
        _device.PrepareResourceUpdates();
        cancellationToken.ThrowIfCancellationRequested();
        _imageResources.Dispose();
        _imageResources = new RetiredResourceDisposal();
        _texture = null;
        Array.Clear(_banks);
        _staging = [];
        _capacityWidth = 0;
        _capacityHeight = 0;
        AllocationBytes = 0;
        _state.Forget();
        cancellationToken.ThrowIfCancellationRequested();
        // The old image is gone before optional scene mips are re-admitted, so every allocation fits at peak too.
        var textures = _admitTextures(total, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var texture = _device.Device.CreateCommittedResource<ID3D12Resource>(HeapProperties.DefaultHeapProperties,
            HeapFlags.None, description, ResourceStates.PixelShaderResource);
        _imageResources.Add(texture, "screen background texture");
        cancellationToken.ThrowIfCancellationRequested();
        for (var bank = 0; bank < _banks.Length; bank++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var upload = new SceneUploadBuffer(_device);
            _imageResources.Add(upload, "screen background upload bank");
            upload.Initialize(bankLength);
            _banks[bank] = upload;
            cancellationToken.ThrowIfCancellationRequested();
        }

        WriteDescriptor(texture, textures);
        cancellationToken.ThrowIfCancellationRequested();
        _staging = new uint[width * height];
        cancellationToken.ThrowIfCancellationRequested();
        _texture = texture;
        _capacityWidth = width;
        _capacityHeight = height;
        AllocationBytes = total;
    }

    /// <summary>Restores the retained background view when the scene replaces its shader-visible heap.</summary>
    /// <param name="textures">The replacement initialized texture graph.</param>
    /// <remarks>The renderer proves old GPU use retired before replacing the graph.</remarks>
    internal void RebindDescriptor(SceneTextureResources textures)
    {
        VerifyReady();
        _device.VerifyResourceUpdateAccess();
        if (_texture is { } texture)
        {
            WriteDescriptor(texture, textures);
        }
    }

    /// <summary>Writes the current image's view into the graph's reserved screen background slot.</summary>
    /// <param name="texture">The owned image storage.</param>
    /// <param name="textures">The initialized graph holding the reserved view.</param>
    private void WriteDescriptor(ID3D12Resource texture, SceneTextureResources textures)
    {
        _device.Device.CreateShaderResourceView(texture, new ShaderResourceViewDescription
        {
            Format = SceneScreenBackgroundPipeline.TextureFormat,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = DefaultShaderComponentMapping,
            Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, textures.GetScreenBackgroundCpuDescriptor());
    }

    /// <summary>Has the source write the image into managed rows at the copy pitch, then copies them into a bank.</summary>
    /// <param name="source">The source.</param>
    /// <param name="request">The request the image was described for.</param>
    /// <param name="image">The described image.</param>
    /// <param name="bank">The bank the state chose, which the last submitted copy did not read.</param>
    /// <param name="cancellationToken">Cancellation around the native wait, source callback and mapped copy.</param>
    /// <exception cref="InvalidOperationException">The adapter's copy layout differs from the admitted capacity.</exception>
    private void Fill(IScreenBackgroundSource source, in ScreenBackgroundRequest request, ScreenBackgroundImage image,
        int bank, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var upload = _banks[bank]!;
        var description = ResourceDescription.Texture2D(SceneScreenBackgroundPipeline.TextureFormat,
            (uint)image.Width, (uint)image.Height, 1, 1);
        _device.Device.GetCopyableFootprints(description, 0, 1, 0, _footprints, _rows, _rowBytes, out var totalBytes);
        var layout = _footprints[0];
        var rowPitch = layout.Footprint.RowPitch;
        if (layout.Offset != 0 || _rows[0] != (uint)image.Height ||
            _rowBytes[0] != (ulong)image.Width * sizeof(uint) || layout.Footprint.Width != (uint)image.Width ||
            layout.Footprint.Height != (uint)image.Height || rowPitch % 256 != 0 ||
            rowPitch > (uint)_capacityWidth * sizeof(uint) || totalBytes > (ulong)upload.ByteLength)
        {
            throw new InvalidOperationException("The adapter returned an unexpected screen background copy layout.");
        }

        // The managed rows already sit at the copy pitch, so one write moves the whole image into the bank.
        var stride = checked((int)(rowPitch / sizeof(uint)));
        var rows = _staging.AsSpan(0, checked((image.Height - 1) * stride + image.Width));
        cancellationToken.ThrowIfCancellationRequested();
        _bankUses[bank].PrepareWrite(_device);
        cancellationToken.ThrowIfCancellationRequested();
        source.Fill(in request, in image, new ScreenBackgroundPixels(rows, image.Width, image.Height, stride));
        cancellationToken.ThrowIfCancellationRequested();
        upload.Write(rows, 0, _bankUses[bank]);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects use before initialization, after retirement, or off the device's thread.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The pass is not initialized or is used on another thread.</exception>
    private void VerifyReady()
    {
        _device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The screen background pass is not initialized.");
        }
    }

    /// <summary>Releases the pipeline state before the root signature it depends on.</summary>
    private void ReleasePipelines()
    {
        _pipelines?.Dispose();
        _pipelines = null;
        _pipeline = null;
    }
}
