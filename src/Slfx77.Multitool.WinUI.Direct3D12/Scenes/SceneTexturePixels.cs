using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices.WindowsRuntime;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Owned straight RGBA8 pixels for the exact images referenced by one selected scene.</summary>
/// <remarks>PNG metadata does not alter texture colors or orientation. RGB bytes are interpreted as
/// sRGB by the native material view; alpha remains linear. The first PNG frame is used without
/// resizing, atlas padding, mip generation or source-image deduplication by label or contents.</remarks>
internal sealed class SceneTexturePixels
{
    /// <summary>Retains only privately produced images and their exact document identity.</summary>
    /// <param name="pose">The validated pose workspace defining the selected material/image domain.</param>
    /// <param name="images">Private images indexed by original source image index.</param>
    /// <param name="pixelBytes">Checked retained RGBA8 payload bytes, excluding object headers and native decoder storage.</param>
    private SceneTexturePixels(ScenePoseWorkspace pose, Dictionary<int, DecodedImage> images, long pixelBytes)
    {
        Pose = pose;
        Images = new ReadOnlyDictionary<int, DecodedImage>(images);
        PixelBytes = pixelBytes;
    }

    /// <summary>Gets the exact selected pose domain used to prepare these immutable image bindings.</summary>
    internal ScenePoseWorkspace Pose { get; }
    /// <summary>Gets owned pixel buffers by exact source image index; unreferenced images were not decoded.</summary>
    internal IReadOnlyDictionary<int, DecodedImage> Images { get; }
    /// <summary>Gets retained decoded pixel payload, excluding headers, borrowed document images and decoder intermediates.</summary>
    internal long PixelBytes { get; }

    /// <summary>Decodes each referenced PNG through Windows imaging after checking its encoded size and pixel dimensions.</summary>
    /// <param name="pose">An already validated scene/instance domain; sampling an animation is not required.</param>
    /// <param name="maximumEncodedImageBytes">Positive limit on the single encoded PNG copied for each native decoder.</param>
    /// <param name="maximumPixelBytes">Nonnegative total retained RGBA8 payload limit across referenced images.</param>
    /// <param name="cancellationToken">Cancellation observed during enumeration and after each native decode operation completes.</param>
    /// <returns>A complete private image set; no partial result escapes on failure.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A budget is invalid.</exception>
    /// <exception cref="InvalidDataException">An image exceeds a limit or native pixel dimensions disagree.</exception>
    /// <exception cref="NotSupportedException">A 16-bit PNG requires a higher-precision native texture path.</exception>
    /// <exception cref="OverflowException">A source dimension exceeds a checked managed buffer domain.</exception>
    /// <exception cref="OperationCanceledException">Preparation is canceled.</exception>
    /// <remarks>Encoded copies and retained pixels are bounded separately. Windows codec working memory
    /// and operation latency are external costs. Native operations are awaited without canceling the
    /// managed wait, keeping streams owned until Windows actually completes. Cancellation prevents
    /// subsequent decoding and publication but does not interrupt the current native operation.</remarks>
    internal static async Task<SceneTexturePixels> PrepareAsync(ScenePoseWorkspace pose,
        int maximumEncodedImageBytes, long maximumPixelBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedImageBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var selected = new SortedSet<int>();
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is { } materialIndex && pose.Document.Materials[materialIndex].Texture is { } binding)
                selected.Add(binding.ImageIndex);
        }
        var images = new Dictionary<int, DecodedImage>();
        long pixelBytes = 0;
        foreach (var imageIndex in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = pose.Document.Images[imageIndex];
            if (image.ByteLength > maximumEncodedImageBytes)
                throw new InvalidDataException($"Scene image {imageIndex} exceeds the encoded-image limit.");
            var encoded = image.CopyContent();
            var (expectedWidth, expectedHeight, bytes) = ReadDimensions(encoded, maximumPixelBytes - pixelBytes);
            using var stream = new MemoryStream(encoded, writable: false);
            using var nativeStream = stream.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, nativeStream)
                .AsTask().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var width = decoder.PixelWidth;
            var height = decoder.PixelHeight;
            if (width != expectedWidth || height != expectedHeight)
                throw new InvalidDataException($"Scene image {imageIndex} disagrees with its admitted PNG header.");
            var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8, BitmapAlphaMode.Straight,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage)
                .AsTask().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var rgba = pixels.DetachPixelData();
            if (rgba.LongLength != bytes)
                throw new InvalidDataException($"Scene image {imageIndex} has unexpected decoded dimensions.");
            images.Add(imageIndex, new DecodedImage(checked((int)width), checked((int)height), rgba));
            pixelBytes = checked(pixelBytes + bytes);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTexturePixels(pose, images, pixelBytes);
    }

    /// <summary>Admits PNG dimensions and precision before invoking the native decoder or allocating decoded pixels.</summary>
    /// <param name="encoded">One bounded encoded image copied from the immutable document.</param>
    /// <param name="remainingPixelBytes">Remaining retained pixel payload allowance for the complete image set.</param>
    /// <returns>Header dimensions and exact straight RGBA8 payload bytes.</returns>
    /// <exception cref="InvalidDataException">The leading IHDR is missing or dimensions exceed the admitted domain.</exception>
    /// <exception cref="NotSupportedException">Decoding would quantize an authored 16-bit channel.</exception>
    /// <remarks>The Windows PNG decoder validates the remaining layout and integrity. This bounded
    /// header check does not claim to validate CRCs or the complete PNG chunk stream.</remarks>
    private static (uint Width, uint Height, long Bytes) ReadDimensions(ReadOnlySpan<byte> encoded, long remainingPixelBytes)
    {
        if (encoded.Length < 33 || BinaryPrimitives.ReadUInt64BigEndian(encoded) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(encoded[8..]) != 13 ||
            BinaryPrimitives.ReadUInt32BigEndian(encoded[12..]) != 0x49484452)
            throw new InvalidDataException("The scene PNG has no complete leading IHDR chunk.");
        var width = BinaryPrimitives.ReadUInt32BigEndian(encoded[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(encoded[20..]);
        if (width == 0 || height == 0 || width > 16384 || height > 16384)
            throw new InvalidDataException("The scene PNG exceeds the native texture dimension domain.");
        if (encoded[24] == 16)
            throw new NotSupportedException("Authored 16-bit PNG channels require a higher-precision native texture path.");
        var bytes = checked((long)width * height * 4);
        if (bytes > remainingPixelBytes || bytes > int.MaxValue)
            throw new InvalidDataException("The scene PNG exceeds the retained pixel budget.");
        return (width, height, bytes);
    }
}
