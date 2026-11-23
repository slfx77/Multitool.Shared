namespace Slfx77.Multitool.Core.Models;

/// <summary>An owned legacy PNG or exact source image; no decoder or source stream is retained.</summary>
public sealed class SceneImage
{
    private readonly byte[] _content;

    /// <summary>Copies the base PNG and retains immutable lower levels in their authored order.</summary>
    /// <param name="name">The original label, independent of image identity.</param>
    /// <param name="pngBytes">Encoded level zero; returned by <see cref="CopyContent" /> for existing consumers.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <param name="mipLevels">
    ///     Optional lower levels, excluding level zero. Partial chains are retained without generating
    ///     missing levels.
    /// </param>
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
        {
            throw new ArgumentException("A two-dimensional image cannot have more than 30 lower mip levels.",
                nameof(mipLevels));
        }
    }

    /// <summary>Retains exact encoded source state without making a PNG rendering copy.</summary>
    /// <param name="name">Original source label, independent of byte identity.</param>
    /// <param name="source">Immutable original content, format metadata and derivation evidence.</param>
    /// <param name="extrasJson">Optional object-shaped portable metadata.</param>
    /// <remarks>
    ///     Structural validation accepts this form. Legacy rendering/export requires explicit lowering;
    ///     <see cref="CopyContent" /> cannot reinterpret its source bytes as PNG.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The name or source is null.</exception>
    /// <exception cref="ArgumentException">Metadata is not an object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public SceneImage(string name, SceneImageSource source, string? extrasJson = null)
        : this(name, ReadOnlySpan<byte>.Empty, extrasJson)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
    }

    /// <summary>Rebinds source metadata while retaining the exact already owned image and mip payloads.</summary>
    private SceneImage(SceneImage image, SceneImageSource source)
    {
        Name = image.Name;
        _content = image._content;
        ExtrasJson = image.ExtrasJson;
        MipLevels = image.MipLevels;
        Source = source;
    }

    /// <summary>The image label; it is not a deduplication key.</summary>
    public string Name { get; }

    /// <summary>The legacy PNG level-zero byte count, zero for a source image; source payloads expose their own counts.</summary>
    public int ByteLength => _content.Length;

    /// <summary>Provides a borrowed read-only view of legacy encoded bytes for bounded metadata inspection.</summary>
    /// <remarks>Source-form images expose an empty span; their encoded content belongs to <see cref="Source" />.</remarks>
    public ReadOnlySpan<byte> LegacyContent => _content;

    /// <summary>The exact encoded source form, or null for the existing PNG constructor.</summary>
    public SceneImageSource? Source { get; }

    /// <summary>Authored lower levels, excluding level zero, in decreasing dimension order.</summary>
    /// <remarks>Pixels are never refiltered or interpreted as a different color space during ownership transfer.</remarks>
    public IReadOnlyList<SceneImageMipLevel> MipLevels { get; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }

    /// <summary>Rebases source image and palette references without copying any encoded bytes.</summary>
    /// <param name="imageOffset">The nonnegative offset of the original image domain.</param>
    /// <param name="paletteOffset">The nonnegative offset of the original palette domain.</param>
    /// <returns>This image when no references change, or an immutable clone sharing every payload.</returns>
    internal SceneImage ReindexSource(int imageOffset, int paletteOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(imageOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(paletteOffset);
        var source = Source?.ReindexSource(imageOffset, paletteOffset);
        return source is null || ReferenceEquals(source, Source) ? this : new SceneImage(this, source);
    }

    /// <summary>Returns a new owned copy of the legacy PNG bytes.</summary>
    /// <exception cref="InvalidOperationException">The image retains a source form that requires explicit lowering.</exception>
    public byte[] CopyContent()
    {
        if (Source is not null)
        {
            throw new InvalidOperationException(
                "Source images require explicit lowering before copying legacy PNG content.");
        }

        return (byte[])_content.Clone();
    }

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
        if (MipLevels.Count == 0)
        {
            return;
        }

        var (width, height) = SceneImagePngHeader.Dimensions(_content);
        foreach (var mip in MipLevels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (width == 1 && height == 1)
            {
                throw new InvalidDataException("Authored mip levels continue past the one-pixel tail.");
            }

            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            if (mip.Width != width || mip.Height != height)
            {
                throw new InvalidDataException("Authored mip dimensions must halve each axis with a minimum of one.");
            }

            mip.ValidateHeader();
        }
    }
}
