using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Retains embedded PNG images and normalizes bounded JPEG or admitted DDS mip pixels without external access.</summary>
internal static class GlbImageReader
{
    /// <summary>Copies admitted images into independently owned scene storage.</summary>
    internal static IReadOnlyList<SceneImage> Read(GlbImportContext context)
    {
        var result = new List<SceneImage>(context.Model.LogicalImages.Count);
        foreach (var image in context.Model.LogicalImages)
        {
            context.Check();
            var content = image.Content;
            var metadata = GlbJson.Metadata(GlbJson.At(context.Root, "images", image.LogicalIndex), image.LogicalIndex,
                context);
            if (content.IsDds)
            {
                result.Add(DdsSceneImageDecoder.Decode(content.Content, image.Name ?? "", metadata,
                    context.Limits.MaximumImagePixels, context.Budget.Add, context.CancellationToken));
                continue;
            }

            if (!content.IsPng && !content.IsJpg)
                throw new NotSupportedException(
                    "Only embedded PNG, JPEG and supported two-dimensional DDS glTF images are currently represented.");
            using var imageSource = new BorrowedMemoryReadStream(content.Content);
            var info = ImageHeaderAdmission.Read(imageSource, null, context.CancellationToken);
            var pixels = checked((long)info.Width * info.Height);
            if (pixels <= 0 || pixels > context.Limits.MaximumImagePixels)
                throw new InvalidDataException("An embedded glTF image exceeds the decoded pixel limit.");
            if (info.LegacyFrameMetadataCount > 1)
                throw new NotSupportedException("Animated embedded images require a frame-aware glTF adapter.");
            // Charge decoder pixels, encoder buffers, encoded ownership and construction copies before decoding.
            context.Budget.Add(checked(content.Content.Length * 3L + pixels * (content.IsPng ? 4 : 20) + 65536));
            context.Check();
            var encoded = content.IsPng ? content.Content.ToArray() : PngExporter.EnsurePng(content.Content.ToArray());
            context.Check();
            result.Add(new SceneImage(image.Name ?? "", encoded, metadata));
        }

        return result;
    }
}
