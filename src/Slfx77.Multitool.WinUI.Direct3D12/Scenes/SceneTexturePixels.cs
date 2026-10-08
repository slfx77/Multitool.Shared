using System.Collections.ObjectModel;
using Windows.Graphics.Imaging;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owned straight RGBA8 or linear float32 pixels for the exact images referenced by one selected scene.</summary>
/// <remarks>
///     PNG metadata does not alter texture colors or orientation. RGB bytes are interpreted as
///     sRGB for base color/emission and linear UNORM for normal/occlusion/metallic-roughness/specular/transmission maps;
///     alpha remains linear.
///     Each selected image identity is decoded once even when several map roles reference it. The first
///     PNG frame retains its original dimensions. Explicit mip samplers retain authored lower levels exactly,
///     including partial chains. Eight-bit chains retain their existing RGBA8 storage and share level zero.
///     A chain containing any sixteen-bit level uses float32 linear color/data interpretations throughout,
///     with distinct level-zero buffers when both roles are selected. Absent lower levels are area-filtered.
/// </remarks>
internal sealed class SceneTexturePixels
{
    private readonly Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> _mipChains;

    /// <summary>Retains only privately produced images and their exact document identity.</summary>
    /// <param name="pose">The validated pose workspace defining the selected material/image domain.</param>
    /// <param name="images">Private images indexed by original source image index.</param>
    /// <param name="pixelBytes">
    ///     Checked retained upload-pixel payload bytes, excluding object headers and native decoder
    ///     storage.
    /// </param>
    /// <param name="mipChains">Private requested color/data chains, each borrowing its already owned level zero.</param>
    private SceneTexturePixels(ScenePoseWorkspace pose, Dictionary<int, SceneTextureLevel> images, long pixelBytes,
        Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>> mipChains)
    {
        Pose = pose;
        Images = new ReadOnlyDictionary<int, SceneTextureLevel>(images);
        PixelBytes = pixelBytes;
        _mipChains = mipChains;
    }

    /// <summary>Gets the exact selected pose domain used to prepare these immutable image bindings.</summary>
    internal ScenePoseWorkspace Pose { get; }

    /// <summary>Gets owned pixel buffers by exact source image index; unreferenced images were not decoded.</summary>
    internal IReadOnlyDictionary<int, SceneTextureLevel> Images { get; }

    /// <summary>Gets retained decoded pixel payload, excluding headers, borrowed document images and decoder intermediates.</summary>
    internal long PixelBytes { get; }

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

    /// <summary>Admits selected native materials and referenced PNG data before Windows reconstructs image pixels.</summary>
    /// <param name="pose">An already validated scene/instance domain; sampling an animation is not required.</param>
    /// <param name="maximumEncodedImageBytes">
    ///     Positive aggregate encoded PNG limit per image, including requested authored
    ///     lower levels.
    /// </param>
    /// <param name="maximumPixelBytes">Nonnegative total retained upload-pixel payload limit across referenced images.</param>
    /// <param name="cancellationToken">
    ///     Cancellation observed during enumeration and after each native decode operation
    ///     completes.
    /// </param>
    /// <returns>A complete private image set; no partial result escapes on failure.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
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
    ///     subsequent decoding and publication but does not interrupt the current native operation.
    /// </remarks>
    internal static async Task<SceneTexturePixels> PrepareAsync(ScenePoseWorkspace pose,
        int maximumEncodedImageBytes, long maximumPixelBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedImageBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        NativeSceneMaterialAdmission.Validate(pose, cancellationToken);
        NativeSceneAnimationAdmission.Validate(pose.Document, cancellationToken);
        var selected = new SortedDictionary<int, SceneTextureMipUsage>();
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex) continue;
            var material = pose.Document.Materials[materialIndex];
            AddImage(pose.Document, selected, material.Texture, SceneTextureMipUsage.Color);
            AddImage(pose.Document, selected, material.NormalTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.OcclusionTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.MetallicRoughnessTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.SpecularTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.EmissiveTexture, SceneTextureMipUsage.Color);
            AddImage(pose.Document, selected, material.SpecularColorTexture, SceneTextureMipUsage.Color);
            AddImage(pose.Document, selected, material.TransmissionTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.ClearcoatTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.ClearcoatRoughnessTexture, SceneTextureMipUsage.Data);
            AddImage(pose.Document, selected, material.ClearcoatNormalTexture, SceneTextureMipUsage.Data);
        }

        var images = new Dictionary<int, SceneTextureLevel>();
        var chains = new Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<SceneTextureLevel>>();
        long pixelBytes = 0;
        foreach (var (imageIndex, mipUsage) in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = pose.Document.Images[imageIndex];
            if (image.ByteLength > maximumEncodedImageBytes)
                throw new InvalidDataException($"Scene image {imageIndex} exceeds the encoded-image limit.");
            var encoded = image.CopyContent();
            var (expectedWidth, expectedHeight, bytes) =
                ScenePngAdmission.Validate(encoded, maximumPixelBytes - pixelBytes, cancellationToken);
            IReadOnlyList<SceneEncodedMipLevel>? authored = null;
            if ((mipUsage & (SceneTextureMipUsage.Color | SceneTextureMipUsage.Data)) != 0 && image.MipLevels.Count > 0)
                authored = SceneAuthoredMipAdmission.Prepare(image, expectedWidth, expectedHeight,
                    maximumEncodedImageBytes, maximumPixelBytes - pixelBytes - bytes, cancellationToken);
            var precise = encoded[24] == 16 || authored?.Any(static mip => mip.Encoded[24] == 16) == true;
            if (precise && checked((long)expectedWidth * expectedHeight * 16) > Array.MaxLength)
                throw new InvalidDataException(
                    $"Scene image {imageIndex} exceeds the managed float-pixel buffer limit.");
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
                throw new InvalidDataException(
                    $"Scene image {imageIndex} and its required mip chains exceed the decoded-pixel limit.");
            var decoded =
                await DecodeAsync(encoded, expectedWidth, expectedHeight, bytes, imageIndex, cancellationToken)
                    .ConfigureAwait(false);
            if (precise)
            {
                var prepared = await PrepareLinearAsync(decoded, encoded[24] == 16, expectedWidth, expectedHeight,
                    authored, color, data, colorMips, dataMips, imageIndex, cancellationToken).ConfigureAwait(false);
                images.Add(imageIndex, (prepared.Color ?? prepared.Data!)[0]);
                if (prepared.Color is { } colorLevels) chains.Add((imageIndex, false), colorLevels);
                if (prepared.Data is { } dataLevels) chains.Add((imageIndex, true), dataLevels);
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
                    if (colorMips) chains.Add((imageIndex, false), ownedLevels);
                    if (dataMips) chains.Add((imageIndex, true), ownedLevels);
                }
                else
                {
                    if (colorMips)
                        chains.Add((imageIndex, false), WrapOrdinaryLevels(baseLevel,
                            RgbaMipChain.Create(ordinary, true, extraBytes, cancellationToken)));
                    if (dataMips)
                        chains.Add((imageIndex, true), WrapOrdinaryLevels(baseLevel,
                            RgbaMipChain.Create(ordinary, false, extraBytes, cancellationToken)));
                }
            }

            pixelBytes = checked(pixelBytes + retainedBytes);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTexturePixels(pose, images, pixelBytes, chains);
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
            return (colorBase is null ? null : LinearLevels(colorBase, colorMips, token),
                dataBase is null ? null : LinearLevels(dataBase, dataMips, token));

        var colorLevels = colorBase is null ? null : new List<SceneTextureLevel> { new(colorBase) };
        var dataLevels = dataBase is null ? null : new List<SceneTextureLevel> { new(dataBase) };
        foreach (var mip in authored)
        {
            var raw = await DecodeAsync(mip.Encoded, mip.Width, mip.Height, mip.PixelBytes, imageIndex, token)
                .ConfigureAwait(false);
            if (colorMips)
                colorLevels!.Add(new SceneTextureLevel(ConvertLinear(raw, mip.Encoded[24] == 16, mip.Width, mip.Height,
                    true, token)));
            if (dataMips)
                dataLevels!.Add(new SceneTextureLevel(ConvertLinear(raw, mip.Encoded[24] == 16, mip.Width, mip.Height,
                    false, token)));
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
        for (var index = 1; index < result.Length; index++) result[index] = new SceneTextureLevel(levels[index]);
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
            return await Task.Run(() => SceneGray16Pixels.Expand(
                PngGray16Decoder.Decode(encoded, checked((int)expectedWidth), checked((int)expectedHeight),
                    cancellationToken),
                encoded, cancellationToken), cancellationToken).ConfigureAwait(false);
        using var stream = new MemoryStream(encoded, false);
        using var nativeStream = stream.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, nativeStream)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (decoder.PixelWidth != expectedWidth || decoder.PixelHeight != expectedHeight)
            throw new InvalidDataException($"Scene image {imageIndex} disagrees with its admitted PNG header.");
        var format = encoded[24] == 16 ? BitmapPixelFormat.Rgba16 : BitmapPixelFormat.Rgba8;
        var pixels = await decoder.GetPixelDataAsync(format, BitmapAlphaMode.Straight,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var rgba = pixels.DetachPixelData();
        if (rgba.LongLength != bytes)
            throw new InvalidDataException($"Scene image {imageIndex} has unexpected decoded dimensions.");
        return rgba;
    }

    /// <summary>Retains a selected image and accumulates only explicitly requested mip interpretations.</summary>
    /// <param name="document">Validated source sampler domain.</param>
    /// <param name="selected">Original image identities and their color/data mip requirements.</param>
    /// <param name="binding">The optional source map.</param>
    /// <param name="role">Its filtering interpretation, independent of equal image or sampler values.</param>
    private static void AddImage(ModelDocument document, SortedDictionary<int, SceneTextureMipUsage> selected,
        SceneTextureBinding? binding, SceneTextureMipUsage role)
    {
        if (binding is not { } source) return;
        selected.TryGetValue(source.ImageIndex, out var previous);
        selected[source.ImageIndex] = previous |
                                      (role == SceneTextureMipUsage.Color
                                          ? SceneTextureMipUsage.ColorImage
                                          : SceneTextureMipUsage.DataImage) |
                                      (document.Samplers[source.SamplerIndex].UsesMipmaps
                                          ? role
                                          : SceneTextureMipUsage.None);
    }
}
