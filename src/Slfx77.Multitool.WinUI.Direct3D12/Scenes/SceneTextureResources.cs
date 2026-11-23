using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Owns exact-index scene textures, staged uploads, sRGB/linear views, complete mip uploads and explicit
///     min/mag/mip samplers.
/// </summary>
/// <remarks>
///     Register this owner before Initialize. RecordUploads runs once on the caller's current shared BeginFrame;
///     Bind and draws follow it, and an actual submission callback publishes readiness. Any recording or Present
///     failure requires retiring this owner; partially transitioned textures are never retried. The first recording
///     transfers
///     staging to the device, which releases it only after a definite abort or proven GPU retirement. Texture and
///     descriptor
///     disposal still requires the containing session's retirement proof. This owner creates no queue or submission.
///     Every texture's copy footprint is packed into shared staging pages (<see cref="SceneUploadPacking" />), each
///     starting on the 512-byte texture placement alignment; the budget charges each default texture's adapter-reported
///     allocation and each page once. All copies reading a page are recorded in the one initial recording that the
///     staging transfer covers, so a page retires only after every copy that reads it.
///     Under a distance-filtering display policy each image with a display chain is preflighted twice, with and without
///     it; <see cref="SceneDisplayMipAdmission" /> admits chains cheapest first while the whole graph fits, the graph is
///     refused only when its declared plans alone exceed the budget, and the admission is published on the pixels'
///     report. Samplers follow <see cref="SceneDisplaySampler" />. Nonmip declared bindings limit their SRV to level zero;
///     complete image views and independently allocated original-component slot two retain their established positions.
/// </remarks>
/// <param name="device">Borrowed shared device whose lifetime encloses all resources.</param>
/// <param name="pixels">Privately prepared typed texture pixels and exact selected pose/image identity.</param>
/// <param name="prepareBaseColorComponentViews">
///     Whether application draw routes can borrow raw level-zero color
///     components.
/// </param>
/// <param name="reserveScreenBackgroundDescriptor">
///     Whether the heap ends with one more renderer-reserved view for a consumer screen background; without it the heap
///     layout is exactly the one before screen backgrounds existed.
/// </param>
internal sealed class SceneTextureResources(
    Direct3D12Device device,
    SceneTexturePixels pixels,
    bool prepareBaseColorComponentViews = false,
    bool reserveScreenBackgroundDescriptor = false)
    : IDisposable, ISubmissionParticipant
{
    /// <summary>Conservative D3D12 shader-visible CBV/SRV/UAV descriptor cap, including the private fallback.</summary>
    private const int MaximumTextureDescriptors = 1_000_000;

    /// <summary>D3D12 shader-visible sampler cap, including the private default sampler.</summary>
    private const int MaximumSamplerDescriptors = 2048;

    /// <summary>D3D12's explicit default RGBA component mapping: 0, 1, 2, 3 plus the always-set mapping bit.</summary>
    private const uint DefaultShaderComponentMapping = 5768;

    /// <summary>The separate multisample opaque view following the full-chain and fifteen individual mip views.</summary>
    internal const int OpaqueSamplesDescriptor = 16;

    /// <summary>Full-chain, fifteen individual mip views and one sample-preserving opaque view.</summary>
    internal const int OpaqueDescriptorCount = 17;

    private const int MaterialRoleCount = NativeSceneMaterialLayout.TextureCount;
    private readonly Dictionary<int, ShaderDescriptorRange> _componentSamplerDescriptors = [];
    private readonly Dictionary<int, int> _effectiveAnisotropy = [];
    private readonly Dictionary<int, ShaderDescriptorRange> _imageDescriptors = [];

    private readonly Dictionary<int, (ID3D12Resource Color, ID3D12Resource Data, int ColorMips, int DataMips)>
        _imageViews = [];

    private readonly Dictionary<int, (GpuDescriptorHandle Color, GpuDescriptorHandle Data)> _levelZeroImageDescriptors =
        [];

    private readonly Dictionary<int, (ShaderDescriptorRange Texture, ShaderDescriptorRange Sampler)>
        _materialDescriptors = [];

    private readonly Dictionary<int, uint> _materialPointMagnificationMasks = [];
    private readonly Dictionary<int, int?> _requestedAnisotropy = [];
    private readonly RetiredResourceDisposal _resources = new();
    private readonly Dictionary<int, ShaderDescriptorRange> _samplerDescriptors = [];

    private readonly Dictionary<int, NativeSceneDisplayFiltering> _samplerPolicies = [];

    [SuppressMessage("Usage", "CA2213", Justification =
        "Initialize registers ReleaseUntransferredUploads in _resources before staging allocation. Unsubmitted uploads drain there; RecordUploads transfers this exact collection to device retirement before copies, and failed releases remain retained by the active owner.")]
    private readonly RetiredResourceDisposal _uploads = new();

    private int _customPointFallbackSamplerCount;
    private ID3D12DescriptorHeap[] _heaps = [];
    private bool _initializationAttempted;
    private bool _initialized;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This range is never recycled independently: it remains live until the retired _textureHeap is disposed through _resources. Successful heap disposal invalidates every range; a failed heap release retains its pool and this field for retry.")]
    private ShaderDescriptorRange? _opaqueDescriptors;

    private int _pointGatherFallbackSamplerCount;
    private bool _recorded;
    private bool _recordingAttempted;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeHeaps registers the sampler heap in _resources before Initialize allocates native storage. Dispose drains that collection after caller-proven GPU retirement and retains the heap and failed releases for retry.")]
    private ShaderDescriptorHeap? _samplerHeap;

    [SuppressMessage("Usage", "CA2213", Justification =
        "This reserved range is never recycled independently: it remains live until the retired _textureHeap is disposed through _resources. Successful heap disposal invalidates every range; a failed heap release retains its pool and this field for retry.")]
    private ShaderDescriptorRange? _screenBackgroundDescriptor;

    private bool _stopping;
    private ulong _textureAllocationBytes;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeHeaps registers the texture heap in _resources before Initialize allocates native storage. Dispose drains that collection after caller-proven GPU retirement and retains the heap and failed releases for retry.")]
    private ShaderDescriptorHeap? _textureHeap;

    private SceneTextureResource[] _textures = [];
    private ulong _uploadAllocationBytes;
    private SubmissionOutcome? _uploadOutcome;
    private int _uploadPageCount;
    private bool _uploadsTransferred;

    /// <summary>
    ///     Gets the admitted peak adapter-aligned default-texture and packed staging-page allocation bytes, including white
    ///     fallback.
    /// </summary>
    /// <remarks>Descriptor/driver overhead, CPU pixels, managed plans and other scene resources are separate budgets.</remarks>
    internal ulong AllocationBytes { get; private set; }

    /// <summary>Gets conservative aligned staging-page bytes still owned by this graph or its device submission.</summary>
    /// <remarks>
    ///     A partial allocation or failed release may retain the whole admitted staging count. Zero means the
    ///     staging owner has no pending releases; successful presentation alone never clears this count.
    /// </remarks>
    internal ulong UploadAllocationBytes => _uploads.HasPending ? _uploadAllocationBytes : 0;

    /// <summary>
    ///     Gets conservative aligned default-texture and still-owned staging bytes after any completed staging
    ///     retirement.
    /// </summary>
    /// <remarks>
    ///     Partial initialization or release may retain the full admitted texture count. Descriptor and driver costs
    ///     remain excluded.
    /// </remarks>
    internal ulong ResidentAllocationBytes => _textureAllocationBytes + UploadAllocationBytes;

    /// <summary>Gets one when the heap ends with the screen background view, else zero.</summary>
    private int ScreenBackgroundDescriptorCount => reserveScreenBackgroundDescriptor ? 1 : 0;

    /// <summary>
    ///     Releases textures, locally retained uploads and descriptors after the containing session proves GPU
    ///     retirement.
    /// </summary>
    /// <exception cref="AggregateException">A release failed; its owner stays retained for retry.</exception>
    public void Dispose()
    {
        device.VerifyAccess();
        _stopping = true;
        _resources.Dispose();
        _textures = [];
        _heaps = [];
        _textureHeap = null;
        _samplerHeap = null;
        _opaqueDescriptors = null;
        _screenBackgroundDescriptor = null;
        _imageDescriptors.Clear();
        _levelZeroImageDescriptors.Clear();
        _samplerDescriptors.Clear();
        _componentSamplerDescriptors.Clear();
        _materialDescriptors.Clear();
        _imageViews.Clear();
        _samplerPolicies.Clear();
        _materialPointMagnificationMasks.Clear();
        _requestedAnisotropy.Clear();
        _effectiveAnisotropy.Clear();
        AllocationBytes = 0;
        _textureAllocationBytes = 0;
    }

    /// <summary>Publishes upload readiness only after the exact initial recording was submitted.</summary>
    /// <param name="outcome">Actual execute or definite-abandonment fact reported once by the existing device owner.</param>
    /// <exception cref="InvalidOperationException">A submitted recording did not finish recording its complete upload.</exception>
    /// <remarks>This is not a GPU retirement proof. The device independently retains staging until its submission retires.</remarks>
    void ISubmissionParticipant.OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        VerifyReady();
        if (outcome == SubmissionOutcome.Submitted && !_recorded)
        {
            throw new InvalidOperationException("Texture uploads have no complete recording to acknowledge.");
        }

        _uploadOutcome = outcome;
    }

    /// <summary>Copies initialized graph allocation facts without exposing resources or implying retirement.</summary>
    /// <returns>Draw-time counts and admitted texture/staging bytes on the owning thread.</returns>
    internal AllocationSnapshot GetAllocationSnapshot()
    {
        VerifyReady();
        return new AllocationSnapshot(_textures.Length, _uploadPageCount,
            _textureHeap!.Capacity, _textureHeap.AllocatedCount, _samplerHeap!.Capacity, _samplerHeap.AllocatedCount,
            _textureAllocationBytes, _uploadAllocationBytes, AllocationBytes);
    }

    /// <summary>Preflights every native allocation and descriptor count before creating the texture graph.</summary>
    /// <param name="maximumAllocationBytes">Maximum combined aligned default/upload resource bytes at peak residency.</param>
    /// <param name="cancellationToken">Cancellation checked during source preflight, allocation and row copies.</param>
    /// <exception cref="ArgumentOutOfRangeException">The complete allocation graph exceeds the supplied budget.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Initialization was attempted, a descriptor cap is exceeded, or a native
    ///     footprint is invalid.
    /// </exception>
    /// <exception cref="NotSupportedException">The adapter cannot sample the required float32 texture format.</exception>
    /// <exception cref="OverflowException">A native or mapped byte domain is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled; all partial native resources remain owned.</exception>
    internal void Initialize(ulong maximumAllocationBytes, CancellationToken cancellationToken)
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Scene texture graph initialization is one-shot.");
        }

        _initializationAttempted = true;
        _resources.Add(ReleaseUntransferredUploads, "unsubmitted texture staging");
        cancellationToken.ThrowIfCancellationRequested();
        if (pixels.Images.Values.Any(static image => image.IsLinearFloat))
        {
            ValidateFloatTextureSupport();
        }

        device.PrepareResourceUpdates();
        var samplers = ReferencedSamplers(cancellationToken);
        var textureCount = checked(pixels.Images.Count + 1);
        var materials = ReferencedMaterials(cancellationToken);
        InitializeSamplerPolicies(samplers, cancellationToken);
        var imageDescriptorCount = prepareBaseColorComponentViews ? 3 : 2;
        var materialTextureStart = checked(textureCount * imageDescriptorCount);
        var componentImages = new HashSet<int>();
        var componentSamplerIdentities = new HashSet<int> { -1 };
        foreach (var materialIndex in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = materialIndex < 0 ? null : pixels.Pose.Document.Materials[materialIndex];
            if (prepareBaseColorComponentViews && material?.Texture is { } componentBinding)
            {
                componentImages.Add(componentBinding.ImageIndex);
                componentSamplerIdentities.Add(componentBinding.SamplerIndex);
            }
        }

        var textureDescriptorCount =
            checked(materialTextureStart + materials.Count * MaterialRoleCount + OpaqueDescriptorCount +
                    ScreenBackgroundDescriptorCount);
        var samplerPlan = CreateSamplerPlan(samplers, materials, componentSamplerIdentities, cancellationToken);
        var samplerCount = samplerPlan.DescriptorCount;
        if (textureDescriptorCount > MaximumTextureDescriptors || samplerCount > MaximumSamplerDescriptors)
        {
            throw new InvalidOperationException(
                "The scene exceeds the shader-visible texture or sampler descriptor cap.");
        }

        var white = new SceneTexturePlan(
            Preflight(-1, [new SceneTextureLevel(new DecodedImage(1, 1, new byte[] { 255, 255, 255, 255 }))]), null);
        // Each image's declared plan, in image order, and its plan with a display chain when preparation generated one.
        var declared = new List<SceneTexturePlan>(pixels.Images.Count);
        var display = new Dictionary<int, SceneTexturePlan>();
        var candidates = new List<SceneDisplayMipAdmission.Candidate>();
        foreach (var imageIndex in pixels.Images.Keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = PlanImage(imageIndex, pixels.GetMipLevels(imageIndex, false),
                pixels.GetMipLevels(imageIndex, true));
            if (pixels.TryGetDisplayMipLevels(imageIndex, out var colorChain, out var dataChain))
            {
                var filtered = PlanImage(imageIndex, colorChain, dataChain);
                if (componentImages.Contains(imageIndex))
                {
                    filtered = filtered.WithComponentLevelZero(plan.Primary.Levels[0],
                        level => Preflight(imageIndex, [level]));
                }

                display.Add(declared.Count, filtered);
                candidates.Add(new SceneDisplayMipAdmission.Candidate(declared.Count, Charge(filtered), Charge(plan)));
            }

            declared.Add(plan);
        }

        // GetBinding accepts any prepared nonnegative image/sampler combination, not only the source material pairs.
        // Its default sampler is reachable only with the absent binding's one-level white view, which needs no alias.
        var needsLevelZeroViews = false;
        foreach (var index in samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = pixels.Pose.Document.Samplers[index];
            if (!FilteringForSampler(index).FiltersDistance && !source.UsesMipmaps)
            {
                needsLevelZeroViews = true;
            }
        }

        var admission = AdmitDisplayChains(white, declared, display, candidates, maximumAllocationBytes,
            textureDescriptorCount, needsLevelZeroViews, cancellationToken);
        var plans = new List<SceneTexturePlan>(textureCount) { white };
        for (var ordinal = 0; ordinal < declared.Count; ordinal++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            plans.Add(admission.Admitted.Contains(ordinal) ? display[ordinal] : declared[ordinal]);
        }

        if (needsLevelZeroViews)
        {
            // Count only admitted resources: an optional chain rejected by the allocation budget needs no alias.
            foreach (var plan in plans)
            {
                cancellationToken.ThrowIfCancellationRequested();
                textureDescriptorCount = checked(textureDescriptorCount + plan.LevelZeroViewCount);
            }
        }

        if (textureDescriptorCount > MaximumTextureDescriptors)
        {
            throw new InvalidOperationException(
                "The scene exceeds the shader-visible texture or sampler descriptor cap.");
        }

        // Footprints in creation order (white, then each image's primary, data and original-component resources), also the
        // order of _textures: resource ordinal i reads packed staging range i.
        var footprints = new List<int>(textureCount);
        ulong textureTotal = 0;
        var resourceCount = 0;
        foreach (var plan in plans)
        {
            foreach (var allocation in plan.Allocations)
            {
                footprints.Add(allocation.UploadBytes);
                textureTotal = checked(textureTotal + allocation.AllocationBytes);
                resourceCount = checked(resourceCount + 1);
            }
        }

        var uploadLayout = SceneUploadPacking.PackTextureFootprints(footprints, cancellationToken);
        var uploadTotal = SceneUploadPacking.SumPageCharges(uploadLayout.PageLengths,
            length => SceneUploadBuffer.GetAllocationSize(device, length));
        var total = checked(textureTotal + uploadTotal);
        if (total > maximumAllocationBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumAllocationBytes),
                "The complete texture/upload graph exceeds its aligned resource budget.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        pixels.PublishTextureAdmission(
            admission.Admitted.Select(ordinal => declared[ordinal].Primary.ImageIndex).ToHashSet(),
            admission.Declared is { } declaredTotals ? Difference(textureTotal, declaredTotals.Texture) : 0,
            admission.Declared is { } stagingTotals ? Difference(uploadTotal, stagingTotals.Upload) : 0,
            new ReadOnlyDictionary<int, int?>(new Dictionary<int, int?>(_requestedAnisotropy)),
            new ReadOnlyDictionary<int, int>(new Dictionary<int, int>(_effectiveAnisotropy)),
            _pointGatherFallbackSamplerCount, _customPointFallbackSamplerCount);
        AllocationBytes = total;
        _uploadAllocationBytes = uploadTotal;
        _textureAllocationBytes = textureTotal;
        InitializeHeaps(textureDescriptorCount, samplerCount, cancellationToken);
        var pages = CreateUploadPages(uploadLayout.PageLengths, cancellationToken);
        _uploadPageCount = pages.Length;
        _textures = new SceneTextureResource[resourceCount];
        var resourceIndex = 0;
        for (var index = 0; index < plans.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var plan = plans[index];
            var primaryTexture = CreateTexture(plan.Primary, pages, uploadLayout.Ranges[resourceIndex],
                cancellationToken);
            _textures[resourceIndex++] = primaryTexture;
            var dataTexture = primaryTexture;
            if (plan.Data is { } data)
            {
                dataTexture = CreateTexture(data, pages, uploadLayout.Ranges[resourceIndex], cancellationToken);
                _textures[resourceIndex++] = dataTexture;
            }

            var componentTexture = plan.ComponentsUseData ? dataTexture : primaryTexture;
            if (plan.Components is { } components)
            {
                componentTexture =
                    CreateTexture(components, pages, uploadLayout.Ranges[resourceIndex], cancellationToken);
                _textures[resourceIndex++] = componentTexture;
            }

            var descriptors = _textureHeap!.Allocate(imageDescriptorCount);
            CreateTextureViews(primaryTexture.Resource, dataTexture.Resource, descriptors,
                plan.Primary.Mips.Count, (plan.Data ?? plan.Primary).Mips.Count);
            if (prepareBaseColorComponentViews)
            {
                CreateTextureView(componentTexture.Resource, descriptors.Cpu(2), 1, true);
            }

            _imageDescriptors.Add(plan.Primary.ImageIndex, descriptors);
            _imageViews.Add(plan.Primary.ImageIndex, (primaryTexture.Resource, dataTexture.Resource,
                plan.Primary.Mips.Count, (plan.Data ?? plan.Primary).Mips.Count));
        }

        InitializeLevelZeroImageViews(needsLevelZeroViews, cancellationToken);
        var physicalSamplers = new ShaderDescriptorRange[samplerPlan.Descriptions.Count];
        for (var index = 0; index < physicalSamplers.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var description = samplerPlan.Descriptions[index];
            var descriptor = _samplerHeap!.Allocate();
            physicalSamplers[index] = descriptor;
            device.Device.CreateSampler(ref description, descriptor.Cpu());
        }

        foreach (var alias in samplerPlan.Display)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _samplerDescriptors.Add(alias.Key, physicalSamplers[alias.Value]);
        }

        if (prepareBaseColorComponentViews)
        {
            foreach (var alias in samplerPlan.Components)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _componentSamplerDescriptors.Add(alias.Key, physicalSamplers[alias.Value]);
            }
        }

        InitializeMaterialTables(materials, samplerPlan, cancellationToken);
        InitializeOpaqueDescriptors();
        InitializeScreenBackgroundDescriptor();
        cancellationToken.ThrowIfCancellationRequested();
        _initialized = true;
    }

    /// <summary>Preserves the established color/data resource-sharing decisions for either declared or display levels.</summary>
    /// <param name="imageIndex">The source image.</param>
    /// <param name="colorLevels">The color interpretation.</param>
    /// <param name="dataLevels">The data interpretation.</param>
    /// <returns>The same primary and optional data plan the declared path previously built inline.</returns>
    private SceneTexturePlan PlanImage(int imageIndex, IReadOnlyList<SceneTextureLevel> colorLevels,
        IReadOnlyList<SceneTextureLevel> dataLevels)
    {
        var distinctBase = !ReferenceEquals(colorLevels[0], dataLevels[0]);
        var primary = Preflight(imageIndex, distinctBase || colorLevels.Count > 1 ? colorLevels : dataLevels);
        SceneTextureAllocation? data = distinctBase ||
                                       (colorLevels.Count > 1 && dataLevels.Count > 1 &&
                                        !ReferenceEquals(colorLevels, dataLevels))
            ? Preflight(imageIndex, dataLevels)
            : null;
        return new SceneTexturePlan(primary, data);
    }

    /// <summary>Gets the deterministic ordering cost: default allocations plus raw copy footprints.</summary>
    /// <param name="plan">One image's plan.</param>
    /// <returns>An ordering cost only; packed staging is charged exactly for every accepted graph.</returns>
    private static ulong Charge(SceneTexturePlan plan)
    {
        ulong total = 0;
        foreach (var allocation in plan.Allocations)
        {
            total = checked(total + allocation.AllocationBytes + (ulong)allocation.UploadBytes);
        }

        return total;
    }

    /// <summary>Chooses an exactly fitting prefix of the cheapest optional image chains.</summary>
    /// <param name="white">The unchanged private white texture.</param>
    /// <param name="declared">The declared plans in source-image order.</param>
    /// <param name="display">Optional display plans by declared-plan ordinal.</param>
    /// <param name="candidates">The optional chain ordering costs.</param>
    /// <param name="budget">The unchanged texture and packed staging budget.</param>
    /// <param name="textureDescriptorCount">The fixed image/material/background descriptor cost before level-zero aliases.</param>
    /// <param name="needsLevelZeroViews">Whether every admitted multi-level image role also needs a level-zero view.</param>
    /// <param name="cancellationToken">Checked while constructing every candidate graph.</param>
    /// <returns>The admitted image ordinals and the declared costs used for report deltas.</returns>
    private (HashSet<int> Admitted, (ulong Texture, ulong Upload)? Declared) AdmitDisplayChains(
        SceneTexturePlan white, List<SceneTexturePlan> declared,
        Dictionary<int, SceneTexturePlan> display, List<SceneDisplayMipAdmission.Candidate> candidates,
        ulong budget, int textureDescriptorCount, bool needsLevelZeroViews, CancellationToken cancellationToken)
    {
        // Keep Declared's preflight/native call sequence unchanged: its graph is charged once by Initialize below.
        if (!pixels.DisplayFiltering.FiltersDistance)
        {
            return ([], null);
        }

        var order = SceneDisplayMipAdmission.Order(candidates);
        int[]? descriptorCounts = null;
        if (needsLevelZeroViews)
        {
            descriptorCounts = new int[order.Length + 1];
            var count = textureDescriptorCount;
            foreach (var plan in declared)
            {
                cancellationToken.ThrowIfCancellationRequested();
                count = checked(count + plan.LevelZeroViewCount);
            }

            if (count > MaximumTextureDescriptors)
            {
                throw new InvalidOperationException(
                    "The declared scene exceeds the shader-visible texture descriptor cap.");
            }

            descriptorCounts[0] = count;
            for (var index = 0; index < order.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var ordinal = candidates[order[index]].Ordinal;
                count = checked(count + display[ordinal].LevelZeroViewCount - declared[ordinal].LevelZeroViewCount);
                descriptorCounts[index + 1] = count;
            }
        }

        var selected = new HashSet<int>();
        var pageCharges = new Dictionary<int, ulong>();

        // <summary>Charges the complete texture graph and packed upload pages for one optional-chain prefix.</summary>
        // <param name="count">Number of candidates admitted from the deterministic ordering.</param>
        // <returns>Exact default-texture and packed-upload allocation charges, including the private white texture.</returns>
        // <exception cref="OperationCanceledException">The captured token is canceled during graph or page processing.</exception>
        // <exception cref="OverflowException">Checked allocation accounting exceeds its numeric domain.</exception>
        // <remarks>
        //     Rebuilds the shared selected-ordinal set for this trial and caches device allocation queries by page
        //     length. It queries required allocation sizes without creating textures or upload buffers. Packing and
        //     device-query failures propagate; the caller rebuilds the final selected set after admission.
        // </remarks>
        (ulong Texture, ulong Upload) Totals(int count)
        {
            selected.Clear();
            for (var index = 0; index < count; index++)
            {
                selected.Add(candidates[order[index]].Ordinal);
            }

            var footprints = new List<int> { white.Primary.UploadBytes };
            var textures = white.Primary.AllocationBytes;
            for (var ordinal = 0; ordinal < declared.Count; ordinal++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var plan = selected.Contains(ordinal) ? display[ordinal] : declared[ordinal];
                foreach (var allocation in plan.Allocations)
                {
                    footprints.Add(allocation.UploadBytes);
                    textures = checked(textures + allocation.AllocationBytes);
                }
            }

            var layout = SceneUploadPacking.PackTextureFootprints(footprints, cancellationToken);
            var uploads = SceneUploadPacking.SumPageCharges(layout.PageLengths, length =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (pageCharges.TryGetValue(length, out var known))
                {
                    return known;
                }

                var charge = SceneUploadBuffer.GetAllocationSize(device, length);
                pageCharges.Add(length, charge);
                return charge;
            });
            return (textures, uploads);
        }

        var baseline = Totals(0);
        var baselineTotal = checked(baseline.Texture + baseline.Upload);
        if (baselineTotal > budget)
        {
            throw new ArgumentOutOfRangeException(nameof(budget),
                "The complete texture/upload graph exceeds its aligned resource budget.");
        }

        var admitted = SceneDisplayMipAdmission.CountAdmitted(candidates, order, baselineTotal, budget, count =>
        {
            var totals = Totals(count);
            return checked(totals.Texture + totals.Upload);
        }, count => descriptorCounts is null || descriptorCounts[count] <= MaximumTextureDescriptors);
        selected.Clear();
        for (var index = 0; index < admitted; index++)
        {
            selected.Add(candidates[order[index]].Ordinal);
        }

        return (selected, baseline);
    }

    /// <summary>Reports only added bytes; a different packing may reduce a staging total.</summary>
    /// <param name="actual">The admitted graph's charge.</param>
    /// <param name="declared">The declared graph's charge.</param>
    /// <returns>The nonnegative extra allocation.</returns>
    private static ulong Difference(ulong actual, ulong declared)
    {
        return actual > declared ? actual - declared : 0;
    }

    /// <summary>Builds the exact physical plan after policy admission without changing logical source identities.</summary>
    /// <param name="samplers">The original referenced source indices.</param>
    /// <param name="materials">The original material indices, including the private fallback.</param>
    /// <param name="componentSamplers">Indices whose component views are reachable.</param>
    /// <param name="cancellationToken">Cancellation during bounded source enumeration.</param>
    /// <returns>One immutable count/allocation plan with complete effective sampler descriptions.</returns>
    private SceneDisplaySampler.DescriptorPlan CreateSamplerPlan(IEnumerable<int> samplers,
        IEnumerable<int> materials, ISet<int> componentSamplers, CancellationToken cancellationToken)
    {
        var descriptions = new List<(int, SamplerDescription, SamplerDescription)>();
        foreach (var index in samplers.Prepend(-1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = SourceSampler(index);
            var display = SceneDisplaySampler.Create(source, FilteringForSampler(index));
            var component = prepareBaseColorComponentViews && componentSamplers.Contains(index)
                ? SceneDisplaySampler.CreateComponentView(source)
                : display;
            descriptions.Add((index, display, component));
        }

        var tables = new List<(int, IReadOnlyList<int>)>();
        foreach (var index in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = index < 0 ? null : pixels.Pose.Document.Materials[index];
            var slots = new int[MaterialRoleCount];
            for (var role = 0; role < slots.Length; role++)
            {
                slots[role] = MaterialTexture(material, role)?.SamplerIndex ?? -1;
            }

            tables.Add((index, slots));
        }

        return SceneDisplaySampler.DescriptorPlan.Create(descriptions, tables, cancellationToken);
    }

    /// <summary>Uses the graph-admitted policy; precision fallback is never widened by format admission.</summary>
    private NativeSceneDisplayFiltering FilteringForSampler(int index)
    {
        return _samplerPolicies.TryGetValue(index, out var admitted) ? admitted : pixels.FilteringForSampler(index);
    }

    /// <summary>Resolves nullable authored intent and validates the actual reachable typed formats before creating samplers.</summary>
    /// <remarks>
    ///     SceneRenderer passes prepareBaseColorComponentViews for every application draw route, not only component users.
    ///     Existing application shaders have no point-gather contract: their display-only point requests stay N=1 and
    ///     authored point anisotropy is refused. GetBinding can pair any prepared image/sampler, so all reachable typed
    ///     formats participate in admission. Format queries allocate no texture, descriptor, queue or copied payload.
    /// </remarks>
    private void InitializeSamplerPolicies(IEnumerable<int> samplers, CancellationToken cancellationToken)
    {
        var indices = samplers.Prepend(-1).ToArray();
        var needsPoint = indices.Any(index => SceneDisplaySampler.RequiresPointMagnification(SourceSampler(index),
            pixels.FilteringForSampler(index)));
        var gather = !prepareBaseColorComponentViews;
        if (needsPoint && gather)
        {
            // White and ordinary image views expose both formats; float views exist only when actually prepared.
            var colorGather = SupportsGather(Format.R8G8B8A8_UNorm_SRgb);
            var dataGather = SupportsGather(Format.R8G8B8A8_UNorm);
            gather = colorGather && dataGather;
            if (pixels.Images.Values.Any(static image => image.IsLinearFloat))
            {
                var floatGather = SupportsGather(Format.R32G32B32A32_Float);
                gather = gather && floatGather;
            }
        }

        foreach (var index in indices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = SourceSampler(index);
            var requested = pixels.FilteringForSampler(index);
            var effective = SceneDisplaySampler.AdmitPointMagnification(source, requested, gather);
            _samplerPolicies.Add(index, effective);
            if (source.Anisotropy is { } authored)
            {
                _requestedAnisotropy.Add(index, authored.Maximum);
            }

            var maximum = SceneDisplaySampler.ResolveMaximumAnisotropy(source, effective);
            if (maximum > 0)
            {
                _effectiveAnisotropy.Add(index, maximum);
            }

            if (!ReferenceEquals(requested, effective))
            {
                _pointGatherFallbackSamplerCount++;
                if (prepareBaseColorComponentViews)
                {
                    _customPointFallbackSamplerCount++;
                }
            }
        }
    }

    /// <summary>Checks gather independently of filtering for the exact SRV format, including all RGBA component selectors.</summary>
    private bool SupportsGather(Format format)
    {
        return device.Device.CheckFormatSupport(format, out var support, out _) &&
               (support & FormatSupport1.ShaderGather) != 0;
    }

    /// <summary>Returns the exact original sampler or the existing white fallback declaration.</summary>
    private SceneSampler SourceSampler(int index)
    {
        return index < 0
            ? new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)
            : pixels.Pose.Document.Samplers[index];
    }

    /// <summary>Requires filtered float32 texture and mip support before allocating a high-precision resource graph.</summary>
    /// <exception cref="NotSupportedException">The format query fails or a required sampling capability is absent.</exception>
    private void ValidateFloatTextureSupport()
    {
        var supported = device.Device.CheckFormatSupport(Format.R32G32B32A32_Float, out var support, out _);
        const FormatSupport1 required = FormatSupport1.Texture2D | FormatSupport1.ShaderSample | FormatSupport1.Mip;
        if (!supported || (support & required) != required)
        {
            throw new NotSupportedException(
                "The graphics adapter cannot sample RGBA float32 scene textures and mip levels.");
        }
    }

    /// <summary>Records the complete initial upload exactly once; completed later frames require no upload commands.</summary>
    /// <param name="commands">The exact current shared BeginFrame recorder.</param>
    /// <exception cref="InvalidOperationException">Recording is foreign, previously failed, or awaits a submission outcome.</exception>
    /// <remarks>
    ///     The attempted flag precedes all native calls. The device receives the complete staging owner before
    ///     any copy command is recorded, so partial recording retains one retirement owner. A rejected transfer leaves
    ///     ownership here. On any failure the caller must retire this graph, never retry it.
    /// </remarks>
    internal void RecordUploads(ID3D12GraphicsCommandList commands)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if (_uploadOutcome == SubmissionOutcome.Submitted)
        {
            return;
        }

        if (_recordingAttempted)
        {
            throw new InvalidOperationException(
                "A texture upload recording cannot be retried without proven submission.");
        }

        _recordingAttempted = true;
        device.EnlistCurrentFrame(this);
        device.RetireAfterCurrentFrame(_uploads, "scene texture upload staging");
        _uploadsTransferred = true;
        foreach (var texture in _textures)
        {
            texture.RecordUpload(commands);
        }

        _recorded = true;
    }

    /// <summary>Binds the two shader-visible descriptor heaps after uploads were recorded on the current initial frame.</summary>
    /// <param name="commands">The exact current shared BeginFrame recorder.</param>
    /// <exception cref="InvalidOperationException">The recorder is foreign or initial upload recording is incomplete.</exception>
    internal void Bind(ID3D12GraphicsCommandList commands)
    {
        VerifyReady();
        device.VerifyRecording(commands);
        if (!_recorded ||
            _uploadOutcome is SubmissionOutcome.DefinitelyAbandoned or SubmissionOutcome.SubmissionUncertain)
        {
            throw new InvalidOperationException(
                "Scene texture uploads must be recorded on a viable frame before binding for draws.");
        }

        commands.SetDescriptorHeaps(_heaps);
    }

    /// <summary>Resolves exact source image/sampler identities, or the private white/default pair for an absent binding.</summary>
    /// <param name="binding">An exact selected source binding; no label/content aliases or unselected resources are admitted.</param>
    /// <param name="linear">Whether the role samples original UNORM data rather than sRGB base color.</param>
    /// <returns>Named borrowed texture and sampler handles valid until the retired owner is disposed.</returns>
    /// <exception cref="ArgumentException">The binding names an unprepared image or sampler.</exception>
    internal (GpuDescriptorHandle Texture, GpuDescriptorHandle Sampler) GetBinding(SceneTextureBinding? binding,
        bool linear = false)
    {
        VerifyReady();
        var texture = _imageDescriptors[-1];
        var sampler = _samplerDescriptors[-1];
        if (binding is { } source && (source.ImageIndex < 0 || source.SamplerIndex < 0 ||
                                      !_imageDescriptors.TryGetValue(source.ImageIndex, out texture) ||
                                      !_samplerDescriptors.TryGetValue(source.SamplerIndex, out sampler)))
        {
            throw new ArgumentException("The texture binding is outside the prepared selected source domain.",
                nameof(binding));
        }

        var imageIndex = binding?.ImageIndex ?? -1;
        var samplerIndex = binding?.SamplerIndex ?? -1;
        var sourceSampler = binding is { } selected
            ? pixels.Pose.Document.Samplers[selected.SamplerIndex]
            : new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
        var views = _imageViews[imageIndex];
        var availableMips = linear ? views.DataMips : views.ColorMips;
        var visibleMips = SceneDisplaySampler.VisibleMipCount(sourceSampler, FilteringForSampler(samplerIndex),
            availableMips);
        var textureHandle = texture.Gpu(linear ? 1 : 0);
        if (visibleMips != availableMips)
        {
            var levelZero = _levelZeroImageDescriptors[imageIndex];
            textureHandle = linear ? levelZero.Data : levelZero.Color;
        }

        return (textureHandle, sampler.Gpu());
    }

    /// <summary>
    ///     Gets contiguous eleven-role texture and sampler tables for one selected original material or the
    ///     absent-material fallback.
    /// </summary>
    /// <param name="materialIndex">The exact source material index, or null for unmaterialed geometry.</param>
    /// <returns>Borrowed shader-visible table starts valid through this owner's GPU retirement.</returns>
    /// <exception cref="ArgumentException">The material is outside the prepared selected source domain.</exception>
    internal (GpuDescriptorHandle Texture, GpuDescriptorHandle Sampler) GetMaterialBinding(int? materialIndex)
    {
        VerifyReady();
        if (materialIndex < 0 || !_materialDescriptors.TryGetValue(materialIndex ?? -1, out var slots))
        {
            throw new ArgumentException("The material is outside the prepared selected source domain.",
                nameof(materialIndex));
        }

        return (slots.Texture.Gpu(), slots.Sampler.Gpu());
    }

    /// <summary>Gets the stock shader's exact eleven-role independent point-magnification mask without changing its ABI.</summary>
    internal uint GetPointMagnificationMask(int? materialIndex)
    {
        VerifyReady();
        if (materialIndex < 0 || !_materialPointMagnificationMasks.TryGetValue(materialIndex ?? -1, out var mask))
        {
            throw new ArgumentException("The material is outside the prepared selected source domain.",
                nameof(materialIndex));
        }

        return mask;
    }

    /// <summary>Gets the admitted hardware maximum for one already prepared exact source binding.</summary>
    internal int GetMaximumAnisotropy(SceneTextureBinding? binding)
    {
        _ = GetBinding(binding);
        var index = binding?.SamplerIndex ?? -1;
        return SceneDisplaySampler.ResolveMaximumAnisotropy(SourceSampler(index), FilteringForSampler(index));
    }

    /// <summary>Borrows one prepared base-color level without sRGB decoding or generated mip interpretation.</summary>
    /// <param name="materialIndex">The exact selected material index, or null for the white fallback.</param>
    /// <returns>One component-preserving SRV and the declared material sampler, valid through GPU retirement.</returns>
    /// <exception cref="InvalidOperationException">This ordinary scene has no application component-view descriptors.</exception>
    /// <exception cref="ArgumentException">The material is outside the prepared selected source domain.</exception>
    internal (GpuDescriptorHandle Texture, GpuDescriptorHandle Sampler) GetBaseColorLevelZeroBinding(int? materialIndex)
    {
        VerifyReady();
        if (!prepareBaseColorComponentViews)
        {
            throw new InvalidOperationException("Base-color component views require an application draw route.");
        }

        if (materialIndex < 0 || !_materialDescriptors.ContainsKey(materialIndex ?? -1))
        {
            throw new ArgumentException("The material is outside the prepared selected source domain.",
                nameof(materialIndex));
        }

        var material = materialIndex is { } index ? pixels.Pose.Document.Materials[index] : null;
        var binding = material?.Texture;
        return (_imageDescriptors[binding?.ImageIndex ?? -1].Gpu(2),
            _componentSamplerDescriptors[binding?.SamplerIndex ?? -1].Gpu());
    }

    /// <summary>Gets a reserved CPU view slot in the existing heap for the owning renderer's opaque-color resources.</summary>
    /// <param name="slot">Zero for the full chain, one through fifteen for mips, or sixteen for the multisample view.</param>
    /// <returns>The descriptor location, initially a valid null sRGB view.</returns>
    /// <remarks>The caller must prove GPU users retired before rewriting any previously submitted descriptor.</remarks>
    internal CpuDescriptorHandle GetOpaqueCpuDescriptor(int slot)
    {
        VerifyOpaqueSlot(slot);
        return _opaqueDescriptors!.Cpu(slot);
    }

    /// <summary>Gets one opaque-color descriptor without changing the scene's bound descriptor heaps.</summary>
    /// <param name="slot">Zero for the full chain, one through fifteen for mips, or sixteen for the multisample view.</param>
    /// <returns>The borrowed shader-visible descriptor valid through scene retirement.</returns>
    internal GpuDescriptorHandle GetOpaqueGpuDescriptor(int slot)
    {
        VerifyOpaqueSlot(slot);
        return _opaqueDescriptors!.Gpu(slot);
    }

    /// <summary>Rejects out-of-range reserved descriptors and unavailable owner state.</summary>
    /// <param name="slot">The requested private opaque-color descriptor ordinal.</param>
    private void VerifyOpaqueSlot(int slot)
    {
        VerifyReady();
        if ((uint)slot >= OpaqueDescriptorCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }
    }

    /// <summary>Gets the reserved CPU view slot for the owning renderer's screen background image.</summary>
    /// <returns>The descriptor location, initially a valid null sRGB view.</returns>
    /// <exception cref="InvalidOperationException">This graph reserved no screen background view.</exception>
    /// <remarks>The caller must prove GPU users retired before rewriting a previously submitted descriptor.</remarks>
    internal CpuDescriptorHandle GetScreenBackgroundCpuDescriptor()
    {
        return RequireScreenBackgroundDescriptor().Cpu();
    }

    /// <summary>Gets the screen background view without changing the scene's bound descriptor heaps.</summary>
    /// <returns>The borrowed shader-visible descriptor valid through scene retirement.</returns>
    /// <exception cref="InvalidOperationException">This graph reserved no screen background view.</exception>
    internal GpuDescriptorHandle GetScreenBackgroundGpuDescriptor()
    {
        return RequireScreenBackgroundDescriptor().Gpu();
    }

    /// <summary>Rejects screen background access on a graph that reserved no view for it, or before it is ready.</summary>
    /// <returns>The reserved one-descriptor range.</returns>
    /// <exception cref="InvalidOperationException">No view was reserved, or the graph is not initialized.</exception>
    private ShaderDescriptorRange RequireScreenBackgroundDescriptor()
    {
        VerifyReady();
        return _screenBackgroundDescriptor ??
               throw new InvalidOperationException("This scene texture graph reserved no screen background view.");
    }

    /// <summary>Collects exact selected material identities plus a private absent-material fallback.</summary>
    /// <param name="cancellationToken">Cancellation observed while traversing selected instances.</param>
    /// <returns>The sorted material domain, with the private minus-one fallback first.</returns>
    private SortedSet<int> ReferencedMaterials(CancellationToken cancellationToken)
    {
        var result = new SortedSet<int> { -1 };
        foreach (var instance in pixels.Pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pixels.Pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is { } index)
            {
                result.Add(index);
            }
        }

        return result;
    }

    /// <summary>Appends level-zero color/data aliases after every established image range, reusing one-level views.</summary>
    /// <param name="required">Whether a prepared effective Declared nonmip sampler can be paired with any image.</param>
    /// <param name="cancellationToken">Checked per image and before each alias descriptor is created.</param>
    /// <remarks>Aliases retain their role's actual resource and sRGB/data format; raw component slot two is never used.</remarks>
    private void InitializeLevelZeroImageViews(bool required, CancellationToken cancellationToken)
    {
        if (!required)
        {
            return;
        }

        foreach (var (imageIndex, views) in _imageViews)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var descriptors = _imageDescriptors[imageIndex];
            var color = descriptors.Gpu();
            var data = descriptors.Gpu(1);
            if (views.ColorMips > 1)
            {
                var alias = _textureHeap!.Allocate();
                CreateTextureView(views.Color, alias.Cpu(), 1, false);
                color = alias.Gpu();
            }

            if (views.DataMips > 1)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var alias = _textureHeap!.Allocate();
                CreateTextureView(views.Data, alias.Cpu(), 1, true);
                data = alias.Gpu();
            }

            _levelZeroImageDescriptors.Add(imageIndex, (color, data));
        }
    }

    /// <summary>
    ///     Allocates material tables after image and individual sampler ranges, preserving their established shader
    ///     layout.
    /// </summary>
    /// <param name="materials">The preflighted material domain in its original sorted order.</param>
    /// <param name="cancellationToken">Cancellation checked per material before native descriptor creation.</param>
    /// <param name="plan">The same complete effective-description plan used for cap admission.</param>
    /// <remarks>Physical tables share only when all eleven effective descriptions agree in role order.</remarks>
    private void InitializeMaterialTables(IEnumerable<int> materials, SceneDisplaySampler.DescriptorPlan plan,
        CancellationToken cancellationToken)
    {
        var samplerTables = new ShaderDescriptorRange[plan.Tables.Count];
        for (var table = 0; table < samplerTables.Length; table++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var slots = _samplerHeap!.Allocate(MaterialRoleCount);
            samplerTables[table] = slots;
            for (var role = 0; role < MaterialRoleCount; role++)
            {
                var description = plan.Descriptions[plan.Tables[table][role]];
                device.Device.CreateSampler(ref description, slots.Cpu(role));
            }
        }

        foreach (var materialIndex in materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = materialIndex < 0 ? null : pixels.Pose.Document.Materials[materialIndex];
            var textureSlots = _textureHeap!.Allocate(MaterialRoleCount);
            var samplerSlots = samplerTables[plan.Materials[materialIndex]];
            _materialDescriptors.Add(materialIndex, (textureSlots, samplerSlots));
            uint pointMask = 0;
            for (var role = 0; role < MaterialRoleCount; role++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var binding = MaterialTexture(material, role);
                var views = _imageViews[binding?.ImageIndex ?? -1];
                var linear = role is 1 or 2 or 3 or 4 or 7 or 8 or 9 or 10;
                var sourceSampler = binding is { } source
                    ? pixels.Pose.Document.Samplers[source.SamplerIndex]
                    : new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat);
                var effectivePolicy = FilteringForSampler(binding?.SamplerIndex ?? -1);
                if (SceneDisplaySampler.RequiresPointMagnification(sourceSampler, effectivePolicy))
                {
                    pointMask |= 1u << role;
                }

                var visibleMips = SceneDisplaySampler.VisibleMipCount(sourceSampler, effectivePolicy,
                    linear ? views.DataMips : views.ColorMips);
                CreateTextureView(linear ? views.Data : views.Color, textureSlots.Cpu(role),
                    visibleMips, linear);
            }

            _materialPointMagnificationMasks.Add(materialIndex, pointMask);
        }
    }

    /// <summary>Allocates the final opaque range and initializes every slot before any graphics command can reference it.</summary>
    private void InitializeOpaqueDescriptors()
    {
        _opaqueDescriptors = _textureHeap!.Allocate(OpaqueDescriptorCount);
        for (var slot = 0; slot < OpaqueDescriptorCount; slot++)
        {
            device.Device.CreateShaderResourceView(null, new ShaderResourceViewDescription
            {
                Format = Format.B8G8R8A8_UNorm_SRgb,
                ViewDimension = slot == OpaqueSamplesDescriptor
                    ? ShaderResourceViewDimension.Texture2DMultisampled
                    : ShaderResourceViewDimension.Texture2D,
                Shader4ComponentMapping = DefaultShaderComponentMapping,
                Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
            }, _opaqueDescriptors.Cpu(slot));
        }
    }

    /// <summary>
    ///     Allocates the optional screen background view after the opaque range, as a valid null sRGB view until its owner
    ///     writes the image's view; a graph without the reservation allocates nothing.
    /// </summary>
    private void InitializeScreenBackgroundDescriptor()
    {
        if (!reserveScreenBackgroundDescriptor)
        {
            return;
        }

        _screenBackgroundDescriptor = _textureHeap!.Allocate();
        device.Device.CreateShaderResourceView(null, new ShaderResourceViewDescription
        {
            Format = Format.R8G8B8A8_UNorm_SRgb,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = DefaultShaderComponentMapping,
            Texture2D = new Texture2DShaderResourceView { MipLevels = 1 }
        }, _screenBackgroundDescriptor.Cpu());
    }

    /// <summary>Selects the exact source binding in the shader's fixed eleven-role order.</summary>
    /// <param name="material">The material, or null when every role uses its neutral fallback.</param>
    /// <param name="role">Original eight roles followed by clearcoat strength, roughness and normal.</param>
    /// <returns>The optional original binding.</returns>
    private static SceneTextureBinding? MaterialTexture(SceneMaterial? material, int role)
    {
        return role switch
        {
            0 => material?.Texture, 1 => material?.NormalTexture, 2 => material?.OcclusionTexture,
            3 => material?.MetallicRoughnessTexture, 4 => material?.SpecularTexture,
            5 => material?.EmissiveTexture, 6 => material?.SpecularColorTexture, 7 => material?.TransmissionTexture,
            8 => material?.ClearcoatTexture, 9 => material?.ClearcoatRoughnessTexture,
            10 => material?.ClearcoatNormalTexture,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }

    /// <summary>
    ///     Collects original sampler indices used by selected materials, preserving independent equal-valued sampler
    ///     identities.
    /// </summary>
    /// <param name="cancellationToken">Cancellation observed per selected draw.</param>
    /// <returns>A sorted fixed source-index domain without a synthetic Core sampler.</returns>
    private SortedSet<int> ReferencedSamplers(CancellationToken cancellationToken)
    {
        var result = new SortedSet<int>();
        foreach (var instance in pixels.Pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pixels.Pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex)
            {
                continue;
            }

            var material = pixels.Pose.Document.Materials[materialIndex];
            AddSampler(material.Texture, result);
            AddSampler(material.NormalTexture, result);
            AddSampler(material.OcclusionTexture, result);
            AddSampler(material.MetallicRoughnessTexture, result);
            AddSampler(material.SpecularTexture, result);
            AddSampler(material.EmissiveTexture, result);
            AddSampler(material.SpecularColorTexture, result);
            AddSampler(material.TransmissionTexture, result);
            AddSampler(material.ClearcoatTexture, result);
            AddSampler(material.ClearcoatRoughnessTexture, result);
            AddSampler(material.ClearcoatNormalTexture, result);
        }

        if (pixels.ApplicationTextures is { } applicationTextures)
        {
            foreach (var entry in applicationTextures.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                AddSampler(entry.Binding, result);
            }
        }

        return result;
    }

    /// <summary>Retains one original map sampler only when its exact image was included in pixel preparation.</summary>
    /// <param name="binding">An optional base-color, normal or occlusion map.</param>
    /// <param name="samplers">The selected source-index set, preserving equal-valued sampler identities.</param>
    private void AddSampler(SceneTextureBinding? binding, SortedSet<int> samplers)
    {
        if (binding is not { } source)
        {
            return;
        }

        if (!pixels.Images.ContainsKey(source.ImageIndex))
        {
            throw new InvalidOperationException(
                "Selected material pixels are missing from the exact prepared image set.");
        }

        samplers.Add(source.SamplerIndex);
    }

    /// <summary>Registers every staging page in the staging bundle before creating and mapping it.</summary>
    /// <param name="pageLengths">The admitted page lengths of the packed footprint layout.</param>
    /// <param name="cancellationToken">Cancellation checked before each native page allocation.</param>
    /// <returns>The initialized pages in layout order, owned by the staging bundle and borrowed by their textures.</returns>
    private SceneUploadBuffer[] CreateUploadPages(IReadOnlyList<int> pageLengths, CancellationToken cancellationToken)
    {
        var pages = new SceneUploadBuffer[pageLengths.Count];
        for (var page = 0; page < pages.Length; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var upload = new SceneUploadBuffer(device);
            _uploads.Add(upload, "texture staging page");
            pages[page] = upload;
            upload.Initialize(pageLengths[page]);
        }

        return pages;
    }

    /// <summary>Registers a texture before allocating it, then copies its rows into its range of a shared staging page.</summary>
    /// <param name="allocation">The fully admitted source levels and native placements, offsets relative to the texture.</param>
    /// <param name="pages">The initialized staging pages, owned by the staging bundle.</param>
    /// <param name="range">This texture's packed footprint range.</param>
    /// <param name="cancellationToken">Cancellation checked while copying each level and row.</param>
    /// <returns>An initialized resource retained by this owner even if a later operation fails.</returns>
    /// <exception cref="InvalidOperationException">The range differs from the admitted footprint or its alignment.</exception>
    private SceneTextureResource CreateTexture(SceneTextureAllocation allocation, SceneUploadBuffer[] pages,
        SceneUploadPacking.PackedRange range, CancellationToken cancellationToken)
    {
        if (range.Length != allocation.UploadBytes || range.Offset % SceneUploadPacking.TextureFootprintAlignment != 0)
        {
            throw new InvalidOperationException("A texture's staging range differs from its admitted footprint.");
        }

        var placed = PlaceInPage(allocation, range.Offset);
        var page = pages[range.Page];
        var texture = new SceneTextureResource(device, placed, page);
        _resources.Add(texture, "scene default texture");
        texture.Initialize();
        WriteRows(placed, page, cancellationToken);
        return texture;
    }

    /// <summary>Moves every subresource footprint of one texture to its packed range in a shared staging page.</summary>
    /// <param name="allocation">Admitted footprints whose offsets start at zero for this texture.</param>
    /// <param name="pageOffset">The range's offset in its page, a multiple of the 512-byte texture placement alignment.</param>
    /// <returns>The same allocation with every footprint offset moved by the range offset; row pitches are unchanged.</returns>
    private static SceneTextureAllocation PlaceInPage(SceneTextureAllocation allocation, int pageOffset)
    {
        var mips = new SceneTextureMipAllocation[allocation.Mips.Count];
        for (var mip = 0; mip < mips.Length; mip++)
        {
            var source = allocation.Mips[mip];
            var footprint = source.Footprint;
            footprint.Offset = checked(footprint.Offset + (ulong)pageOffset);
            mips[mip] = source with { Footprint = footprint };
        }

        return allocation with { Mips = mips };
    }

    /// <summary>Creates exact color/data views, sharing level zero where their lower filtering interpretations permit it.</summary>
    /// <param name="color">The resource supplying the color view.</param>
    /// <param name="data">The resource supplying the linear-data view, possibly the same resource.</param>
    /// <param name="descriptors">The live range, whose first two slots hold color then linear UNORM.</param>
    /// <param name="colorMips">Complete levels available to the sRGB view.</param>
    /// <param name="dataMips">Complete levels available to the linear view.</param>
    private void CreateTextureViews(ID3D12Resource color, ID3D12Resource data, ShaderDescriptorRange descriptors,
        int colorMips, int dataMips)
    {
        CreateTextureView(color, descriptors.Cpu(), colorMips, false);
        CreateTextureView(data, descriptors.Cpu(1), dataMips, true);
    }

    /// <summary>Creates one exact color or data view directly in its admitted shader-visible slot.</summary>
    /// <param name="resource">The retained resource supplying the correct filtered mip chain.</param>
    /// <param name="descriptor">The CPU handle obtained from the owning live descriptor range.</param>
    /// <param name="mips">The complete available mip count.</param>
    /// <param name="linear">Whether the view must preserve linear data rather than decode sRGB color.</param>
    private void CreateTextureView(ID3D12Resource resource, CpuDescriptorHandle descriptor, int mips, bool linear)
    {
        device.Device.CreateShaderResourceView(resource, new ShaderResourceViewDescription
        {
            Format = resource.Description.Format == Format.R32G32B32A32_Float
                ? Format.R32G32B32A32_Float
                : linear
                    ? Format.R8G8B8A8_UNorm
                    : Format.R8G8B8A8_UNorm_SRgb,
            ViewDimension = ShaderResourceViewDimension.Texture2D,
            Shader4ComponentMapping = DefaultShaderComponentMapping,
            Texture2D = new Texture2DShaderResourceView
            {
                MostDetailedMip = 0, MipLevels = checked((uint)mips),
                PlaneSlice = 0, ResourceMinLODClamp = 0
            }
        }, descriptor);
    }

    /// <summary>Queries every mip footprint and the default resource's aligned allocation before creating any resource.</summary>
    /// <param name="imageIndex">The original image identity or private fallback sentinel.</param>
    /// <param name="levels">
    ///     Privately prepared complete levels with one common storage format, including their original
    ///     dimensions.
    /// </param>
    /// <returns>
    ///     Checked source levels, all padded row placements relative to the texture, the footprint length and the
    ///     default resource's allocation cost.
    /// </returns>
    /// <exception cref="InvalidOperationException">Native dimensions, placements or allocation information are incompatible.</exception>
    /// <exception cref="OverflowException">A native or mapped byte domain is exceeded.</exception>
    private SceneTextureAllocation Preflight(int imageIndex, IReadOnlyList<SceneTextureLevel> levels)
    {
        var first = levels[0];
        var count = checked((ushort)levels.Count);
        var description = ResourceDescription.Texture2D(
            first.IsLinearFloat ? Format.R32G32B32A32_Float : Format.R8G8B8A8_Typeless,
            checked((uint)first.Width), checked((uint)first.Height), 1, count);
        var footprints = new PlacedSubresourceFootPrint[count];
        var rows = new uint[count];
        var rowBytes = new ulong[count];
        device.Device.GetCopyableFootprints(description, 0, count, 0, footprints, rows, rowBytes, out var totalBytes);
        if (totalBytes == 0 || totalBytes == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the scene mip footprint.");
        }

        var mips = new SceneTextureMipAllocation[count];
        ulong previousEnd = 0;
        for (var mip = 0; mip < count; mip++)
        {
            var level = levels[mip];
            var footprint = footprints[mip];
            var expectedRowBytes = checked(level.Width * level.BytesPerPixel);
            var lastByte = checked(footprint.Offset +
                                   (rows[mip] == 0 ? 0 : (ulong)(rows[mip] - 1) * footprint.Footprint.RowPitch) +
                                   rowBytes[mip]);
            if (level.IsLinearFloat != first.IsLinearFloat || level.Width != Math.Max(first.Width >> mip, 1) ||
                level.Height != Math.Max(first.Height >> mip, 1) ||
                rows[mip] != (uint)level.Height || rowBytes[mip] != (ulong)expectedRowBytes ||
                footprint.Footprint.Width != (uint)level.Width || footprint.Footprint.Height != (uint)level.Height ||
                footprint.Footprint.Depth != 1 || footprint.Footprint.RowPitch < rowBytes[mip] ||
                footprint.Footprint.RowPitch % 256 != 0 || footprint.Offset % 512 != 0 ||
                footprint.Footprint.Format != description.Format || footprint.Offset < previousEnd ||
                lastByte > totalBytes)
            {
                throw new InvalidOperationException(
                    "A native mip footprint differs from its admitted typed pixel source.");
            }

            mips[mip] = new SceneTextureMipAllocation(footprint, rows[mip], expectedRowBytes);
            previousEnd = lastByte;
        }

        var uploadBytes = checked((int)totalBytes);
        var allocation = device.Device.GetResourceAllocationInfo(0, description).SizeInBytes;
        if (allocation == 0 || allocation == ulong.MaxValue)
        {
            throw new InvalidOperationException("The adapter rejected the scene texture allocation.");
        }

        // Staging lives in shared pages that Initialize charges once per page, so a texture owns no staging allocation of
        // its own: its upload charge is zero and its allocation is the default resource alone.
        return new SceneTextureAllocation(imageIndex, levels, description, mips, uploadBytes, 0, allocation);
    }

    /// <summary>Releases staging from failed preparation or an unrecorded graph while preserving device-owned submissions.</summary>
    /// <remarks>
    ///     The device becomes the sole release owner immediately after a successful transfer. Failed local
    ///     releases remain in the staging collection and keep this cleanup action pending for a later retired retry.
    /// </remarks>
    /// <exception cref="AggregateException">A local staging release failed and remains owned.</exception>
    private void ReleaseUntransferredUploads()
    {
        if (!_uploadsTransferred)
        {
            _uploads.Dispose();
        }
    }

    /// <summary>Creates both descriptor owners before populating any individual view or sampler.</summary>
    /// <param name="textureCount">Admitted individual, material-table and opaque-color view slots including fallbacks.</param>
    /// <param name="samplerCount">Admitted individual and deduplicated material-table sampler slots including defaults.</param>
    /// <param name="cancellationToken">Cancellation checked before each native heap allocation.</param>
    private void InitializeHeaps(int textureCount, int samplerCount, CancellationToken cancellationToken)
    {
        _textureHeap = new ShaderDescriptorHeap(device.Device,
            DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, textureCount);
        _resources.Add(_textureHeap, "scene shader-visible texture views");
        _textureHeap.Initialize(cancellationToken);
        _samplerHeap = new ShaderDescriptorHeap(device.Device, DescriptorHeapType.Sampler, samplerCount);
        _resources.Add(_samplerHeap, "scene shader-visible samplers");
        _samplerHeap.Initialize(cancellationToken);
        _heaps = [_textureHeap.Heap, _samplerHeap.Heap];
    }

    /// <summary>
    ///     Copies only real source row bytes into actual padded native row placements, without a full-image staging
    ///     duplicate.
    /// </summary>
    /// <param name="allocation">Preflighted source identity and native layout.</param>
    /// <param name="upload">The already mapped retained upload owner.</param>
    /// <param name="cancellationToken">Cancellation observed for every source row.</param>
    private static void WriteRows(SceneTextureAllocation allocation, SceneUploadBuffer upload,
        CancellationToken cancellationToken)
    {
        for (var mip = 0; mip < allocation.Mips.Count; mip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layout = allocation.Mips[mip];
            var data = allocation.Levels[mip].Pixels.Span;
            for (uint row = 0; row < layout.RowCount; row++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sourceOffset = checked((int)row * layout.RowBytes);
                var destinationOffset =
                    checked((int)(layout.Footprint.Offset + (ulong)row * layout.Footprint.Footprint.RowPitch));
                upload.Write(data.Slice(sourceOffset, layout.RowBytes), destinationOffset);
            }
        }
    }

    /// <summary>Rejects use before complete initialization or after retirement, on the exact device owner thread.</summary>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="InvalidOperationException">The complete texture graph is not initialized.</exception>
    private void VerifyReady()
    {
        device.VerifyAccess();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (!_initialized)
        {
            throw new InvalidOperationException("The scene texture graph is not initialized.");
        }
    }

    /// <summary>Copied initialized allocation facts, distinct from post-retirement residency or disposal.</summary>
    internal readonly record struct AllocationSnapshot(
        int TextureCount,
        int UploadPageCount,
        int TextureCapacity,
        int TextureDescriptors,
        int SamplerCapacity,
        int SamplerDescriptors,
        ulong TextureBytes,
        ulong StagingBytes,
        ulong TotalBytes);
}
