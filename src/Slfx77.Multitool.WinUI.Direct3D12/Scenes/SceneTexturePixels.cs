using DisplayAlpha = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDisplaySampler.DisplayAlpha;
using DisplayUse = Slfx77.Multitool.WinUI.Direct3D12.Scenes.SceneDisplaySampler.DisplayUse;
using System.Collections.ObjectModel;
using System.Diagnostics;
using Windows.Graphics.Imaging;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owned straight RGBA8 or linear float32 pixels for the exact images referenced by one selected scene.</summary>
/// <remarks>
///     <para>
///         PNG metadata does not alter texture colors or orientation. RGB bytes are interpreted as
///         sRGB for base color/emission and linear UNORM for normal/occlusion/metallic-roughness/specular/transmission
///         maps; alpha remains linear.
///         Each selected image identity is decoded once even when several map roles reference it. The first
///         PNG frame retains its original dimensions. Explicit mip samplers retain authored lower levels exactly,
///         including partial chains. Eight-bit chains retain their existing RGBA8 storage and share level zero.
///         A chain containing any sixteen-bit level uses float32 linear color/data interpretations throughout,
///         with distinct level-zero buffers when both roles are selected. Absent lower levels are area-filtered.
///     </para>
///     <para>
///         A distance-filtering display policy (<see cref="NativeSceneDisplayFiltering.FilteredDistance" />) adds display
///         chains, kept apart from the declared ones so the texture graph can drop them: after every declared image has
///         been charged, each RGBA8 image whose bound roles lack a complete chain gets one (
///         <see cref="RgbaDisplayMipChain" />),
///         cheapest first while the retained-pixel budget admits it, classified by the drawn materials that bind it as
///         base
///         color (blended only: alpha-weighted; alpha tested only: coverage kept at the first material's cutoff; anything
///         else: plain), with texels outside its inferred window (<see cref="SceneTexelWindows" />) replaced first and the
///         colors of texels a blended or tested image does not show filled from shown neighbors. A partial authored chain
///         is completed from its last level; the authored levels stay exact. Under
///         <see cref="NativeSceneDisplayFiltering.Declared" /> none of this runs and preparation is unchanged.
///     </para>
/// </remarks>
internal sealed class SceneTexturePixels
{
    private readonly Dictionary<int, (IReadOnlyList<SceneTextureLevel> Color, IReadOnlyList<SceneTextureLevel> Data)>
        _displayChains;

    private readonly Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> _mipChains;
    private readonly SceneDisplaySampler.PrecisionFallback _precisionFallback;
    private NativeSceneDisplayFilteringReport _displayFilteringReport;

    /// <summary>Retains only privately produced images and their exact document identity.</summary>
    /// <param name="pose">The validated pose workspace defining the selected material/image domain.</param>
    /// <param name="images">Private images indexed by original source image index.</param>
    /// <param name="pixelBytes">
    ///     Checked retained upload-pixel payload bytes, excluding object headers and native decoder
    ///     storage.
    /// </param>
    /// <param name="mipChains">Private requested color/data chains, each borrowing its already owned level zero.</param>
    /// <param name="display">The display policy's chains and report; empty under the declared policy.</param>
    /// <param name="applicationTextures">Validated application texture bindings that share the source upload lifetime.</param>
    private SceneTexturePixels(ScenePoseWorkspace pose, Dictionary<int, SceneTextureLevel> images, long pixelBytes,
        Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> mipChains,
        DisplayPreparation display, NativeSceneTextureDeclarations? applicationTextures)
    {
        ApplicationTextures = applicationTextures;
        Pose = pose;
        Images = new ReadOnlyDictionary<int, SceneTextureLevel>(images);
        PixelBytes = pixelBytes;
        _mipChains = mipChains;
        _displayChains = display.Chains;
        _displayFilteringReport = display.Report;
        _precisionFallback = display.Fallback;
    }

    /// <summary>Gets the exact selected pose domain used to prepare these immutable image bindings.</summary>
    internal ScenePoseWorkspace Pose { get; }

    /// <summary>Gets validated application texture uses whose pixels share the existing source and upload lifetime.</summary>
    internal NativeSceneTextureDeclarations? ApplicationTextures { get; }

    /// <summary>Gets owned pixel buffers by exact source image index; unreferenced images were not decoded.</summary>
    internal IReadOnlyDictionary<int, SceneTextureLevel> Images { get; }

    /// <summary>Gets retained decoded pixel payload, excluding headers, borrowed document images and decoder intermediates.</summary>
    /// <remarks>Display chains are included; they are charged after every declared image.</remarks>
    internal long PixelBytes { get; }

    /// <summary>Gets the display filtering these images were prepared for, which the texture graph's samplers follow.</summary>
    internal NativeSceneDisplayFiltering DisplayFiltering => _displayFilteringReport.Filtering;

    /// <summary>
    ///     Gets what the display filtering did: preparation's counts, completed by the texture graph's admission once a
    ///     graph initializes.
    /// </summary>
    internal NativeSceneDisplayFilteringReport DisplayFilteringReport => Volatile.Read(ref _displayFilteringReport);

    /// <summary>Gets the effective policy for one existing sampler identity, preserving high-precision sampling.</summary>
    /// <param name="samplerIndex">The exact sampler identity, or minus one for the white fallback.</param>
    /// <returns>The requested policy unless this identity is shared with a high-precision image.</returns>
    internal NativeSceneDisplayFiltering FilteringForSampler(int samplerIndex)
    {
        return _precisionFallback.Samplers.Contains(samplerIndex)
            ? NativeSceneDisplayFiltering.Declared
            : DisplayFiltering;
    }

    /// <summary>
    ///     Returns the exact prepared interpretation, or the representative base for an unused role or an RGBA8 nonmip
    ///     role.
    /// </summary>
    /// <param name="imageIndex">A selected original image identity.</param>
    /// <param name="linear">True for data channels; false for sRGB color and emission.</param>
    /// <returns>Borrowed immutable level descriptions in descending size, including original level zero.</returns>
    /// <exception cref="KeyNotFoundException">The image was not selected for preparation.</exception>
    internal IReadOnlyList<SceneTextureLevel> GetMipLevels(int imageIndex, bool linear)
    {
        return _mipChains.TryGetValue((imageIndex, linear), out var levels) ? levels : [Images[imageIndex]];
    }

    /// <summary>Gets an image's levels with its display chain, for the texture graph's optional plan.</summary>
    /// <param name="imageIndex">A selected original image identity.</param>
    /// <param name="color">The sRGB color role's levels: its display chain, or its declared levels when it has none.</param>
    /// <param name="data">The linear data role's levels, likewise; an unused role repeats the other role's list.</param>
    /// <returns>True when the image has a display chain; false leaves both lists empty.</returns>
    internal bool TryGetDisplayMipLevels(int imageIndex, out IReadOnlyList<SceneTextureLevel> color,
        out IReadOnlyList<SceneTextureLevel> data)
    {
        if (_displayChains.TryGetValue(imageIndex, out var chains))
        {
            (color, data) = chains;
            return true;
        }

        color = [];
        data = [];
        return false;
    }

    /// <summary>Completes the report with the texture graph's admission of the display chains.</summary>
    /// <param name="admittedImages">The source image identities whose display chains the graph holds.</param>
    /// <param name="extraTextureBytes">The default-texture bytes those chains add.</param>
    /// <param name="extraStagingBytes">The staging-page bytes those chains add.</param>
    /// <param name="requestedAnisotropy">Original authored requests, retaining unspecified numerical caps.</param>
    /// <param name="effectiveAnisotropy">Admitted native maxima after precision, format and shader checks.</param>
    /// <param name="pointGatherFallbackSamplers">Display-only point requests retaining trilinear sampling.</param>
    /// <param name="customPointFallbackSamplers">Those display fallbacks caused by a custom draw route.</param>
    /// <remarks>
    ///     A later graph over the same images (a recreated device) publishes again; the last admission is reported. The
    ///     report is replaced whole, so a reader on another thread sees one admission or the other.
    /// </remarks>
    internal void PublishTextureAdmission(IReadOnlySet<int> admittedImages, ulong extraTextureBytes,
        ulong extraStagingBytes,
        IReadOnlyDictionary<int, int?>? requestedAnisotropy = null,
        IReadOnlyDictionary<int, int>? effectiveAnisotropy = null, int pointGatherFallbackSamplers = 0,
        int customPointFallbackSamplers = 0)
    {
        var prepared = Volatile.Read(ref _displayFilteringReport);
        var generated = _displayChains.Count;
        Volatile.Write(ref _displayFilteringReport, prepared with
        {
            FilteredImageCount = admittedImages.Count(index => !_precisionFallback.Images.Contains(index)),
            PartiallyFilteredImageCount = admittedImages.Count(_precisionFallback.PartialImages.Contains),
            TextureBudgetImageCount = generated - admittedImages.Count,
            ExtraTextureBytes = extraTextureBytes, ExtraStagingBytes = extraStagingBytes,
            IsTextureAdmissionComplete = true,
            RequestedAuthoredAnisotropy = requestedAnisotropy ?? new Dictionary<int, int?>(),
            EffectiveMaximumAnisotropy = effectiveAnisotropy ?? new Dictionary<int, int>(),
            PointMagnificationFallbackSamplerCount = pointGatherFallbackSamplers,
            CustomShaderPointFallbackSamplerCount = customPointFallbackSamplers
        });
    }

    /// <summary>Prepares a scene's images as their samplers declare them; <see cref="NativeSceneDisplayFiltering.Declared" />.</summary>
    /// <param name="pose">An already validated scene/instance domain; sampling an animation is not required.</param>
    /// <param name="maximumEncodedImageBytes">Positive aggregate encoded PNG limit per image.</param>
    /// <param name="maximumPixelBytes">Nonnegative total retained upload-pixel payload limit across referenced images.</param>
    /// <param name="cancellationToken">Cancellation observed during enumeration and after each native decode operation.</param>
    /// <returns>A complete private image set; no partial result escapes on failure.</returns>
    /// <remarks>See the overload taking a display filtering policy for every admission rule and exception.</remarks>
    internal static Task<SceneTexturePixels> PrepareAsync(ScenePoseWorkspace pose,
        int maximumEncodedImageBytes, long maximumPixelBytes, CancellationToken cancellationToken)
    {
        return PrepareAsync(pose, maximumEncodedImageBytes, maximumPixelBytes, NativeSceneDisplayFiltering.Declared,
            cancellationToken);
    }

    /// <summary>Admits selected native materials and referenced PNG data before Windows reconstructs image pixels.</summary>
    /// <param name="pose">An already validated scene/instance domain; sampling an animation is not required.</param>
    /// <param name="maximumEncodedImageBytes">
    ///     Positive aggregate encoded PNG limit per image, including requested authored
    ///     lower levels.
    /// </param>
    /// <param name="maximumPixelBytes">Nonnegative total retained upload-pixel payload limit across referenced images.</param>
    /// <param name="displayFiltering">
    ///     The display filtering the images are prepared for. Display chains are charged after every declared image, so a
    ///     scene the declared policy admits is never refused for one.
    /// </param>
    /// <param name="cancellationToken">
    ///     Cancellation observed during enumeration and after each native decode operation
    ///     completes.
    /// </param>
    /// <returns>A complete private image set; no partial result escapes on failure.</returns>
    /// <exception cref="ArgumentNullException">The pose or the display filtering is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A budget is invalid.</exception>
    /// <exception cref="InvalidDataException">
    ///     An image exceeds a limit, fails bounded PNG admission, or native dimensions
    ///     disagree.
    /// </exception>
    /// <exception cref="NotSupportedException">A selected material or unknown critical chunk needs another native capability.</exception>
    /// <exception cref="OverflowException">A source dimension exceeds a checked managed buffer domain.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled.</exception>
    /// <remarks>
    ///     Encoded copies and retained pixels are bounded separately. High-precision conversion also
    ///     temporarily retains one integer decode buffer, at most eight bytes per pixel, beside the admitted
    ///     float32 output. Requested color/data variants both count toward retained storage. Windows codec working memory
    ///     and operation latency are external costs. Chunk checksums and a bounded zlib pass reject incomplete
    ///     default-image data; ancillary payload semantics remain outside that admission. Native operations are awaited
    ///     without canceling the
    ///     managed wait, keeping streams owned until Windows actually completes. Cancellation prevents
    ///     subsequent decoding and publication but does not interrupt the current native operation. Display chains are
    ///     generated on the thread pool. Hidden-color filling also retains an RGBA copy, two per-texel flags and
    ///     frontier/ring list capacities; coverage keeps unscaled alpha and tie flags. These transient working buffers
    ///     are separate from the retained-pixel payload limit, which is not a process-memory bound.
    /// </remarks>
    internal static Task<SceneTexturePixels> PrepareAsync(ScenePoseWorkspace pose,
        int maximumEncodedImageBytes, long maximumPixelBytes, NativeSceneDisplayFiltering displayFiltering,
        CancellationToken cancellationToken)
    {
        return PrepareAsync(pose, maximumEncodedImageBytes, maximumPixelBytes,
            displayFiltering, null, cancellationToken);
    }

    /// <summary>Admits application image/sampler uses through the same complete pixel and mip budgets.</summary>
    /// <param name="pose">Exact structurally validated selected scene.</param>
    /// <param name="maximumEncodedImageBytes">Existing per-image aggregate encoded bound.</param>
    /// <param name="maximumPixelBytes">Existing aggregate retained pixel bound.</param>
    /// <param name="displayFiltering">Must retain declared filtering when application uses are supplied.</param>
    /// <param name="applicationTextures">Optional immutable selected-primitive texture uses.</param>
    /// <param name="cancellationToken">Cancels admission, decoding and final publication.</param>
    /// <returns>One complete privately owned image set; no partial pixels escape.</returns>
    /// <exception cref="ArgumentException">Application texture uses belong to another source or unselected primitive.</exception>
    /// <exception cref="NotSupportedException">The declared profile requires unsupported filtering or material behavior.</exception>
    internal static async Task<SceneTexturePixels> PrepareAsync(ScenePoseWorkspace pose,
        int maximumEncodedImageBytes, long maximumPixelBytes, NativeSceneDisplayFiltering displayFiltering,
        NativeSceneTextureDeclarations? applicationTextures, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(displayFiltering);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedImageBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        NativeSceneMaterialAdmission.Validate(pose, cancellationToken);
        NativeSceneAnimationAdmission.Validate(pose.Document, cancellationToken);
        applicationTextures?.ValidateSelected(pose, displayFiltering, cancellationToken);
        var display = displayFiltering.FiltersDistance;
        var selected = new SortedDictionary<int, SceneTextureMipUsage>();
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex)
            {
                continue;
            }

            var material = pose.Document.Materials[materialIndex];
            AddImage(pose.Document, selected, material.Texture, SceneTextureMipUsage.Color, display);
            AddImage(pose.Document, selected, material.NormalTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.OcclusionTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.MetallicRoughnessTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.SpecularTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.EmissiveTexture, SceneTextureMipUsage.Color, display);
            AddImage(pose.Document, selected, material.SpecularColorTexture, SceneTextureMipUsage.Color, display);
            AddImage(pose.Document, selected, material.TransmissionTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.ClearcoatTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.ClearcoatRoughnessTexture, SceneTextureMipUsage.Data, display);
            AddImage(pose.Document, selected, material.ClearcoatNormalTexture, SceneTextureMipUsage.Data, display);
        }

        applicationTextures?.AddImageUses(selected, cancellationToken);

        var images = new Dictionary<int, SceneTextureLevel>();
        var chains = new Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>>();
        long pixelBytes = 0;
        foreach (var (imageIndex, mipUsage) in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = pose.Document.Images[imageIndex];
            if (image.ByteLength > maximumEncodedImageBytes)
            {
                throw new InvalidDataException($"Scene image {imageIndex} exceeds the encoded-image limit.");
            }

            var encoded = image.CopyContent();
            var (expectedWidth, expectedHeight, bytes) =
                ScenePngAdmission.Validate(encoded, maximumPixelBytes - pixelBytes, cancellationToken);
            IReadOnlyList<SceneEncodedMipLevel>? authored = null;
            if ((mipUsage & (SceneTextureMipUsage.Color | SceneTextureMipUsage.Data)) != 0 && image.MipLevels.Count > 0)
            {
                authored = SceneAuthoredMipAdmission.Prepare(image, expectedWidth, expectedHeight,
                    maximumEncodedImageBytes, maximumPixelBytes - pixelBytes - bytes, cancellationToken);
            }

            var precise = encoded[24] == 16 || authored?.Any(static mip => mip.Encoded[24] == 16) == true;
            if (precise && checked((long)expectedWidth * expectedHeight * 16) > Array.MaxLength)
            {
                throw new InvalidDataException(
                    $"Scene image {imageIndex} exceeds the managed float-pixel buffer limit.");
            }

            var color = (mipUsage & SceneTextureMipUsage.ColorImage) != 0;
            var data = (mipUsage & SceneTextureMipUsage.DataImage) != 0;
            var colorMips = (mipUsage & SceneTextureMipUsage.Color) != 0;
            var dataMips = (mipUsage & SceneTextureMipUsage.Data) != 0;
            var extraBytes =
                RgbaMipChain.GetAdditionalByteCount(checked((int)expectedWidth), checked((int)expectedHeight));
            var variants = (colorMips ? 1 : 0) + (dataMips ? 1 : 0);
            var retainedBytes = precise
                ? checked((long)expectedWidth * expectedHeight * 16 * ((color ? 1 : 0) + (data ? 1 : 0)) +
                          (authored is not null
                              ? authored.Sum(static mip => (long)mip.Width * mip.Height * 16) * variants
                              : extraBytes * 4 * variants))
                : checked(bytes + (authored is not null
                    ? authored.Sum(static mip => mip.PixelBytes)
                    : extraBytes * variants));
            if (retainedBytes > maximumPixelBytes - pixelBytes)
            {
                throw new InvalidDataException(
                    $"Scene image {imageIndex} and its required mip chains exceed the decoded-pixel limit.");
            }

            var decoded =
                await DecodeAsync(encoded, expectedWidth, expectedHeight, bytes, imageIndex, cancellationToken)
                    .ConfigureAwait(false);
            if (precise)
            {
                var prepared = await PrepareLinearAsync(decoded, encoded[24] == 16, expectedWidth, expectedHeight,
                    authored, color, data, colorMips, dataMips, imageIndex, cancellationToken).ConfigureAwait(false);
                images.Add(imageIndex, (prepared.Color ?? prepared.Data!)[0]);
                if (prepared.Color is { } colorLevels)
                {
                    chains.Add((imageIndex, false), colorLevels);
                }

                if (prepared.Data is { } dataLevels)
                {
                    chains.Add((imageIndex, true), dataLevels);
                }
            }
            else
            {
                var ordinary = new DecodedImage(checked((int)expectedWidth), checked((int)expectedHeight), decoded);
                var baseLevel = new SceneTextureLevel(ordinary);
                images.Add(imageIndex, baseLevel);
                if (authored is not null)
                {
                    var levels = new SceneTextureLevel[authored.Count + 1];
                    levels[0] = baseLevel;
                    for (var index = 0; index < authored.Count; index++)
                    {
                        var mip = authored[index];
                        var raw = await DecodeAsync(mip.Encoded, mip.Width, mip.Height,
                            mip.PixelBytes, imageIndex, cancellationToken).ConfigureAwait(false);
                        levels[index + 1] =
                            new SceneTextureLevel(new DecodedImage(checked((int)mip.Width), checked((int)mip.Height),
                                raw));
                    }

                    // Eight-bit color/data views share the original authored bytes.
                    var ownedLevels = Array.AsReadOnly(levels);
                    if (colorMips)
                    {
                        chains.Add((imageIndex, false), ownedLevels);
                    }

                    if (dataMips)
                    {
                        chains.Add((imageIndex, true), ownedLevels);
                    }
                }
                else
                {
                    if (colorMips)
                    {
                        chains.Add((imageIndex, false), WrapOrdinaryLevels(baseLevel,
                            RgbaMipChain.Create(ordinary, true, extraBytes, cancellationToken)));
                    }

                    if (dataMips)
                    {
                        chains.Add((imageIndex, true), WrapOrdinaryLevels(baseLevel,
                            RgbaMipChain.Create(ordinary, false, extraBytes, cancellationToken)));
                    }
                }
            }

            pixelBytes = checked(pixelBytes + retainedBytes);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var remainingBytes = maximumPixelBytes - pixelBytes;
        var displayPreparation = display
            ? await Task.Run(() => DisplayPass.Prepare(pose, selected, images, chains, remainingBytes,
                displayFiltering, cancellationToken), cancellationToken).ConfigureAwait(false)
            : DisplayPreparation.Declared(displayFiltering, images.Count);
        pixelBytes = checked(pixelBytes + displayPreparation.Report.GeneratedPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTexturePixels(pose, images, pixelBytes, chains, displayPreparation, applicationTextures);
    }

    /// <summary>Builds only requested linear interpretations after admitting their complete retained payload.</summary>
    /// <param name="basePixels">One native-decoded straight integer RGBA buffer shared by the conversions.</param>
    /// <param name="sixteenBit">Whether each base channel has two little-endian bytes.</param>
    /// <param name="width">The admitted base width.</param>
    /// <param name="height">The admitted base height.</param>
    /// <param name="authored">Bounded lower PNG copies, or null for generated filtering levels.</param>
    /// <param name="color">Whether any selected material uses an sRGB color interpretation.</param>
    /// <param name="data">Whether any selected material uses linear data channels.</param>
    /// <param name="colorMips">Whether selected color samplers need lower levels.</param>
    /// <param name="dataMips">Whether selected data samplers need lower levels.</param>
    /// <param name="imageIndex">Original identity used by native decode diagnostics.</param>
    /// <param name="token">Cancels between native operations and during conversion/filtering.</param>
    /// <returns>Independent float color/data chains; absent interpretations allocate no pixels.</returns>
    private static async Task<(IReadOnlyList<SceneTextureLevel>? Color, IReadOnlyList<SceneTextureLevel>? Data)>
        PrepareLinearAsync(byte[] basePixels, bool sixteenBit, uint width, uint height,
            IReadOnlyList<SceneEncodedMipLevel>? authored, bool color, bool data, bool colorMips, bool dataMips,
            int imageIndex, CancellationToken token)
    {
        var colorBase = color ? ConvertLinear(basePixels, sixteenBit, width, height, true, token) : null;
        var dataBase = data ? ConvertLinear(basePixels, sixteenBit, width, height, false, token) : null;
        if (authored is null)
        {
            return (colorBase is null ? null : LinearLevels(colorBase, colorMips, token),
                dataBase is null ? null : LinearLevels(dataBase, dataMips, token));
        }

        var colorLevels = colorBase is null ? null : new List<SceneTextureLevel> { new(colorBase) };
        var dataLevels = dataBase is null ? null : new List<SceneTextureLevel> { new(dataBase) };
        foreach (var mip in authored)
        {
            var raw = await DecodeAsync(mip.Encoded, mip.Width, mip.Height, mip.PixelBytes, imageIndex, token)
                .ConfigureAwait(false);
            if (colorMips)
            {
                colorLevels!.Add(new SceneTextureLevel(ConvertLinear(raw, mip.Encoded[24] == 16, mip.Width, mip.Height,
                    true, token)));
            }

            if (dataMips)
            {
                dataLevels!.Add(new SceneTextureLevel(ConvertLinear(raw, mip.Encoded[24] == 16, mip.Width, mip.Height,
                    false, token)));
            }
        }

        return (colorLevels?.AsReadOnly(), dataLevels?.AsReadOnly());
    }

    /// <summary>Converts an admitted integer level without losing low source bits to an RGBA8 intermediate.</summary>
    /// <param name="pixels">Exact little-endian RGBA16 or RGBA8 bytes from Windows.</param>
    /// <param name="sixteenBit">Whether the native decoder returned sixteen-bit channels.</param>
    /// <param name="width">The checked width.</param>
    /// <param name="height">The checked height.</param>
    /// <param name="srgb">Whether RGB requires the sRGB transfer function; alpha stays linear.</param>
    /// <param name="token">Cancels bounded conversion work.</param>
    /// <returns>A privately owned linear float32 level in little-endian channel order.</returns>
    private static LinearRgbaImage ConvertLinear(byte[] pixels, bool sixteenBit, uint width, uint height,
        bool srgb, CancellationToken token)
    {
        return sixteenBit
            ? LinearRgbaMipChain.FromRgba16(checked((int)width), checked((int)height), pixels, srgb,
                checked((long)width * height * 16), token)
            : LinearRgbaMipChain.FromRgba8(checked((int)width), checked((int)height), pixels, srgb,
                checked((long)width * height * 16), token);
    }

    /// <summary>Wraps a requested float chain without copying its already owned pixel arrays.</summary>
    /// <param name="source">The already interpreted level zero.</param>
    /// <param name="mips">Whether the selected role requires generated lower levels.</param>
    /// <param name="token">Cancels filtering before a complete chain is published.</param>
    /// <returns>One level or the complete area-filtered chain under its previously admitted budget.</returns>
    private static ReadOnlyCollection<SceneTextureLevel> LinearLevels(LinearRgbaImage source, bool mips,
        CancellationToken token)
    {
        var levels = mips
            ? LinearRgbaMipChain.Create(source,
                LinearRgbaMipChain.GetAdditionalByteCount(source.Width, source.Height), token)
            : [source];
        return Array.AsReadOnly(levels.Select(static level => new SceneTextureLevel(level)).ToArray());
    }

    /// <summary>Retains RGBA8 level-zero identity so color/data resources can share it when their chains allow.</summary>
    /// <param name="source">The already owned original wrapper.</param>
    /// <param name="levels">The existing RGBA8 filtering result, including the same source pixels.</param>
    /// <returns>Borrowed pixel wrappers with the exact original base object.</returns>
    private static ReadOnlyCollection<SceneTextureLevel> WrapOrdinaryLevels(SceneTextureLevel source,
        IReadOnlyList<DecodedImage> levels)
    {
        var result = new SceneTextureLevel[levels.Count];
        result[0] = source;
        for (var index = 1; index < result.Length; index++)
        {
            result[index] = new SceneTextureLevel(levels[index]);
        }

        return Array.AsReadOnly(result);
    }

    /// <summary>
    ///     Awaits one native decode while its copied PNG and stream remain owned, then verifies the exact admitted
    ///     dimensions.
    /// </summary>
    /// <param name="encoded">A completely admitted private PNG copy.</param>
    /// <param name="expectedWidth">Width admitted before native decoding.</param>
    /// <param name="expectedHeight">Height admitted before native decoding.</param>
    /// <param name="bytes">Exact checked RGBA8 or RGBA16 decode allocation size.</param>
    /// <param name="imageIndex">Original document identity for diagnostics.</param>
    /// <param name="cancellationToken">Cancellation prevents publication but does not abandon an in-flight native decode.</param>
    /// <returns>Independently owned straight integer RGBA pixels with no color management or orientation changes.</returns>
    /// <exception cref="InvalidDataException">Windows reports dimensions or a pixel length different from admission.</exception>
    private static async Task<byte[]> DecodeAsync(byte[] encoded, uint expectedWidth, uint expectedHeight,
        long bytes, int imageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // WinRT rejects Gray16 requests, while its Gray16-to-Rgba16 conversion merges adjacent
        // source words. The existing portable codec supplies exact grayscale samples on a worker;
        // all other admitted layouts keep Windows decoding. No source lease is abandoned.
        if (encoded[24] == 16 && encoded[25] == 0)
        {
            return await Task.Run(() => SceneGray16Pixels.Expand(
                PngGray16Decoder.Decode(encoded, checked((int)expectedWidth), checked((int)expectedHeight),
                    cancellationToken),
                encoded, cancellationToken), cancellationToken).ConfigureAwait(false);
        }

        using var stream = new MemoryStream(encoded, false);
        using var nativeStream = stream.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, nativeStream)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (decoder.PixelWidth != expectedWidth || decoder.PixelHeight != expectedHeight)
        {
            throw new InvalidDataException($"Scene image {imageIndex} disagrees with its admitted PNG header.");
        }

        var format = encoded[24] == 16 ? BitmapPixelFormat.Rgba16 : BitmapPixelFormat.Rgba8;
        var pixels = await decoder.GetPixelDataAsync(format, BitmapAlphaMode.Straight,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var rgba = pixels.DetachPixelData();
        if (rgba.LongLength != bytes)
        {
            throw new InvalidDataException($"Scene image {imageIndex} has unexpected decoded dimensions.");
        }

        return rgba;
    }

    /// <summary>Retains a selected image and accumulates only explicitly requested mip interpretations.</summary>
    /// <param name="document">Validated source sampler domain.</param>
    /// <param name="selected">Original image identities and their color/data mip requirements.</param>
    /// <param name="binding">The optional source map.</param>
    /// <param name="role">Its filtering interpretation, independent of equal image or sampler values.</param>
    /// <param name="display">Whether a distance-filtering display policy marks the image for a display chain.</param>
    private static void AddImage(ModelDocument document, SortedDictionary<int, SceneTextureMipUsage> selected,
        SceneTextureBinding? binding, SceneTextureMipUsage role, bool display)
    {
        if (binding is not { } source)
        {
            return;
        }

        selected.TryGetValue(source.ImageIndex, out var previous);
        selected[source.ImageIndex] = previous |
                                      (role == SceneTextureMipUsage.Color
                                          ? SceneTextureMipUsage.ColorImage
                                          : SceneTextureMipUsage.DataImage) |
                                      (document.Samplers[source.SamplerIndex].UsesMipmaps
                                          ? role
                                          : SceneTextureMipUsage.None) |
                                      (display ? SceneTextureMipUsage.Display : SceneTextureMipUsage.None);
    }

    /// <summary>The display chains and the report that preparation hands the image set.</summary>
    /// <param name="Chains">Each filtered image's color and data levels, kept apart from the declared chains.</param>
    /// <param name="Report">What the display pass did.</param>
    /// <param name="Fallback">Existing sampler identities whose high-precision use requires declared sampling.</param>
    private sealed record DisplayPreparation(
        Dictionary<int, (IReadOnlyList<SceneTextureLevel> Color, IReadOnlyList<SceneTextureLevel> Data)> Chains,
        NativeSceneDisplayFilteringReport Report,
        SceneDisplaySampler.PrecisionFallback Fallback)
    {
        /// <summary>Creates the empty preparation of the declared policy.</summary>
        /// <param name="filtering">The declared policy.</param>
        /// <param name="imageCount">The prepared images.</param>
        /// <returns>No display chain and a report of the policy and image count.</returns>
        internal static DisplayPreparation Declared(NativeSceneDisplayFiltering filtering, int imageCount)
        {
            return new DisplayPreparation([], new NativeSceneDisplayFilteringReport(filtering, imageCount),
                SceneDisplaySampler.PrecisionFallback.None);
        }
    }

    /// <summary>One image that needs a display chain for at least one of its roles.</summary>
    private sealed class DisplayCandidate
    {
        /// <summary>Gets the original image index.</summary>
        internal required int ImageIndex { get; init; }

        /// <summary>Gets the decoded base level.</summary>
        internal required SceneTextureLevel Base { get; init; }

        /// <summary>Gets whether a drawn material binds the image as sRGB color.</summary>
        internal bool Color { get; init; }

        /// <summary>Gets whether a drawn material binds the image as linear data.</summary>
        internal bool Data { get; init; }

        /// <summary>Gets whether the color role needs a display chain.</summary>
        internal bool NeedsColor { get; init; }

        /// <summary>Gets whether the data role needs a display chain.</summary>
        internal bool NeedsData { get; init; }

        /// <summary>Gets the color role's partial declared chain to complete, or null to generate one from the base.</summary>
        internal IReadOnlyList<SceneTextureLevel>? ColorPartial { get; init; }

        /// <summary>Gets the data role's partial declared chain to complete, or null to generate one from the base.</summary>
        internal IReadOnlyList<SceneTextureLevel>? DataPartial { get; init; }

        /// <summary>Gets or sets how the image's uses show alpha.</summary>
        internal DisplayUse Use { get; set; }

        /// <summary>Gets or sets the inferred addressed window, or null for the whole image.</summary>
        internal SceneTexelWindows.Window? Window { get; set; }

        /// <summary>Gets or sets the conservative retained bytes its chains need, charged before generation.</summary>
        internal long Bytes { get; set; }
    }

    /// <summary>The chains generated for one image.</summary>
    /// <param name="Color">The color role's display chain, or null when it needed none.</param>
    /// <param name="Data">The data role's display chain, or null when it needed none.</param>
    /// <param name="Bytes">The pixel bytes newly retained, rewritten base levels included.</param>
    /// <param name="Completed">Whether a partial authored chain was completed.</param>
    private readonly record struct GeneratedChains(
        IReadOnlyList<SceneTextureLevel>? Color,
        IReadOnlyList<SceneTextureLevel>? Data,
        long Bytes,
        bool Completed);

    /// <summary>The distance-filtering display pass over the already decoded images; runs on the thread pool.</summary>
    private static class DisplayPass
    {
        /// <summary>Builds every admitted display chain and the preparation's report.</summary>
        /// <param name="pose">The prepared pose: its document and drawn instances.</param>
        /// <param name="selected">Each selected image's uses.</param>
        /// <param name="images">The decoded base levels.</param>
        /// <param name="chains">The declared chains.</param>
        /// <param name="remainingBytes">The retained-pixel budget left after every declared image.</param>
        /// <param name="filtering">The distance-filtering policy.</param>
        /// <param name="cancellationToken">Checked per image and within every generation.</param>
        /// <returns>The display chains and the report.</returns>
        internal static DisplayPreparation Prepare(ScenePoseWorkspace pose,
            SortedDictionary<int, SceneTextureMipUsage> selected, Dictionary<int, SceneTextureLevel> images,
            Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> chains, long remainingBytes,
            NativeSceneDisplayFiltering filtering, CancellationToken cancellationToken)
        {
            var started = Stopwatch.GetTimestamp();
            var census = new Census();
            var materialIndices = pose.Instances.Select(instance =>
                    pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex)
                .OfType<int>();
            var floatImages = images.Where(static pair => pair.Value.IsLinearFloat)
                .Select(static pair => pair.Key).ToHashSet();
            var fallback = SceneDisplaySampler.FindPrecisionFallback(pose.Document, materialIndices, floatImages,
                cancellationToken);
            var candidates = Collect(selected, images, chains, census, fallback, cancellationToken);
            Describe(pose, candidates, cancellationToken);
            var display =
                new Dictionary<int, (IReadOnlyList<SceneTextureLevel> Color, IReadOnlyList<SceneTextureLevel> Data)>();
            // Cheapest first, so the retained-pixel budget covers as many images as it can; ties by image index.
            foreach (var candidate in candidates.OrderBy(static candidate => candidate.Bytes)
                         .ThenBy(static candidate => candidate.ImageIndex))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (candidate.Bytes > remainingBytes)
                {
                    census.PixelBudget++;
                    continue;
                }

                var generated = Generate(candidate, cancellationToken);
                remainingBytes -= generated.Bytes;
                census.Record(candidate, generated);
                display.Add(candidate.ImageIndex, Roles(candidate, generated, images, chains));
            }

            var report = census.Report(filtering, images.Count) with
            {
                PreparationMilliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                FilteredImageCount = display.Keys.Count(index => !fallback.Images.Contains(index)),
                PartiallyFilteredImageCount = display.Keys.Count(fallback.PartialImages.Contains),
                SamplerFallbackImageCount = fallback.Images.Count,
                SamplerFallbackBindingCount = fallback.BindingCount,
                DeclaredSamplerCount = fallback.Samplers.Count
            };
            return new DisplayPreparation(display, report, fallback);
        }

        /// <summary>Lists the images whose bound roles lack a complete chain, counting the others.</summary>
        /// <param name="selected">Each selected image's uses.</param>
        /// <param name="images">The decoded base levels.</param>
        /// <param name="chains">The declared chains.</param>
        /// <param name="census">Receives the declared-chain and float counts.</param>
        /// <param name="fallback">The sampler-sharing fallback facts.</param>
        /// <param name="cancellationToken">Checked per image.</param>
        /// <returns>The candidates in image order.</returns>
        private static List<DisplayCandidate> Collect(SortedDictionary<int, SceneTextureMipUsage> selected,
            Dictionary<int, SceneTextureLevel> images,
            Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> chains, Census census,
            SceneDisplaySampler.PrecisionFallback fallback, CancellationToken cancellationToken)
        {
            var candidates = new List<DisplayCandidate>();
            foreach (var (imageIndex, usage) in selected)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((usage & SceneTextureMipUsage.Display) == 0)
                {
                    continue;
                }

                var level = images[imageIndex];
                if (level.IsLinearFloat)
                {
                    census.Float++;
                    continue;
                }

                // A wholly blocked image never receives a rewritten base or optional chain.
                if (fallback.Images.Contains(imageIndex) && !fallback.PartialImages.Contains(imageIndex))
                {
                    continue;
                }

                var full = FullLevelCount(level.Width, level.Height);
                var color = (usage & SceneTextureMipUsage.ColorImage) != 0;
                var data = (usage & SceneTextureMipUsage.DataImage) != 0;
                var colorDeclared = color ? Declared(chains, imageIndex, false) : null;
                var dataDeclared = data ? Declared(chains, imageIndex, true) : null;
                var needsColor = color && (colorDeclared?.Count ?? 1) < full;
                var needsData = data && (dataDeclared?.Count ?? 1) < full;
                if (!needsColor && !needsData)
                {
                    census.DeclaredChains++;
                    continue;
                }

                candidates.Add(new DisplayCandidate
                {
                    ImageIndex = imageIndex, Base = level, Color = color, Data = data, NeedsColor = needsColor,
                    NeedsData = needsData, ColorPartial = colorDeclared, DataPartial = dataDeclared
                });
            }

            return candidates;
        }

        /// <summary>Infers each candidate's window and alpha class and charges its conservative bytes.</summary>
        /// <param name="pose">The prepared pose.</param>
        /// <param name="candidates">The candidates; updated.</param>
        /// <param name="cancellationToken">Checked by the inference.</param>
        private static void Describe(ScenePoseWorkspace pose, List<DisplayCandidate> candidates,
            CancellationToken cancellationToken)
        {
            if (candidates.Count == 0)
            {
                return;
            }

            var drawn = pose.Instances.Select(static instance => (instance.MeshIndex, instance.PrimitiveIndex))
                .ToArray();
            var sizes = candidates.ToDictionary(static candidate => candidate.ImageIndex,
                static candidate => (candidate.Base.Width, candidate.Base.Height));
            var windows = SceneTexelWindows.Infer(pose.Document, drawn, sizes, cancellationToken);
            var uses = SceneDisplaySampler.ClassifyColor(pose.Document, drawn,
                candidates.Where(static candidate => candidate.NeedsColor)
                    .Select(static candidate => candidate.ImageIndex).ToHashSet(), cancellationToken);
            foreach (var candidate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var fillsBase = (candidate.NeedsColor && candidate.ColorPartial is null) ||
                                (candidate.NeedsData && candidate.DataPartial is null);
                candidate.Window = fillsBase && windows.TryGetValue(candidate.ImageIndex, out var window)
                    ? window
                    : null;
                candidate.Use = uses.GetValueOrDefault(candidate.ImageIndex);
                candidate.Bytes = Estimate(candidate);
            }
        }

        /// <summary>Charges the retained bytes a candidate's chains need, never less than generation retains.</summary>
        /// <param name="candidate">The described candidate.</param>
        /// <returns>The bytes: generated levels, plus each base level a window or a hidden-color fill may rewrite.</returns>
        private static long Estimate(DisplayCandidate candidate)
        {
            var level = candidate.Base;
            var levelBytes = (long)level.Width * level.Height * 4;
            var extra = RgbaDisplayMipChain.GetAdditionalByteCount(level.Width, level.Height);
            long bytes = 0;
            if (candidate.NeedsColor)
            {
                var rewritten = candidate.Window is not null || candidate.Use.Alpha != DisplayAlpha.Plain;
                if (candidate.ColorPartial is { } partial)
                {
                    bytes += Tail(partial);
                }
                else
                {
                    bytes += extra;
                    if (rewritten)
                    {
                        bytes += levelBytes;
                    }
                }
            }

            if (candidate.NeedsData)
            {
                // A plain color chain and the data chain share one window-filled base level.
                var shared = candidate.NeedsColor && candidate.ColorPartial is null &&
                             candidate.Use.Alpha == DisplayAlpha.Plain;
                if (candidate.DataPartial is { } partial)
                {
                    bytes += Tail(partial);
                }
                else
                {
                    bytes += extra;
                    if (candidate.Window is not null && !shared)
                    {
                        bytes += levelBytes;
                    }
                }
            }

            return bytes;
        }

        /// <summary>Generates a candidate's chains: windowed and, for a blended or tested image, hidden colors filled.</summary>
        /// <param name="candidate">The admitted candidate.</param>
        /// <param name="cancellationToken">Checked within every fill and chain.</param>
        /// <returns>The chains and their newly retained bytes.</returns>
        private static GeneratedChains Generate(DisplayCandidate candidate, CancellationToken cancellationToken)
        {
            var level = candidate.Base;
            var baseImage = new DecodedImage(level.Width, level.Height, level.Pixels);
            var wrapper = new LevelWrapper(level, baseImage);
            var windowed = ((candidate.NeedsColor && candidate.ColorPartial is null) ||
                            (candidate.NeedsData && candidate.DataPartial is null)) && candidate.Window is { } window
                ? RgbaDisplayMipChain.FillOutsideWindow(baseImage, window.Left, window.Top, window.Right,
                    window.Bottom, cancellationToken)
                : baseImage;
            IReadOnlyList<SceneTextureLevel>? color = null;
            IReadOnlyList<SceneTextureLevel>? data = null;
            if (candidate.NeedsColor)
            {
                if (candidate.ColorPartial is { } partial)
                {
                    color = Complete(partial, true, candidate.Use, baseImage, wrapper, cancellationToken);
                }
                else
                {
                    var colorBase = ColorBase(windowed, candidate.Use, cancellationToken);
                    var coverage = candidate.Use.Alpha == DisplayAlpha.Coverage
                        ? (RgbaDisplayMipChain.CountTexelsAtOrAboveAlpha(baseImage, candidate.Use.ShownAlpha,
                            cancellationToken), (long)baseImage.Width * baseImage.Height)
                        : ((long, long)?)null;
                    color = wrapper.Wrap(Chain(colorBase, true, candidate.Use, coverage, cancellationToken));
                }
            }

            if (candidate.NeedsData)
            {
                // Data channels show every texel as stored: plain, with only the window applied.
                data = candidate.DataPartial is { } partial
                    ? Complete(partial, false, default, baseImage, wrapper, cancellationToken)
                    : wrapper.Wrap(Chain(windowed, false, default, null, cancellationToken));
            }

            var completed = (candidate.NeedsColor && candidate.ColorPartial is not null) ||
                            (candidate.NeedsData && candidate.DataPartial is not null);
            return new GeneratedChains(color, data, wrapper.Bytes, completed);
        }

        /// <summary>Fills the colors a blended or tested image does not show; a plain image's base is unchanged.</summary>
        /// <param name="windowed">The window-filled base level.</param>
        /// <param name="use">The image's use.</param>
        /// <param name="cancellationToken">Checked within the fill.</param>
        /// <returns>The base level the color chain filters.</returns>
        private static DecodedImage ColorBase(DecodedImage windowed, DisplayUse use,
            CancellationToken cancellationToken)
        {
            return use.Alpha == DisplayAlpha.Plain
                ? windowed
                : RgbaDisplayMipChain.FillHiddenColor(windowed, use.HiddenAlpha, true, cancellationToken);
        }

        /// <summary>Completes a partial authored chain from its last level; the authored levels stay exact.</summary>
        /// <param name="partial">The declared levels, base first.</param>
        /// <param name="srgb">Whether the role is sRGB color.</param>
        /// <param name="use">The image's use; a coverage chain keeps the base level's passing fraction.</param>
        /// <param name="baseImage">The decoded base level.</param>
        /// <param name="wrapper">Wraps and counts the generated levels.</param>
        /// <param name="cancellationToken">Checked within the chain.</param>
        /// <returns>The authored levels followed by the generated tail.</returns>
        private static ReadOnlyCollection<SceneTextureLevel> Complete(IReadOnlyList<SceneTextureLevel> partial,
            bool srgb, DisplayUse use, DecodedImage baseImage, LevelWrapper wrapper,
            CancellationToken cancellationToken)
        {
            var last = partial[^1];
            var lastImage = new DecodedImage(last.Width, last.Height, last.Pixels);
            (long Passing, long Texels)? target = use.Alpha == DisplayAlpha.Coverage
                ? (RgbaDisplayMipChain.CountTexelsAtOrAboveAlpha(baseImage, use.ShownAlpha, cancellationToken),
                    (long)baseImage.Width * baseImage.Height)
                : null;
            var tail = Chain(lastImage, srgb, use, target, cancellationToken);
            var levels = new List<SceneTextureLevel>(partial);
            for (var index = 1; index < tail.Count; index++)
            {
                levels.Add(wrapper.Level(tail[index]));
            }

            return levels.AsReadOnly();
        }

        /// <summary>Builds one chain for an image's use.</summary>
        /// <param name="source">The level the chain starts from.</param>
        /// <param name="srgb">Whether the role is sRGB color.</param>
        /// <param name="use">The image's use.</param>
        /// <param name="target">An explicit coverage target, or null to keep the source's own passing fraction.</param>
        /// <param name="cancellationToken">Checked within the chain.</param>
        /// <returns>The chain, the source first.</returns>
        private static IReadOnlyList<DecodedImage> Chain(DecodedImage source, bool srgb, DisplayUse use,
            (long Passing, long Texels)? target, CancellationToken cancellationToken)
        {
            var extra = RgbaDisplayMipChain.GetAdditionalByteCount(source.Width, source.Height);
            return use.Alpha switch
            {
                DisplayAlpha.Weighted => RgbaDisplayMipChain.CreateAlphaWeighted(source, srgb, extra,
                    cancellationToken),
                DisplayAlpha.Coverage when target is { } explicitTarget => RgbaDisplayMipChain.CreateCoverage(source,
                    srgb, use.ShownAlpha, explicitTarget.Passing, explicitTarget.Texels, extra, cancellationToken),
                DisplayAlpha.Coverage => RgbaDisplayMipChain.CreateCoverage(source, srgb, use.ShownAlpha, extra,
                    cancellationToken),
                _ => RgbaDisplayMipChain.CreatePlain(source, srgb, extra, cancellationToken)
            };
        }

        /// <summary>Pairs an image's display chains with its other role, which repeats them when that role is unused.</summary>
        /// <param name="candidate">The candidate.</param>
        /// <param name="generated">Its generated chains.</param>
        /// <param name="images">The decoded base levels.</param>
        /// <param name="chains">The declared chains.</param>
        /// <returns>The color and data levels of the image's display plan.</returns>
        private static (IReadOnlyList<SceneTextureLevel> Color, IReadOnlyList<SceneTextureLevel> Data) Roles(
            DisplayCandidate candidate, GeneratedChains generated, Dictionary<int, SceneTextureLevel> images,
            Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> chains)
        {
            var color = generated.Color ??
                        (candidate.Color ? DeclaredOrBase(chains, images, candidate.ImageIndex, false) : null);
            var data = generated.Data ??
                       (candidate.Data ? DeclaredOrBase(chains, images, candidate.ImageIndex, true) : null);
            color ??= data;
            data ??= color;
            return (color!, data!);
        }

        /// <summary>Gets a role's declared chain, or null when it has none.</summary>
        /// <param name="chains">The declared chains.</param>
        /// <param name="imageIndex">The image.</param>
        /// <param name="linear">Whether the role is linear data.</param>
        /// <returns>The chain, or null.</returns>
        private static IReadOnlyList<SceneTextureLevel>? Declared(
            Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> chains, int imageIndex,
            bool linear)
        {
            return chains.TryGetValue((imageIndex, linear), out var levels) ? levels : null;
        }

        /// <summary>Gets a role's declared chain, or its base level alone.</summary>
        /// <param name="chains">The declared chains.</param>
        /// <param name="images">The decoded base levels.</param>
        /// <param name="imageIndex">The image.</param>
        /// <param name="linear">Whether the role is linear data.</param>
        /// <returns>The levels.</returns>
        private static IReadOnlyList<SceneTextureLevel> DeclaredOrBase(
            Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> chains,
            Dictionary<int, SceneTextureLevel> images, int imageIndex, bool linear)
        {
            return Declared(chains, imageIndex, linear) ?? [images[imageIndex]];
        }

        /// <summary>Gets the bytes a chain completed from a level adds.</summary>
        /// <param name="partial">The partial chain.</param>
        /// <returns>The bytes below its last level.</returns>
        private static long Tail(IReadOnlyList<SceneTextureLevel> partial)
        {
            return RgbaDisplayMipChain.GetAdditionalByteCount(partial[^1].Width, partial[^1].Height);
        }

        /// <summary>Counts a complete floor-halved chain's levels, the base included.</summary>
        /// <param name="width">The base width.</param>
        /// <param name="height">The base height.</param>
        /// <returns>The level count.</returns>
        private static int FullLevelCount(int width, int height)
        {
            var count = 1;
            while (width > 1 || height > 1)
            {
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
                count++;
            }

            return count;
        }

        /// <summary>Wraps generated levels once each, reusing the decoded base level, and counts the bytes retained.</summary>
        /// <param name="baseLevel">The decoded base level's wrapper.</param>
        /// <param name="baseImage">The decoded base level.</param>
        private sealed class LevelWrapper(SceneTextureLevel baseLevel, DecodedImage baseImage)
        {
            private readonly Dictionary<DecodedImage, SceneTextureLevel> _levels =
                new(ReferenceEqualityComparer.Instance);

            /// <summary>Gets the pixel bytes of every level wrapped other than the decoded base.</summary>
            internal long Bytes { get; private set; }

            /// <summary>Wraps a chain.</summary>
            /// <param name="levels">The chain.</param>
            /// <returns>Its wrappers, sharing any level wrapped before.</returns>
            internal ReadOnlyCollection<SceneTextureLevel> Wrap(IReadOnlyList<DecodedImage> levels)
            {
                var wrapped = new SceneTextureLevel[levels.Count];
                for (var index = 0; index < wrapped.Length; index++)
                {
                    wrapped[index] = Level(levels[index]);
                }

                return Array.AsReadOnly(wrapped);
            }

            /// <summary>Wraps one level once.</summary>
            /// <param name="image">The level.</param>
            /// <returns>The decoded base's own wrapper, an earlier wrapper of the same level, or a new one.</returns>
            internal SceneTextureLevel Level(DecodedImage image)
            {
                if (ReferenceEquals(image, baseImage))
                {
                    return baseLevel;
                }

                if (_levels.TryGetValue(image, out var known))
                {
                    return known;
                }

                var level = new SceneTextureLevel(image);
                _levels.Add(image, level);
                Bytes = checked(Bytes + image.Pixels.Length);
                return level;
            }
        }

        /// <summary>The display pass's counts.</summary>
        private sealed class Census
        {
            private int _alphaWeighted;
            private long _bytes;
            private int _completed;
            private int _coverage;
            private int _generated;
            private int _mixed;
            private int _multipleCutoffs;
            private int _plain;
            private int _windowed;

            /// <summary>Gets or sets the images drawn through a complete declared chain.</summary>
            internal int DeclaredChains { get; set; }

            /// <summary>Gets or sets the sixteen-bit images.</summary>
            internal int Float { get; set; }

            /// <summary>Gets or sets the images the retained-pixel budget left without a chain.</summary>
            internal int PixelBudget { get; set; }

            /// <summary>Counts one generated image.</summary>
            /// <param name="candidate">The candidate.</param>
            /// <param name="generated">Its chains.</param>
            internal void Record(DisplayCandidate candidate, GeneratedChains generated)
            {
                _generated++;
                _bytes = checked(_bytes + generated.Bytes);
                if (generated.Completed)
                {
                    _completed++;
                }

                var alpha = candidate.NeedsColor ? candidate.Use.Alpha : DisplayAlpha.Plain;
                switch (alpha)
                {
                    case DisplayAlpha.Weighted:
                        _alphaWeighted++;
                        break;
                    case DisplayAlpha.Coverage:
                        _coverage++;
                        break;
                    default:
                        _plain++;
                        break;
                }

                _windowed += candidate.Window is null ? 0 : 1;
                _mixed += candidate.Use.Mixed ? 1 : 0;
                _multipleCutoffs += candidate.Use.MultipleCutoffs ? 1 : 0;
            }

            /// <summary>Reports the counts.</summary>
            /// <param name="filtering">The policy.</param>
            /// <param name="imageCount">The prepared images.</param>
            /// <returns>The preparation's report, before texture admission.</returns>
            internal NativeSceneDisplayFilteringReport Report(NativeSceneDisplayFiltering filtering, int imageCount)
            {
                return new NativeSceneDisplayFilteringReport(filtering, imageCount)
                {
                    DeclaredChainImageCount = DeclaredChains, FilteredImageCount = _generated,
                    CompletedChainImageCount = _completed, FloatImageCount = Float, PixelBudgetImageCount = PixelBudget,
                    PlainImageCount = _plain, AlphaWeightedImageCount = _alphaWeighted, CoverageImageCount = _coverage,
                    WindowedImageCount = _windowed, MixedUseImageCount = _mixed,
                    MultipleCutoffImageCount = _multipleCutoffs, GeneratedPixelBytes = _bytes
                };
            }
        }
    }
}
