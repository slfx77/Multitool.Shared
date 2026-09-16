namespace Slfx77.Multitool.Core.Models;

/// <summary>An owned PNG image and optional authored lower mip levels; no decoder or source stream is retained.</summary>
public sealed class SceneImage
{
    private readonly byte[] _content;

    /// <summary>Copies the base PNG and retains immutable lower levels in their authored order.</summary>
    /// <param name="name">The original label, independent of image identity.</param>
    /// <param name="pngBytes">Encoded level zero; returned by <see cref="CopyContent"/> for existing consumers.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <param name="mipLevels">Optional lower levels, excluding level zero. Partial chains are retained without generating missing levels.</param>
    /// <exception cref="ArgumentException">Metadata is invalid, a mip is null, or there are more than 30 lower levels.</exception>
    public SceneImage(string name, ReadOnlySpan<byte> pngBytes, string? extrasJson = null,
        IEnumerable<SceneImageMipLevel>? mipLevels = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        _content = pngBytes.ToArray();
        ExtrasJson = SceneCollections.Extras(extrasJson);
        MipLevels = SceneCollections.Copy((mipLevels ?? []).Take(31));
        if (MipLevels.Count > 30)
            throw new ArgumentException("A two-dimensional image cannot have more than 30 lower mip levels.", nameof(mipLevels));
    }

    /// <summary>The image label; it is not a deduplication key.</summary>
    public string Name { get; }
    /// <summary>The encoded byte count of level zero; lower levels expose their own byte counts.</summary>
    public int ByteLength => _content.Length;
    /// <summary>Authored lower levels, excluding level zero, in decreasing dimension order.</summary>
    /// <remarks>Pixels are never refiltered or interpreted as a different color space during ownership transfer.</remarks>
    public IReadOnlyList<SceneImageMipLevel> MipLevels { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
    /// <summary>Returns a new owned copy of the encoded bytes.</summary>
    public byte[] CopyContent() => (byte[])_content.Clone();

    /// <summary>Checks the encoded format without allocating a second image copy.</summary>
    internal bool HasPngSignature()
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        return _content.AsSpan().StartsWith(signature);
    }

    /// <summary>Checks declared lower dimensions against each PNG header without decoding or allocating image copies.</summary>
    /// <param name="cancellationToken">Cancellation checked before each level.</param>
    /// <exception cref="InvalidDataException">A header or floor-halved mip dimension is inconsistent.</exception>
    internal void ValidateMipLevels(CancellationToken cancellationToken)
    {
        if (MipLevels.Count == 0) return;
        var (width, height) = SceneImagePngHeader.Dimensions(_content);
        foreach (var mip in MipLevels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (width == 1 && height == 1)
                throw new InvalidDataException("Authored mip levels continue past the one-pixel tail.");
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            if (mip.Width != width || mip.Height != height)
                throw new InvalidDataException("Authored mip dimensions must halve each axis with a minimum of one.");
            mip.ValidateHeader();
        }
    }
}
