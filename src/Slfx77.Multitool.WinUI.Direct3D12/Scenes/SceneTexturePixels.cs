using System.Collections.ObjectModel;
using System.Runtime.InteropServices.WindowsRuntime;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owned straight RGBA8 pixels for the exact images referenced by one selected scene.</summary>
/// <remarks>PNG metadata does not alter texture colors or orientation. RGB bytes are interpreted as
/// sRGB for base color/emission and linear UNORM for normal/occlusion/metallic-roughness/specular/transmission maps; alpha remains linear.
/// Each selected image identity is decoded once even when several map roles reference it. The first
/// PNG frame retains its original dimensions. Explicit mip samplers retain authored lower levels exactly,
/// including partial chains. When lower levels are absent, color and data roles generate separate
/// filtering interpretations while sharing the original level zero.</remarks>
internal sealed class SceneTexturePixels
{
    private readonly Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<DecodedImage>> _mipChains;
    /// <summary>Retains only privately produced images and their exact document identity.</summary>
    /// <param name="pose">The validated pose workspace defining the selected material/image domain.</param>
    /// <param name="images">Private images indexed by original source image index.</param>
    /// <param name="pixelBytes">Checked retained RGBA8 payload bytes, excluding object headers and native decoder storage.</param>
    /// <param name="mipChains">Private requested color/data chains, each borrowing its already owned level zero.</param>
    private SceneTexturePixels(ScenePoseWorkspace pose, Dictionary<int, DecodedImage> images, long pixelBytes,
        Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<DecodedImage>> mipChains)
    {
        Pose = pose;
        Images = new ReadOnlyDictionary<int, DecodedImage>(images);
        PixelBytes = pixelBytes;
        _mipChains = mipChains;
    }

    /// <summary>Gets the exact selected pose domain used to prepare these immutable image bindings.</summary>
    internal ScenePoseWorkspace Pose { get; }
    /// <summary>Gets owned pixel buffers by exact source image index; unreferenced images were not decoded.</summary>
    internal IReadOnlyDictionary<int, DecodedImage> Images { get; }
    /// <summary>Gets retained decoded pixel payload, excluding headers, borrowed document images and decoder intermediates.</summary>
    internal long PixelBytes { get; }

    /// <summary>Returns the exact prepared interpretation, or the original single level when that role needs no mips.</summary>
    /// <param name="imageIndex">A selected original image identity.</param>
    /// <param name="linear">True for data channels; false for sRGB color and emission.</param>
    /// <returns>Borrowed immutable level descriptions in descending size, including original level zero.</returns>
    /// <exception cref="KeyNotFoundException">The image was not selected for preparation.</exception>
    internal IReadOnlyList<DecodedImage> GetMipLevels(int imageIndex, bool linear) =>
        _mipChains.TryGetValue((imageIndex, linear), out var levels) ? levels : [Images[imageIndex]];

    /// <summary>Admits selected native materials and referenced PNG data before Windows reconstructs image pixels.</summary>
    /// <param name="pose">An already validated scene/instance domain; sampling an animation is not required.</param>
    /// <param name="maximumEncodedImageBytes">Positive aggregate encoded PNG limit per image, including requested authored lower levels.</param>
    /// <param name="maximumPixelBytes">Nonnegative total retained RGBA8 payload limit across referenced images.</param>
    /// <param name="cancellationToken">Cancellation observed during enumeration and after each native decode operation completes.</param>
    /// <returns>A complete private image set; no partial result escapes on failure.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A budget is invalid.</exception>
    /// <exception cref="InvalidDataException">An image exceeds a limit, fails bounded PNG admission, or native dimensions disagree.</exception>
    /// <exception cref="NotSupportedException">A selected material, 16-bit PNG or unknown critical chunk needs another native capability.</exception>
    /// <exception cref="OverflowException">A source dimension exceeds a checked managed buffer domain.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled.</exception>
    /// <remarks>Encoded copies and retained pixels are bounded separately. Windows codec working memory
    /// and operation latency are external costs. Chunk checksums and a bounded zlib pass reject incomplete
    /// default-image data; ancillary payload semantics remain outside that admission. Native operations are awaited without canceling the
    /// managed wait, keeping streams owned until Windows actually completes. Cancellation prevents
    /// subsequent decoding and publication but does not interrupt the current native operation.</remarks>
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
        }
        var images = new Dictionary<int, DecodedImage>();
        var chains = new Dictionary<(int ImageIndex, bool Linear), IReadOnlyList<DecodedImage>>();
        long pixelBytes = 0;
        foreach (var (imageIndex, mipUsage) in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = pose.Document.Images[imageIndex];
            if (image.ByteLength > maximumEncodedImageBytes)
                throw new InvalidDataException($"Scene image {imageIndex} exceeds the encoded-image limit.");
            var encoded = image.CopyContent();
            var (expectedWidth, expectedHeight, bytes) = ScenePngAdmission.Validate(encoded, maximumPixelBytes - pixelBytes, cancellationToken);
            IReadOnlyList<SceneEncodedMipLevel>? authored = null;
            if (mipUsage != SceneTextureMipUsage.None && image.MipLevels.Count > 0)
                authored = SceneAuthoredMipAdmission.Prepare(image, expectedWidth, expectedHeight,
                    maximumEncodedImageBytes, maximumPixelBytes - pixelBytes - bytes, cancellationToken);
            var extraBytes = RgbaMipChain.GetAdditionalByteCount(checked((int)expectedWidth), checked((int)expectedHeight));
            var variants = ((mipUsage & SceneTextureMipUsage.Color) != 0 ? 1 : 0) +
                ((mipUsage & SceneTextureMipUsage.Data) != 0 ? 1 : 0);
            var retainedBytes = checked(bytes + (authored is not null
                ? authored.Sum(static mip => mip.PixelBytes) : extraBytes * variants));
            if (retainedBytes > maximumPixelBytes - pixelBytes)
                throw new InvalidDataException($"Scene image {imageIndex} and its required mip chains exceed the decoded-pixel limit.");
            var decoded = await DecodeAsync(encoded, expectedWidth, expectedHeight, bytes, imageIndex, cancellationToken)
                .ConfigureAwait(false);
            images.Add(imageIndex, decoded);
            if (authored is not null)
            {
                var levels = new DecodedImage[authored.Count + 1];
                levels[0] = decoded;
                for (var index = 0; index < authored.Count; index++)
                {
                    var mip = authored[index];
                    levels[index + 1] = await DecodeAsync(mip.Encoded, mip.Width, mip.Height,
                        mip.PixelBytes, imageIndex, cancellationToken).ConfigureAwait(false);
                }
                // Both roles use the same authored bytes. Only the sRGB versus UNORM shader view differs.
                var ownedLevels = Array.AsReadOnly(levels);
                if ((mipUsage & SceneTextureMipUsage.Color) != 0) chains.Add((imageIndex, false), ownedLevels);
                if ((mipUsage & SceneTextureMipUsage.Data) != 0) chains.Add((imageIndex, true), ownedLevels);
            }
            else
            {
                if ((mipUsage & SceneTextureMipUsage.Color) != 0)
                    chains.Add((imageIndex, false), RgbaMipChain.Create(decoded, srgb: true, extraBytes, cancellationToken));
                if ((mipUsage & SceneTextureMipUsage.Data) != 0)
                    chains.Add((imageIndex, true), RgbaMipChain.Create(decoded, srgb: false, extraBytes, cancellationToken));
            }
            pixelBytes = checked(pixelBytes + retainedBytes);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTexturePixels(pose, images, pixelBytes, chains);
    }

    /// <summary>Awaits one native decode while its copied PNG and stream remain owned, then verifies the exact admitted dimensions.</summary>
    /// <param name="encoded">A completely admitted private PNG copy.</param>
    /// <param name="expectedWidth">Width admitted before native decoding.</param>
    /// <param name="expectedHeight">Height admitted before native decoding.</param>
    /// <param name="bytes">Exact checked RGBA8 allocation size.</param>
    /// <param name="imageIndex">Original document identity for diagnostics.</param>
    /// <param name="cancellationToken">Cancellation prevents publication but does not abandon an in-flight native decode.</param>
    /// <returns>Independently owned straight RGBA8 pixels with no color management or orientation changes.</returns>
    /// <exception cref="InvalidDataException">Windows reports dimensions or a pixel length different from admission.</exception>
    private static async Task<DecodedImage> DecodeAsync(byte[] encoded, uint expectedWidth, uint expectedHeight,
        long bytes, int imageIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(encoded, writable: false);
        using var nativeStream = stream.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, nativeStream)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (decoder.PixelWidth != expectedWidth || decoder.PixelHeight != expectedHeight)
            throw new InvalidDataException($"Scene image {imageIndex} disagrees with its admitted PNG header.");
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight,
            new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)
            .AsTask().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var rgba = pixels.DetachPixelData();
        if (rgba.LongLength != bytes)
            throw new InvalidDataException($"Scene image {imageIndex} has unexpected decoded dimensions.");
        return new DecodedImage(checked((int)expectedWidth), checked((int)expectedHeight), rgba);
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
        selected[source.ImageIndex] = previous | (document.Samplers[source.SamplerIndex].UsesMipmaps ? role : SceneTextureMipUsage.None);
    }
}
