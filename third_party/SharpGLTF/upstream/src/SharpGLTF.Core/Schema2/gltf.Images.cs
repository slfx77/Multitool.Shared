using SharpGLTF.Memory;

namespace SharpGLTF.Schema2;

public partial class ModelRoot
{
    /// <summary>
    ///     Creates a new <see cref="Image" /> instance.
    ///     and appends it to <see cref="ModelRoot.LogicalImages" />.
    /// </summary>
    /// <param name="name">The name of the instance.</param>
    /// <returns>A <see cref="Image" /> instance.</returns>
    public Image CreateImage(string name = null)
    {
        var image = new Image();
        image.Name = name;

        _images.Add(image);

        return image;
    }

    /// <summary>
    ///     Creates or reuses a <see cref="Image" /> instance.
    /// </summary>
    /// <param name="imageContent">An image encoded in PNG, JPEG or DDS</param>
    /// <returns>A <see cref="Image" /> instance.</returns>
    public Image UseImage(MemoryImage imageContent)
    {
        MemoryImage._Verify(imageContent, nameof(imageContent));

        // If we find an image with the same content, let's reuse it.
        foreach (var img in LogicalImages)
        {
            if (img.Content.Equals(imageContent)) return img;
        }

        var image = CreateImage();
        image.Content = imageContent;
        return image;
    }

    /// <summary>
    ///     Transfers all the <see cref="LogicalImages" /> content into <see cref="BufferView" /> instances
    /// </summary>
    /// <remarks>
    ///     Images can be stored in three different ways:<br />
    ///     - As satellite files.<br />
    ///     - Embedded as MIME64 into the JSON document<br />
    ///     - Referenced with <see cref="BufferView" /><br />
    /// </remarks>
    /// <remarms>
    ///     This call ensures all images will be internalized as <see cref="BufferView" /> instances.<br />
    ///     To write a GLB file, it is advised to call <see cref="MergeImages" /> before <see cref="MergeBuffers()" />
    /// </remarms>
    /// <remarks>
    ///     This action cannot be reversed.
    /// </remarks>
    public void MergeImages()
    {
        foreach (var img in _images) img.TransferToInternalBuffer();
    }
}
