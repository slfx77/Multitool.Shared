// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Coordinates one synchronous GLB lowering pass's image outputs, borrowed source references and private pixel
///     cache.
/// </summary>
/// <remarks>
///     The parent plan owns all input documents and source lifetimes. This workspace acquires no source owner and
///     is not a concurrent cache. Returned decoded images must not be retained by callers beyond ReleasePixels.
/// </remarks>
internal sealed class ModelGltfImageWorkspace
{
    private const int EncodedReservationMultiplier = 4;

    private readonly Dictionary<(int OriginalIndex, ModelGltfBlendPixelRecipe Recipe, float AlphaFactor),
        (int OutputImageIndex, double MaximumLinearError)> _blendImages;

    private readonly Dictionary<int, int> _brightnessAlphaImages;
    private readonly bool[] _derivedSources;
    private readonly List<ModelFidelityRow> _fidelity;
    private readonly long _maximumWorkingBytes;
    private readonly bool[] _needsPixels;

    private readonly Dictionary<(SceneTextureBinding Normal, SceneTextureBinding? Scalar,
        SceneTextureChannel Channel, SceneNormalGreen? Green, bool Wide), int> _normalImages;

    private readonly List<SceneImage> _outputImages;
    private readonly Dictionary<int, DecodedImage> _pixels;
    private readonly Dictionary<int, Rgba16Image> _pixels16;
    private readonly ModelGlbPlan _plan;
    private readonly Dictionary<(int ImageIndex, SceneTextureChannel Channel), int> _scalarAlphaImages;
    private long _encodedReservation;
    private long _pixelBytes;
    private int _preparedSourceImages;

    /// <summary>Retains the exact plan and accounts for every original image payload without decoding or copying pixels.</summary>
    /// <param name="plan">The source-bound GLB plan whose image recipes and draw map remain authoritative.</param>
    /// <param name="maximumWorkingBytes">The positive aggregate retained/prepared image budget.</param>
    /// <param name="cancellationToken">Cancels source-payload accounting before any preparation collections are created.</param>
    /// <exception cref="ArgumentOutOfRangeException">The byte budget is not positive.</exception>
    /// <exception cref="InvalidDataException">Already retained source-image payloads exceed the budget.</exception>
    internal ModelGltfImageWorkspace(ModelGlbPlan plan, long maximumWorkingBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(plan.Document, plan.Draw.Source))
        {
            throw new ArgumentException("The draw map must belong to the exact original document.", nameof(plan));
        }

        long retained = 0;
        foreach (var image in plan.Document.Images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            retained = checked(retained + ModelGltfImages.RetainedBytes(image));
        }

        if (retained > maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "All retained source image payloads exceed the aggregate image budget, including unused images.");
        }

        _plan = plan;
        _maximumWorkingBytes = maximumWorkingBytes;
        RetainedSourceBytes = retained;
        _outputImages = [];
        _fidelity = [];
        _pixels = [];
        _pixels16 = [];
        _scalarAlphaImages = [];
        _normalImages = [];
        _blendImages = [];
        _brightnessAlphaImages = [];
        _needsPixels = PixelDemand(plan, cancellationToken);
        _derivedSources = new bool[plan.Document.Images.Count];
        OutputImages = _outputImages.AsReadOnly();
        Fidelity = _fidelity.AsReadOnly();
    }

    /// <summary>
    ///     Prepared ordinary images in ImageMap order, followed by exact-operation derived outputs shared by their
    ///     material occurrences.
    /// </summary>
    internal IReadOnlyList<SceneImage> OutputImages { get; }

    /// <summary>
    ///     Resolved original image rows from PrepareImages; material-specific normal rows are returned by
    ///     AddPreparedNormal.
    /// </summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>All original document image payloads, including unselected content and retained lower levels.</summary>
    internal long RetainedSourceBytes { get; }

    /// <summary>Current source bytes, four encoded-payload equivalents per output and retained decoded RGBA bytes.</summary>
    internal long ReservedWorkingBytes => checked(RetainedSourceBytes + _encodedReservation + _pixelBytes);

    /// <summary>
    ///     Prepares only selected images in their exact compact output order, retaining completed work across a failed
    ///     later image.
    /// </summary>
    /// <param name="cancellationToken">Cancels each original image's admission and shared conversion.</param>
    /// <exception cref="InvalidDataException">The map is inconsistent or aggregate working-byte admission fails.</exception>
    /// <exception cref="NotSupportedException">A selected source image cannot be prepared.</exception>
    /// <remarks>
    ///     Repeated successful calls are observational. Each active helper budget is added conservatively to all
    ///     existing reservations; completed output also reserves subsequent graph and encoding copies before the next item.
    /// </remarks>
    internal void PrepareImages(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        while (_preparedSourceImages < _plan.Draw.UsedImageIndices.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var original = _plan.Draw.UsedImageIndices[_preparedSourceImages];
            var image = ImagePlan(original);
            if (!image.IsSupported)
            {
                throw new NotSupportedException(image.Description);
            }

            if (_plan.Draw.ImageMap[original] != _preparedSourceImages || _outputImages.Count != _preparedSourceImages)
            {
                throw new InvalidDataException("The selected image map is not in the recorded compact output order.");
            }

            var encodedBound = image.Recipe == "png-copy" ? image.Content.Length : image.MaximumPngBytes;
            var retainPixels = _needsPixels[original] && image.CanPrepareNormalPixels && image.Recipe != "png-copy" &&
                               !_pixels.ContainsKey(original) && !_pixels16.ContainsKey(original);
            var futurePixels = retainPixels
                ? checked((long)image.Width * image.Height * (image.CanPreparePixels16 ? 8 : 4))
                : 0;
            var required = Math.Max(image.RequiredWorkingBytes,
                checked(EncodedReservationMultiplier * encodedBound + futurePixels));
            var available = Available(required, original, "prepare-image");
            var prepared = ModelGltfImages.Apply(image, available, retainPixels, cancellationToken);
            Append(prepared.Image);
            if (prepared.PreparedPixels is { } pixels)
            {
                CachePixels(original, pixels);
            }

            if (prepared.PreparedPixels16 is { } pixels16)
            {
                CachePixels(original, pixels16);
            }

            _fidelity.AddRange(prepared.Fidelity);
            _preparedSourceImages++;
        }
    }

    /// <summary>
    ///     Returns cached private RGBA8 preparation for one original planned image without guessing an opaque
    ///     replacement.
    /// </summary>
    /// <param name="originalIndex">The original document image identity, never an output image index.</param>
    /// <param name="cancellationToken">Cancels admission and any first-use decoding.</param>
    /// <returns>
    ///     Borrowed cached prepared pixels, or null only for an explicit pixel-preparation limitation such as sixteen-bit
    ///     PNG/DDS.
    /// </returns>
    /// <exception cref="InvalidDataException">The original image lacks a matching plan or exceeds aggregate admission.</exception>
    /// <exception cref="NotSupportedException">The complete source-image recipe is unsupported.</exception>
    internal DecodedImage? GetPixels(int originalIndex, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var image = ImagePlan(originalIndex);
        if (!image.IsSupported)
        {
            throw new NotSupportedException(image.Description);
        }

        if (!image.CanPreparePixels)
        {
            return null;
        }

        if (_pixels.TryGetValue(originalIndex, out var cached))
        {
            return cached;
        }

        var prepared =
            ModelGltfImages.PreparePixels(image,
                Available(image.RequiredPixelWorkingBytes, originalIndex, "decode-rgba8"), cancellationToken);
        CachePixels(originalIndex, prepared.Image);
        return prepared.Image;
    }

    /// <summary>Retains native RGBA16 or an exact word expansion of admitted RGBA8 for normal/scalar processing.</summary>
    /// <param name="originalIndex">The exact original image identity.</param>
    /// <param name="cancellationToken">Cancels decode, allocation and every 1,024 expanded samples.</param>
    /// <returns>Borrowed workspace-owned RGBA16; no source image is replaced or narrowed.</returns>
    private Rgba16Image GetPixels16(int originalIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var image = ImagePlan(originalIndex);
        if (!image.CanPrepareNormalPixels)
        {
            throw new NotSupportedException(
                "The normal or scalar source has no admitted precision-preserving pixel path.");
        }

        if (_pixels16.TryGetValue(originalIndex, out var cached))
        {
            return cached;
        }

        Rgba16Image prepared;
        if (image.CanPreparePixels16)
        {
            prepared = ModelGltfImages.PreparePixels16(image,
                Available(image.RequiredPixelWorkingBytes, originalIndex, "decode-rgba16"),
                cancellationToken).Image;
        }
        else
        {
            var pixels = GetPixels(originalIndex, cancellationToken)!;
            var bytes = checked(pixels.Pixels.Length * 2L);
            _ = Available(bytes, originalIndex, "expand-rgba16");
            if (bytes > Array.MaxLength)
            {
                throw new NotSupportedException("Expanded RGBA16 samples exceed the managed array limit.");
            }

            var expanded = new byte[(int)bytes];
            var input = pixels.Pixels.Span;
            for (var offset = 0; offset < input.Length; offset++)
            {
                if ((offset & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                BinaryPrimitives.WriteUInt16LittleEndian(expanded.AsSpan(offset * 2), (ushort)(input[offset] * 257));
            }

            prepared = new Rgba16Image(pixels.Width, pixels.Height, expanded);
        }

        cancellationToken.ThrowIfCancellationRequested();
        CachePixels(originalIndex, prepared);
        return prepared;
    }

    /// <summary>Appends or reuses an exact normal operation after shared green conversion and optional scalar packing.</summary>
    /// <param name="normalPlan">The exact material-indexed normal/companion sampling decision.</param>
    /// <param name="cancellationToken">Cancels source preparation, channel conversion and PNG encoding.</param>
    /// <returns>
    ///     The appended or reused compact output image index and fresh rows with the normal plan's exact fixed feature
    ///     identities.
    /// </returns>
    /// <exception cref="NotSupportedException">
    ///     A sampling domain or required source precision cannot be represented by the
    ///     shared pixel path.
    /// </exception>
    /// <exception cref="InvalidDataException">A required image is unplanned or aggregate working memory is insufficient.</exception>
    internal (int OutputImageIndex, IReadOnlyList<ModelFidelityRow> Fidelity) AddPreparedNormal(
        ModelGltfNormalMapPlan normalPlan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(normalPlan);
        cancellationToken.ThrowIfCancellationRequested();
        if (!normalPlan.IsSupported)
        {
            throw new NotSupportedException(normalPlan.Limitation);
        }

        PrepareImages(cancellationToken);
        if (!normalPlan.RequiresPixelChanges)
        {
            return (ImageMapRemap(normalPlan.Normal).ImageIndex, normalPlan.Fidelity);
        }

        var wide = ImagePlan(normalPlan.Normal.ImageIndex).CanPreparePixels16 ||
                   (normalPlan.Specular is { } wideScalar && ImagePlan(wideScalar.ImageIndex).CanPreparePixels16);
        // Source identities and sampling declarations stay exact; caller provenance belongs to fresh fidelity rows.
        var key = (normalPlan.Normal, normalPlan.Specular, normalPlan.Channel, normalPlan.Green?.Green, wide);
        if (_normalImages.TryGetValue(key, out var cached))
        {
            return (cached, ModelGltfNormalMaps.ResolvedFidelity(normalPlan, wide));
        }

        if (wide)
        {
            var prepared = AddPreparedNormal16(normalPlan, cancellationToken);
            _normalImages.Add(key, prepared.OutputImageIndex);
            return prepared;
        }

        var normal = GetPixels(normalPlan.Normal.ImageIndex, cancellationToken) ??
                     throw new NotSupportedException(
                         "The normal image requires a higher-precision or otherwise unsupported pixel path.");
        DecodedImage? scalar = null;
        if (normalPlan.Specular is { } companion)
        {
            scalar = GetPixels(companion.ImageIndex, cancellationToken) ??
                     throw new NotSupportedException(
                         "The scalar companion requires a higher-precision or otherwise unsupported pixel path.");
        }

        var image = ImagePlan(normalPlan.Normal.ImageIndex);
        var required = checked(8L * normal.Pixels.Length + (scalar?.Pixels.Length ?? 0) +
                               6L * image.MaximumPngBytes + 8L * 1024 * 1024);
        var merged = ModelGltfNormalMaps.Apply(normalPlan, normal, scalar,
            Available(required, normalPlan.Normal.ImageIndex, "prepare-normal-rgba8"), cancellationToken);
        var encoded = PngExporter.Encode(merged.Image, cancellationToken);
        if (encoded.LongLength > image.MaximumPngBytes)
        {
            throw new InvalidDataException("The prepared normal PNG exceeds its admitted output bound.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var output = new SceneImage(image.Source.Name, encoded);
        var index = _outputImages.Count;
        Append(output);
        _normalImages.Add(key, index);
        _derivedSources[normalPlan.Normal.ImageIndex] = true;
        if (normalPlan.Specular is { } sourceScalar)
        {
            _derivedSources[sourceScalar.ImageIndex] = true;
        }

        return (index, merged.Fidelity);
    }

    /// <summary>Applies the same declared normal/scalar operations through full-width PNG16 samples.</summary>
    /// <param name="normalPlan">The exact admitted material plan.</param>
    /// <param name="token">Cancels cached input preparation, channel processing and encoding.</param>
    /// <returns>The appended image identity and resolved material rows.</returns>
    private (int OutputImageIndex, IReadOnlyList<ModelFidelityRow> Fidelity) AddPreparedNormal16(
        ModelGltfNormalMapPlan normalPlan, CancellationToken token)
    {
        var normal = GetPixels16(normalPlan.Normal.ImageIndex, token);
        var scalar = normalPlan.Specular is { } companion ? GetPixels16(companion.ImageIndex, token) : null;
        var image = ImagePlan(normalPlan.Normal.ImageIndex);
        var maximumPng = checked((long)normal.Pixels.Length + normal.Height + normal.Pixels.Length / 128 + 1024 * 1024);
        var required = checked(8L * normal.Pixels.Length + (scalar?.Pixels.Length ?? 0) +
                               6L * maximumPng + 8L * 1024 * 1024);
        var merged = ModelGltfNormalMaps.Apply(normalPlan, normal, scalar,
            Available(required, normalPlan.Normal.ImageIndex, "prepare-normal-rgba16"), token);
        var encoded = PngExporter.Encode(merged.Image, token);
        if (encoded.LongLength > maximumPng)
        {
            throw new InvalidDataException("The prepared normal PNG16 exceeds its admitted output bound.");
        }

        token.ThrowIfCancellationRequested();
        var index = _outputImages.Count;
        Append(new SceneImage(image.Source.Name, encoded));
        _derivedSources[normalPlan.Normal.ImageIndex] = true;
        if (normalPlan.Specular is { } sourceScalar)
        {
            _derivedSources[sourceScalar.ImageIndex] = true;
        }

        return (index, merged.Fidelity);
    }

    /// <summary>Prepares a scalar at its own dimensions and precision without coupling its sampling to a normal image.</summary>
    /// <param name="scalarPlan">The original scalar occurrence and explicitly selected channel.</param>
    /// <param name="token">Cancels admission, sample copying and PNG encoding before output publication.</param>
    /// <returns>An independent output image index and resolved source-material evidence.</returns>
    internal (int OutputImageIndex, ModelFidelityRow Fidelity) AddPreparedScalar(
        ModelGltfScalarAlphaPlan scalarPlan, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(scalarPlan);
        token.ThrowIfCancellationRequested();
        if (!_plan.Materials.TryGetValue(scalarPlan.MaterialIndex, out var material) ||
            !ReferenceEquals(material.ScalarAlphaPlan, scalarPlan))
        {
            throw new ArgumentException("Scalar preparation requires the exact selected material plan.",
                nameof(scalarPlan));
        }

        var original = scalarPlan.Binding.ImageIndex;
        var image = ImagePlan(original);
        if (image.Recipe == "dds-snorm-normal-to-png16")
        {
            throw new NotSupportedException(
                "Signed normal reconstruction cannot represent an independent signed scalar in unsigned alpha.");
        }

        var key = (original, scalarPlan.Channel);
        if (_scalarAlphaImages.TryGetValue(key, out var cached))
        {
            return (cached, scalarPlan.Fidelity(true));
        }

        PrepareImages(token);
        byte[] encoded;
        if (image.CanPreparePixels16)
        {
            var pixels = GetPixels16(original, token);
            var maximumPng =
                checked((long)pixels.Pixels.Length + pixels.Height + pixels.Pixels.Length / 128 + 1024 * 1024);
            var required = checked(8L * pixels.Pixels.Length + 6L * maximumPng + 8L * 1024 * 1024);
            var prepared = ModelGltfScalarAlpha.Apply(scalarPlan, pixels,
                Available(required, original, "prepare-scalar-alpha"), token);
            encoded = PngExporter.Encode(prepared, token);
            if (encoded.LongLength > maximumPng)
            {
                throw new InvalidDataException("The prepared scalar PNG16 exceeds its admitted output bound.");
            }
        }
        else
        {
            var pixels = GetPixels(original, token) ??
                         throw new NotSupportedException(
                             "The scalar source has no admitted precision-preserving pixel path.");
            var required = checked(8L * pixels.Pixels.Length + 6L * image.MaximumPngBytes + 8L * 1024 * 1024);
            var prepared = ModelGltfScalarAlpha.Apply(scalarPlan, pixels,
                Available(required, original, "prepare-scalar-alpha"), token);
            encoded = PngExporter.Encode(prepared, token);
            if (encoded.LongLength > image.MaximumPngBytes)
            {
                throw new InvalidDataException("The prepared scalar PNG exceeds its admitted output bound.");
            }
        }

        token.ThrowIfCancellationRequested();
        var index = _outputImages.Count;
        Append(new SceneImage(image.Source.Name, encoded));
        _derivedSources[original] = true;
        _scalarAlphaImages.Add(key, index);
        return (index, scalarPlan.Fidelity(true));
    }

    /// <summary>Appends or reuses one opaque PNG for an exact source-image, blend-recipe and alpha-factor tuple.</summary>
    /// <param name="originalIndex">The exact original document image identity.</param>
    /// <param name="recipe">The admitted stored-texel equation; sampling fidelity is handled by material admission.</param>
    /// <param name="alphaFactor">The inverse-alpha multiplier, ignored by the other pixel equations.</param>
    /// <param name="cancellationToken">
    ///     Cancels source preparation, conversion and encoding before publication to this
    ///     workspace.
    /// </param>
    /// <returns>The compact appended output index and measured stored-texel linear quantization error.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The recipe or inverse-alpha factor is invalid.</exception>
    /// <exception cref="InvalidDataException">The source identity is unplanned or the aggregate byte budget is exceeded.</exception>
    /// <exception cref="NotSupportedException">Required source precision cannot be preserved by RGBA8 preparation.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled; no partial derived output is cached.</exception>
    internal (int OutputImageIndex, double MaximumLinearError) AddBlendImage(int originalIndex,
        ModelGltfBlendPixelRecipe recipe, float alphaFactor, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(recipe))
        {
            throw new ArgumentOutOfRangeException(nameof(recipe));
        }

        if (recipe == ModelGltfBlendPixelRecipe.OneMinusAlpha &&
            (!float.IsFinite(alphaFactor) || alphaFactor is < 0 or > 1))
        {
            throw new ArgumentOutOfRangeException(nameof(alphaFactor));
        }

        var image = ImagePlan(originalIndex);
        var key = (originalIndex, recipe, alphaFactor);
        if (_blendImages.TryGetValue(key, out var cached))
        {
            return cached;
        }

        PrepareImages(cancellationToken);
        var pixels = GetPixels(originalIndex, cancellationToken) ??
                     throw new NotSupportedException(
                         "The blend image requires a higher-precision or otherwise unsupported pixel path.");
        var required = ModelGltfBlendPixels.RequiredWorkingBytes(pixels.Width, pixels.Height);
        var prepared = ModelGltfBlendPixels.Apply(pixels, recipe, alphaFactor,
            Available(required, originalIndex, "prepare-blend"), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var index = _outputImages.Count;
        Append(new SceneImage(image.Source.Name, prepared.Png));
        var result = (OutputImageIndex: index, prepared.MaximumLinearError);
        _blendImages.Add(key, result);
        _derivedSources[originalIndex] = true;
        return result;
    }

    /// <summary>Appends or reuses the existing brightness-to-alpha PNG fallback without changing its source output.</summary>
    /// <param name="originalIndex">The exact original image already selected for ordinary material output.</param>
    /// <param name="cancellationToken">Cancels preparation, PNG decoding, pixel rows and re-encoding.</param>
    /// <returns>The compact appended image index with alpha replaced by maximum stored RGB.</returns>
    /// <exception cref="InvalidDataException">The source is unplanned, unselected or exceeds aggregate allocation bounds.</exception>
    /// <exception cref="NotSupportedException">The image requires unsupported precision or decoding.</exception>
    /// <exception cref="OperationCanceledException">Preparation was canceled before a complete output was appended.</exception>
    /// <remarks>
    ///     This preserves the existing approximation: original alpha is replaced, not multiplied.
    ///     The shared PNG fallback owns its transient decoder buffers; cached source pixels and ordinary PNGs remain
    ///     unchanged.
    /// </remarks>
    internal int AddBrightnessAlphaImage(int originalIndex, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var image = ImagePlan(originalIndex);
        if (_brightnessAlphaImages.TryGetValue(originalIndex, out var cached))
        {
            return cached;
        }

        if (!image.IsSupported)
        {
            throw new NotSupportedException(image.Description);
        }

        if (!image.CanPreparePixels)
        {
            throw new NotSupportedException(
                "The brightness-to-alpha image requires a higher-precision or otherwise unsupported pixel path.");
        }

        var ordinaryIndex = _plan.Draw.ImageMap[originalIndex];
        if (ordinaryIndex < 0)
        {
            throw new InvalidDataException(
                "Brightness-to-alpha preparation requires a selected ordinary output image.");
        }

        PrepareImages(cancellationToken);
        var required = checked(8L * image.Width * image.Height * 4 + 6L * image.MaximumPngBytes + 8L * 1024 * 1024);
        _ = Available(required, originalIndex, "prepare-brightness-alpha");
        var encoded =
            PngExporter.BakeBrightnessIntoAlpha(_outputImages[ordinaryIndex].CopyContent(), cancellationToken);
        if (encoded.LongLength > image.MaximumPngBytes)
        {
            throw new InvalidDataException("The brightness-to-alpha PNG exceeds its admitted encoded-output bound.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var index = _outputImages.Count;
        Append(new SceneImage(image.Source.Name, encoded));
        _brightnessAlphaImages.Add(originalIndex, index);
        _derivedSources[originalIndex] = true;
        return index;
    }

    /// <summary>Reports whether a source image contributed to any successfully appended derived output.</summary>
    /// <param name="originalIndex">The original document image identity, independently of output selection.</param>
    /// <returns>True after a normal rewrite, scalar merge, blend conversion or brightness fallback used this source.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The identity is outside the original image domain.</exception>
    internal bool HasDerivedOutput(int originalIndex)
    {
        if (originalIndex < 0 || originalIndex >= _derivedSources.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(originalIndex));
        }

        return _derivedSources[originalIndex];
    }

    /// <summary>Rebinds an ordinary selected image while preserving sampler, coordinate-set and transform identities.</summary>
    /// <param name="binding">The original document texture binding.</param>
    /// <returns>The same binding with only its image index mapped to the compact output domain.</returns>
    /// <exception cref="InvalidDataException">The original binding was not selected into the output image map.</exception>
    internal SceneTextureBinding ImageMapRemap(SceneTextureBinding binding)
    {
        if (binding.ImageIndex < 0 || binding.ImageIndex >= _plan.Draw.ImageMap.Count ||
            _plan.Draw.ImageMap[binding.ImageIndex] < 0)
        {
            throw new InvalidDataException("The texture binding does not identify a selected ordinary output image.");
        }

        return binding with { ImageIndex = _plan.Draw.ImageMap[binding.ImageIndex] };
    }

    /// <summary>Releases cache references after all lowering consumers have finished using borrowed prepared pixels.</summary>
    /// <remarks>No source, input owner or caller-provided stream is disposed. Output PNGs and source reservations remain live.</remarks>
    internal void ReleasePixels()
    {
        _pixels.Clear();
        _pixels16.Clear();
        _pixelBytes = 0;
    }

    /// <summary>
    ///     Marks blend sources, normal rewrites and sRGB primary-color base bindings for reuse of their first decoded
    ///     pixels.
    /// </summary>
    /// <param name="plan">The immutable selected primitive and material plans.</param>
    /// <param name="token">Cancels between selected materials and primitives.</param>
    /// <returns>One demand bit per original image; no source pixels are read or decoded.</returns>
    private static bool[] PixelDemand(ModelGlbPlan plan, CancellationToken token)
    {
        var needed = new bool[plan.Document.Images.Count];
        foreach (var material in plan.Materials.Values)
        {
            token.ThrowIfCancellationRequested();
            if (material.BlendPlan is not null && material.PortableMaterial.Texture is { } blendTexture)
            {
                needed[blendTexture.ImageIndex] = true;
            }

            if (material.ScalarAlphaPlan is { } scalarAlpha)
            {
                needed[scalarAlpha.Binding.ImageIndex] = true;
            }

            if (material.NormalMapPlan is not { RequiresPixelChanges: true } normal)
            {
                continue;
            }

            needed[normal.Normal.ImageIndex] = true;
            if (normal.Specular is { } scalar)
            {
                needed[scalar.ImageIndex] = true;
            }
        }

        foreach (var meshIndex in plan.Draw.UsedMeshIndices)
        foreach (var primitiveIndex in plan.Draw.KeptPrimitiveIndices[meshIndex])
        {
            token.ThrowIfCancellationRequested();
            var primitive = plan.Document.Meshes[meshIndex].Primitives[primitiveIndex];
            if (primitive.PrimaryColorAttributeIndex is not { } attribute ||
                primitive.Attributes[attribute].ColorSpace != SceneColorSpace.Srgb ||
                ModelGltfMaterials.WritesUnitVertexColor(plan.Document, primitive.MaterialIndex) ||
                primitive.MaterialIndex is not { } materialIndex ||
                plan.Materials[materialIndex].PortableMaterial.Texture is not { } texture)
            {
                continue;
            }

            needed[texture.ImageIndex] = true;
        }

        token.ThrowIfCancellationRequested();
        return needed;
    }

    /// <summary>Charges and retains one independently produced pixel buffer under its exact original image identity.</summary>
    /// <param name="originalIndex">The source image whose pending consumers need these pixels.</param>
    /// <param name="pixels">Already prepared private RGBA8; the source payload is unchanged.</param>
    private void CachePixels(int originalIndex, DecodedImage pixels)
    {
        var nextBytes = checked(_pixelBytes + pixels.Pixels.Length);
        RequireTotal(checked(RetainedSourceBytes + _encodedReservation + nextBytes));
        _pixels.Add(originalIndex, pixels);
        _pixelBytes = nextBytes;
    }

    /// <summary>Charges independent full-width pixel storage under its exact original image identity.</summary>
    /// <param name="originalIndex">The source image whose normal consumers need the samples.</param>
    /// <param name="pixels">Already prepared private RGBA16.</param>
    private void CachePixels(int originalIndex, Rgba16Image pixels)
    {
        var nextBytes = checked(_pixelBytes + pixels.Pixels.Length);
        RequireTotal(checked(RetainedSourceBytes + _encodedReservation + nextBytes));
        _pixels16.Add(originalIndex, pixels);
        _pixelBytes = nextBytes;
    }

    /// <summary>Validates an exact original image identity against the parent plan without adding unplanned decoder work.</summary>
    /// <param name="originalIndex">The nonnegative original document image index.</param>
    /// <returns>The exact existing image recipe retaining that original source.</returns>
    private ModelGltfImagePlan ImagePlan(int originalIndex)
    {
        if (originalIndex < 0 || originalIndex >= _plan.Document.Images.Count ||
            !_plan.Images.TryGetValue(originalIndex, out var image) || image.SourceImageIndex != originalIndex ||
            !ReferenceEquals(image.Source, _plan.Document.Images[originalIndex]))
        {
            throw new InvalidDataException(
                "The requested original image has no matching source-bound preparation plan.");
        }

        return image;
    }

    /// <summary>Admits active helper buffers in addition to every retained source, completed PNG reservation and cached pixel.</summary>
    /// <param name="required">The current helper's conservative simultaneous requirement.</param>
    /// <param name="originalIndex">The selected source image whose preparation requested the allowance.</param>
    /// <param name="operation">The bounded preparation stage used only when reporting a rejected allowance.</param>
    /// <returns>The remaining positive byte allowance passed unchanged to the shared helper.</returns>
    private long Available(long required, int originalIndex, string operation)
    {
        var total = checked(ReservedWorkingBytes + required);
        if (total > _maximumWorkingBytes)
        {
            var image = ImagePlan(originalIndex);
            throw new InvalidDataException(FormattableString.Invariant(
                $"Aggregate source, PNG-copy, decoded-pixel and active-helper image memory exceeds the working-byte budget. Stage={operation}; sourceImage={originalIndex}; size={image.Width}x{image.Height}; recipe={image.Recipe}; retainedSourceBytes={RetainedSourceBytes}; pngReservationBytes={_encodedReservation}; decodedPixelBytes={_pixelBytes}; helperBytes={required}; totalBytes={total}; maximumBytes={_maximumWorkingBytes}."));
        }

        return checked(_maximumWorkingBytes - ReservedWorkingBytes);
    }

    /// <summary>Appends a completed PNG only after accounting for all of its retained and later encoding copies.</summary>
    /// <param name="image">The newly prepared immutable PNG-only output.</param>
    private void Append(SceneImage image)
    {
        var next = checked(_encodedReservation + EncodedReservationMultiplier * (long)image.ByteLength);
        RequireTotal(checked(RetainedSourceBytes + next + _pixelBytes));
        _outputImages.Add(image);
        _encodedReservation = next;
    }

    /// <summary>Refuses an aggregate allocation or reservation before it can exceed the configured byte gate.</summary>
    /// <param name="bytes">The checked total retained and active image requirement.</param>
    private void RequireTotal(long bytes)
    {
        if (bytes > _maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "Aggregate source, PNG-copy, decoded-pixel and active-helper image memory exceeds the working-byte budget.");
        }
    }
}
