using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains immutable source texture declarations without decoding, converting or filling unknown values.</summary>
/// <remarks>
///     Source bytes and per-face or per-array details belong to the image source and native state.
///     A descriptor does not imply that a decoder supports its pixel format, or that any PNG representation exists.
/// </remarks>
public sealed class SceneTextureDescriptor
{
    /// <summary>The maximum number of explicitly retained global mip declarations, including level zero when supplied.</summary>
    public const int MaximumMipLevels = 31;

    /// <summary>Snapshots bounded source metadata while preserving unknown fields and exact reader-provided strings.</summary>
    /// <param name="width">The positive base width when known.</param>
    /// <param name="height">The positive base height when known.</param>
    /// <param name="depth">The positive base depth when known.</param>
    /// <param name="arrayLayers">The positive source array-layer count when known; cube faces are not inferred.</param>
    /// <param name="isCube">The explicit cube declaration, or null when unknown.</param>
    /// <param name="mipLevels">Global mip declarations in increasing index order; omitted levels are not synthesized.</param>
    /// <param name="pixelFormatNamespace">The optional nonblank source format namespace, paired with its code.</param>
    /// <param name="pixelFormatCode">The optional nonblank source format code, preserved without case or whitespace changes.</param>
    /// <param name="bitsPerPixel">The positive finite source bits-per-pixel value when known.</param>
    /// <param name="channels">The explicit source channel organization.</param>
    /// <param name="compression">An optional nonblank source compression description.</param>
    /// <param name="colorSpace">The declared sample color space, independent of its supporting evidence.</param>
    /// <param name="colorSpaceProvenance">The evidence category supporting the color-space interpretation.</param>
    /// <param name="colorSpaceEvidence">Optional exact evidence; no trimming or rewriting is performed.</param>
    /// <param name="alphaMeaning">The explicit source interpretation of alpha.</param>
    /// <param name="layout">An optional nonblank source storage-layout description.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A dimension, layer count or bits-per-pixel value is invalid, an enum is
    ///     undefined, or the mip count exceeds its bound.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Format fields are unpaired or blank, a description is blank, or mip declarations
    ///     are null, unordered or contradict known dimensions.
    /// </exception>
    public SceneTextureDescriptor(int? width = null, int? height = null, int? depth = null,
        int? arrayLayers = null, bool? isCube = null, IEnumerable<SceneTextureMip>? mipLevels = null,
        string? pixelFormatNamespace = null, string? pixelFormatCode = null, double? bitsPerPixel = null,
        SceneTextureChannels channels = SceneTextureChannels.Unknown, string? compression = null,
        SceneColorSpace colorSpace = SceneColorSpace.Unknown,
        SceneValueProvenance colorSpaceProvenance = SceneValueProvenance.Unknown,
        string? colorSpaceEvidence = null, SceneAlphaMeaning alphaMeaning = SceneAlphaMeaning.Unknown,
        string? layout = null)
    {
        if (width is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        if (depth is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(depth));
        }

        if (arrayLayers is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(arrayLayers));
        }

        if (bitsPerPixel is { } bits && (!double.IsFinite(bits) || bits <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerPixel));
        }

        if (!Enum.IsDefined(channels))
        {
            throw new ArgumentOutOfRangeException(nameof(channels));
        }

        if (!Enum.IsDefined(colorSpace))
        {
            throw new ArgumentOutOfRangeException(nameof(colorSpace));
        }

        if (!Enum.IsDefined(colorSpaceProvenance))
        {
            throw new ArgumentOutOfRangeException(nameof(colorSpaceProvenance));
        }

        if (!Enum.IsDefined(alphaMeaning))
        {
            throw new ArgumentOutOfRangeException(nameof(alphaMeaning));
        }

        if (pixelFormatNamespace is null != pixelFormatCode is null)
        {
            throw new ArgumentException("A source pixel-format namespace and code must be supplied together.",
                nameof(pixelFormatCode));
        }

        ValidateDescription(pixelFormatNamespace, nameof(pixelFormatNamespace));
        ValidateDescription(pixelFormatCode, nameof(pixelFormatCode));
        ValidateDescription(compression, nameof(compression));
        ValidateDescription(layout, nameof(layout));

        Width = width;
        Height = height;
        Depth = depth;
        ArrayLayers = arrayLayers;
        IsCube = isCube;
        MipLevels = CopyMipLevels(mipLevels, width, height, depth);
        PixelFormatNamespace = pixelFormatNamespace;
        PixelFormatCode = pixelFormatCode;
        BitsPerPixel = bitsPerPixel;
        Channels = channels;
        Compression = compression;
        ColorSpace = colorSpace;
        ColorSpaceProvenance = colorSpaceProvenance;
        ColorSpaceEvidence = colorSpaceEvidence;
        AlphaMeaning = alphaMeaning;
        Layout = layout;
    }

    /// <summary>The declared base width, or null when unknown.</summary>
    public int? Width { get; }

    /// <summary>The declared base height, or null when unknown.</summary>
    public int? Height { get; }

    /// <summary>The declared base depth, or null when unknown.</summary>
    public int? Depth { get; }

    /// <summary>The source array-layer count, independent of a cube's face count.</summary>
    public int? ArrayLayers { get; }

    /// <summary>The explicit cube declaration; null is distinct from a declared non-cube texture.</summary>
    public bool? IsCube { get; }

    /// <summary>Owned, ordered global mip declarations; absent rows and unknown dimensions remain absent.</summary>
    public IReadOnlyList<SceneTextureMip> MipLevels { get; }

    /// <summary>The exact source format namespace, such as FourCC, DXGI, Xenos or GS.</summary>
    public string? PixelFormatNamespace { get; }

    /// <summary>The exact source format code, never inferred from channels or compressed byte length.</summary>
    public string? PixelFormatCode { get; }

    /// <summary>The exact positive finite source bits-per-pixel value, independent of storage padding.</summary>
    public double? BitsPerPixel { get; }

    /// <summary>The stated channel organization, with no inferred color or alpha behavior.</summary>
    public SceneTextureChannels Channels { get; }

    /// <summary>The exact compression description, or null when unknown.</summary>
    public string? Compression { get; }

    /// <summary>The declared color space; pixels are not transformed when it is recorded.</summary>
    public SceneColorSpace ColorSpace { get; }

    /// <summary>The evidence category supporting the color-space interpretation.</summary>
    public SceneValueProvenance ColorSpaceProvenance { get; }

    /// <summary>The exact reader-provided evidence for the color-space interpretation.</summary>
    public string? ColorSpaceEvidence { get; }

    /// <summary>The stated alpha interpretation, independent of material blending and channel count.</summary>
    public SceneAlphaMeaning AlphaMeaning { get; }

    /// <summary>The exact source layout description; no swizzling or rearrangement is performed.</summary>
    public string? Layout { get; }

    /// <summary>Rejects a supplied blank machine description while preserving nonblank text exactly.</summary>
    /// <param name="value">The optional description.</param>
    /// <param name="parameterName">The constructor parameter reported on failure.</param>
    /// <exception cref="ArgumentException">A supplied description consists entirely of whitespace or is empty.</exception>
    private static void ValidateDescription(string? value, string parameterName)
    {
        if (value is not null && string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A supplied texture description must not be blank.", parameterName);
        }
    }

    /// <summary>Copies at most the fixed mip budget without trusting collection counts or materializing an unbounded producer.</summary>
    /// <param name="mipLevels">The optional ordered source declarations.</param>
    /// <param name="width">The known base width used as an initial bound.</param>
    /// <param name="height">The known base height used as an initial bound.</param>
    /// <param name="depth">The known base depth used as an initial bound.</param>
    /// <returns>An immutable snapshot retaining source row identities and gaps.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The producer supplies more than the supported number of rows.</exception>
    /// <exception cref="ArgumentException">
    ///     A row is null, repeats or precedes an earlier index, contradicts the base
    ///     dimensions, or increases a known dimension.
    /// </exception>
    private static ReadOnlyCollection<SceneTextureMip> CopyMipLevels(IEnumerable<SceneTextureMip>? mipLevels,
        int? width, int? height, int? depth)
    {
        var result = new List<SceneTextureMip>(MaximumMipLevels);
        var previousLevel = -1;
        foreach (var mip in mipLevels ?? [])
        {
            if (result.Count == MaximumMipLevels)
            {
                throw new ArgumentOutOfRangeException(nameof(mipLevels),
                    "The texture mip declaration budget was exceeded.");
            }

            if (mip is null)
            {
                throw new ArgumentException("Texture mip declarations must not contain null entries.",
                    nameof(mipLevels));
            }

            if (mip.Level <= previousLevel)
            {
                throw new ArgumentException("Texture mip indices must be strictly increasing.", nameof(mipLevels));
            }

            if (mip.Level == 0 &&
                ((width.HasValue && mip.Width.HasValue && width != mip.Width) ||
                 (height.HasValue && mip.Height.HasValue && height != mip.Height) ||
                 (depth.HasValue && mip.Depth.HasValue && depth != mip.Depth)))
            {
                throw new ArgumentException("Level zero must agree with each known base dimension.", nameof(mipLevels));
            }

            if (mip.Width > width || mip.Height > height || mip.Depth > depth)
            {
                throw new ArgumentException("A mip dimension must not exceed the preceding known dimension.",
                    nameof(mipLevels));
            }

            width = mip.Width ?? width;
            height = mip.Height ?? height;
            depth = mip.Depth ?? depth;
            previousLevel = mip.Level;
            result.Add(mip);
        }

        return result.AsReadOnly();
    }
}
