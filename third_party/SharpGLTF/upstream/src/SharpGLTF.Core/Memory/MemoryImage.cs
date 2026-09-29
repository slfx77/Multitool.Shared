using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BYTES = System.ArraySegment<byte>;
using LAZYBYTES = System.Lazy<System.ArraySegment<byte>>;

namespace SharpGLTF.Memory;

/// <summary>
///     Represents an image file stored as an in-memory byte array
/// </summary>
[DebuggerDisplay("{ToDebuggerDisplay(),nq}")]
public readonly struct MemoryImage : IEquatable<MemoryImage>
{
    #region debug

    public string ToDebuggerDisplay()
    {
        if (!string.IsNullOrWhiteSpace(_SourcePathHint)) return Path.GetFileName(_SourcePathHint);

        if (IsEmpty) return "Empty";
        if (!_IsImage(_Image)) return $"Unknown {_Image.Count}ᴮʸᵗᵉˢ";
        if (IsJpg) return $"JPG {_Image.Count}ᴮʸᵗᵉˢ";
        if (IsPng) return $"PNG {_Image.Count}ᴮʸᵗᵉˢ";
        if (IsDds) return $"DDS {_Image.Count}ᴮʸᵗᵉˢ";
        if (IsWebp) return $"WEBP {_Image.Count}ᴮʸᵗᵉˢ";
        if (IsKtx2) return $"KTX2 {_Image.Count}ᴮʸᵗᵉˢ";

        return "Undefined";
    }

    #endregion

    #region constants

    private const string EMBEDDED_OCTET_STREAM = "data:application/octet-stream";
    private const string EMBEDDED_GLTF_BUFFER = "data:application/gltf-buffer";
    private const string EMBEDDED_JPEG_BUFFER = "data:image/jpeg";
    private const string EMBEDDED_PNG_BUFFER = "data:image/png";
    private const string EMBEDDED_DDS_BUFFER = "data:image/vnd-ms.dds";
    private const string EMBEDDED_WEBP_BUFFER = "data:image/webp";
    private const string EMBEDDED_KTX2_BUFFER = "data:image/ktx2";

    private const string MIME_PNG = "image/png";
    private const string MIME_JPG = "image/jpeg";
    private const string MIME_DDS = "image/vnd-ms.dds";
    private const string MIME_WEBP = "image/webp";
    private const string MIME_KTX2 = "image/ktx2";

    /// <summary>
    ///     Represents a 4x4 white PNG image.
    /// </summary>
    private const string DEFAULT_PNG_IMAGE =
        "iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAIAAACQkWg2AAAACXBIWXMAAA7DAAAOwwHHb6hkAAAAHXpUWHRUaXRsZQAACJlzSU1LLM0pCUmtKCktSgUAKVIFt/VCuZ8AAAAoelRYdEF1dGhvcgAACJkLy0xOzStJVQhIzUtMSS1WcCzKTc1Lzy8BAG89CQyAoFAQAAAANElEQVQoz2O8cuUKAwxoa2vD2VevXsUqzsRAIqC9Bsb///8TdDey+CD0Awsx7h6NB5prAADPsx0VAB8VRQAAAABJRU5ErkJggg==";

    internal static byte[] DefaultPngImage => Convert.FromBase64String(DEFAULT_PNG_IMAGE);

    internal static readonly string[] _EmbeddedHeaders =
    {
        EMBEDDED_OCTET_STREAM,
        EMBEDDED_GLTF_BUFFER,
        EMBEDDED_JPEG_BUFFER,
        EMBEDDED_PNG_BUFFER,
        EMBEDDED_DDS_BUFFER,
        EMBEDDED_WEBP_BUFFER,
        EMBEDDED_KTX2_BUFFER
    };

    public static MemoryImage Empty => default;

    private const string GuardError_MustBeValidImage = "Must be a valid image: Png, Jpg, etc...";

    #endregion

    #region constructor

    public static implicit operator MemoryImage(BYTES image)
    {
        return new MemoryImage(image);
    }

    public static implicit operator MemoryImage(byte[] image)
    {
        return new MemoryImage(image);
    }

    public static implicit operator MemoryImage(string filePath)
    {
        return new MemoryImage(filePath);
    }

    public static bool TryParseMime64(Uri mime64content, out MemoryImage image)
    {
        return TryParseMime64(mime64content?.OriginalString, out image);
    }

    /// <summary>
    ///     Tries to parse a Mime64 string to <see cref="MemoryImage" />
    /// </summary>
    /// <param name="mime64content">The Mime64 string source.</param>
    /// <param name="image">if decoding succeeds, it will contain the image file.</param>
    /// <returns>true if decoding succeeded.</returns>
    /// <remarks>
    ///     The string must be haedered with a mime prefix like:     "data:image/png;base64,"
    /// </remarks>
    public static bool TryParseMime64(string mime64content, out MemoryImage image)
    {
        if (mime64content == null)
        {
            image = default;
            return false;
        }

        var data = mime64content.TryParseBase64Unchecked(_EmbeddedHeaders);
        if (data == null)
        {
            image = default;
            return false;
        }

        if (mime64content.StartsWith(EMBEDDED_PNG_BUFFER, StringComparison.Ordinal) && !_IsPngImage(data))
            throw new ArgumentException("Invalid PNG Content", nameof(mime64content));
        if (mime64content.StartsWith(EMBEDDED_JPEG_BUFFER, StringComparison.Ordinal) && !_IsJpgImage(data))
            throw new ArgumentException("Invalid JPG Content", nameof(mime64content));
        if (mime64content.StartsWith(EMBEDDED_DDS_BUFFER, StringComparison.Ordinal) && !_IsDdsImage(data))
            throw new ArgumentException("Invalid DDS Content", nameof(mime64content));
        if (mime64content.StartsWith(EMBEDDED_WEBP_BUFFER, StringComparison.Ordinal) && !_IsWebpImage(data))
            throw new ArgumentException("Invalid WEBP Content", nameof(mime64content));
        if (mime64content.StartsWith(EMBEDDED_KTX2_BUFFER, StringComparison.Ordinal) && !_IsKtx2Image(data))
            throw new ArgumentException("Invalid KTX2 Content", nameof(mime64content));

        image = data;
        return true;
    }

    public MemoryImage(BYTES image)
        : this(_ToLazy(image), null)
    {
    }

    public MemoryImage(byte[] image)
        : this(_ToLazy(image), null)
    {
    }

    public MemoryImage(Func<BYTES> factory)
        : this(new LAZYBYTES(factory), null)
    {
    }

    public MemoryImage(string filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            _LazyImage = _ToLazy(default(BYTES));
            _SourcePathHint = null;
        }
        else
        {
            filePath = Path.GetFullPath(filePath);

            var data = File.ReadAllBytes(filePath);

            Guard.IsTrue(_IsImage(data), nameof(filePath), GuardError_MustBeValidImage);

            _LazyImage = _ToLazy(data);
            _SourcePathHint = filePath;
        }
    }

    internal MemoryImage(byte[] image, string filePath)
        : this(_ToLazy(image), filePath)
    {
    }

    internal MemoryImage(BYTES image, string filePath)
        : this(_ToLazy(image), filePath)
    {
    }

    internal MemoryImage(MemoryImage image, string filePath)
    {
        _LazyImage = image._LazyImage;
        _SourcePathHint = filePath ?? image._SourcePathHint;
    }

    internal MemoryImage(LAZYBYTES image, string filePath)
    {
        _LazyImage = image;
        _SourcePathHint = filePath;
    }

    private static LAZYBYTES _ToLazy(byte[] bytes)
    {
        return _ToLazy(new BYTES(bytes));
    }

    private static LAZYBYTES _ToLazy(BYTES bytes)
    {
#if NETSTANDARD2_0
            return new LAZYBYTES(()=> bytes);
#else
        return new LAZYBYTES(bytes);
#endif
    }

    #endregion

    #region data

    private readonly LAZYBYTES _LazyImage;

    private BYTES _Image => _LazyImage == null ? default : _LazyImage.Value;

    /// <remarks>
    ///     This field must NOT be used for equality checks, it has the same face value as a code comment.
    /// </remarks>
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly string _SourcePathHint;

    public override int GetHashCode()
    {
        // since this object stores the file of an image,
        // using the file size as a hash is as good as anything else

        return _Image.Count.GetHashCode();
    }

    public static bool AreEqual(MemoryImage a, MemoryImage b)
    {
        // This compares the actual image contents, which means
        // that _SourcePathHint must not be taken into account.
        // For example, comparing two images from different paths
        // that represent the same image byte by byte should
        // return true.

        if (a.GetHashCode() != b.GetHashCode()) return false;
        if (a._Image.Equals(b._Image)) return true;
        return a._Image.AsSpan().SequenceEqual(b._Image);
    }

    public override bool Equals(object obj)
    {
        return obj is MemoryImage other && AreEqual(this, other);
    }

    public bool Equals(MemoryImage other)
    {
        return AreEqual(this, other);
    }

    public static bool operator ==(MemoryImage left, MemoryImage right)
    {
        return AreEqual(left, right);
    }

    public static bool operator !=(MemoryImage left, MemoryImage right)
    {
        return !AreEqual(left, right);
    }

    #endregion

    #region properties

    public bool IsEmpty => _Image.Count == 0;

    /// <summary>
    ///     Gets the file bytes of the image.
    /// </summary>
    public ReadOnlyMemory<byte> Content => _Image;

    /// <summary>
    ///     Gets the source path of this image, or <b>null</b>.
    ///     <para><b>⚠️ DO NOT USE AS AN OBJECT ID ⚠️</b> see remarks.</para>
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Not all images are expected to have a source path.<br />
    ///         Specifically images embedded in a GLB file or encoded with BASE64
    ///         will not have any source path at all.<br />
    ///         So if your code depends on images having a path, it might crash
    ///         on gltf files with embedded images.
    ///     </para>
    ///     <para>
    ///         If SourcePath has a value, it may be relative or absolute depending on the read context.
    ///     </para>
    /// </remarks>
    public string SourcePath => _SourcePathHint;

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid PNG image.
    /// </summary>
    public bool IsPng => _IsPngImage(_Image);

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid JPG image.
    /// </summary>
    public bool IsJpg => _IsJpgImage(_Image);

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid DDS image.
    /// </summary>
    public bool IsDds => _IsDdsImage(_Image);

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid WEBP image.
    /// </summary>
    public bool IsWebp => _IsWebpImage(_Image);

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid KTX2 image.
    /// </summary>
    public bool IsKtx2 => _IsKtx2Image(_Image);

    /// <summary>
    ///     Gets a value indicating whether this object represents an image backed by a glTF extension.
    /// </summary>
    public bool IsExtendedFormat => IsDds || IsWebp || IsKtx2;

    /// <summary>
    ///     Gets a value indicating whether this object represents a valid image.
    /// </summary>
    public bool IsValid
    {
        get
        {
            try
            {
                _Verify(this, string.Empty);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    ///     Gets the most appropriate extension string for this image.
    /// </summary>
    public string FileExtension
    {
        get
        {
            if (IsEmpty) return null;
            if (IsPng) return "png";
            if (IsJpg) return "jpg";
            if (IsDds) return "dds";
            if (IsWebp) return "webp";
            if (IsKtx2) return "ktx2";
            throw new InvalidOperationException("Image format not recognized.");
        }
    }

    /// <summary>
    ///     Gets the most appropriate Mime type string for this image.
    /// </summary>
    public string MimeType
    {
        get
        {
            if (IsEmpty) return null;
            if (IsPng) return MIME_PNG;
            if (IsJpg) return MIME_JPG;
            if (IsDds) return MIME_DDS;
            if (IsWebp) return MIME_WEBP;
            if (IsKtx2) return MIME_KTX2;
            throw new InvalidOperationException("Image format not recognized.");
        }
    }

    /// <summary>
    ///     If the given path ends with an image extension, it removes the extension.
    /// </summary>
    /// <param name="path">A file path</param>
    /// <returns>a trimmed path if it had an image extension, or the original path.</returns>
    public static string TrimImageExtension(string path)
    {
        if (path == null) return null;

        foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".dds", ".webp", ".ktx2" })
        {
            if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                return path.Substring(0, path.Length - ext.Length);
        }

        return path;
    }

    #endregion

    #region API

    internal static void _Verify(MemoryImage image, string paramName)
    {
        Guard.IsTrue(_IsImage(image._Image), paramName, $"{paramName} must be a valid image byte stream.");

        if (image.IsKtx2) Ktx2Header.Verify(image._Image, paramName);
    }

    /// <summary>
    ///     Opens the image file for reading its contents
    /// </summary>
    /// <returns>A read only <see cref="System.IO.Stream" />.</returns>
    public Stream Open()
    {
        if (_Image.Count == 0) return null;
        return new MemoryStream(_Image.Array, _Image.Offset, _Image.Count, false);
    }

    /// <summary>
    ///     Saves the image stored in this <see cref="MemoryImage" /> to a file.
    /// </summary>
    /// <param name="filePath">A destination file path, with an extension matching <see cref="FileExtension" /></param>
    public void SaveToFile(string filePath)
    {
        Guard.FilePathMustBeValid(filePath, nameof(filePath));
        Guard.IsTrue(filePath.EndsWith("." + FileExtension, StringComparison.OrdinalIgnoreCase), nameof(filePath),
            $"{nameof(filePath)} must use extension '.{FileExtension}'");

        using (var dst = File.Create(filePath))
        {
            using (var src = Open())
            {
                src.CopyTo(dst);
            }
        }
    }

    /// <summary>
    ///     Gets the internal buffer.
    /// </summary>
    /// <returns>An array buffer.</returns>
    internal BYTES _GetBuffer()
    {
        return _Image;
    }

    /// <summary>
    ///     Returns this image file, enconded as a Mime64 string.
    /// </summary>
    /// <param name="withPrefix">true to prefix the string with a header.</param>
    /// <returns>A mime64 string.</returns>
    internal string ToMime64(bool withPrefix = true)
    {
        if (!_IsImage(_Image)) return null;

        var mimeContent = string.Empty;
        if (withPrefix)
        {
            if (IsPng) mimeContent = EMBEDDED_PNG_BUFFER;
            if (IsJpg) mimeContent = EMBEDDED_JPEG_BUFFER;
            if (IsDds) mimeContent = EMBEDDED_DDS_BUFFER;
            if (IsWebp) mimeContent = EMBEDDED_WEBP_BUFFER;
            if (IsKtx2) mimeContent = EMBEDDED_KTX2_BUFFER;

            mimeContent += ";base64,";
        }

        return mimeContent +
               Convert.ToBase64String(_Image.Array, _Image.Offset, _Image.Count, Base64FormattingOptions.None);
    }

    /// <summary>
    ///     identifies an image of a specific type.
    /// </summary>
    /// <param name="format">A string representing the format: png, jpg, dds...</param>
    /// <returns>True if this image is of the given type.</returns>
    public bool IsImageOfType(string format)
    {
        Guard.NotNullOrEmpty(format, nameof(format));

        if (!_IsImage(_Image)) return false;

        if (format.EndsWith("png", StringComparison.OrdinalIgnoreCase)) return IsPng;
        if (format.EndsWith("jpg", StringComparison.OrdinalIgnoreCase)) return IsJpg;
        if (format.EndsWith("jpeg", StringComparison.OrdinalIgnoreCase)) return IsJpg;
        if (format.EndsWith("dds", StringComparison.OrdinalIgnoreCase)) return IsDds;
        if (format.EndsWith("webp", StringComparison.OrdinalIgnoreCase)) return IsWebp;
        if (format.EndsWith("ktx2", StringComparison.OrdinalIgnoreCase)) return IsKtx2;

        return false;
    }

    #endregion

    #region internals

    private static bool _IsPngImage(IReadOnlyList<byte> data)
    {
        if (data[0] != 0x89) return false;
        if (data[1] != 0x50) return false;
        if (data[2] != 0x4e) return false;
        if (data[3] != 0x47) return false;

        return true;
    }

    private static bool _IsJpgImage(IReadOnlyList<byte> data)
    {
        if (data[0] != 0xff) return false;
        if (data[1] != 0xd8) return false;

        return true;
    }

    private static bool _IsDdsImage(IReadOnlyList<byte> data)
    {
        if (data[0] != 0x44) return false;
        if (data[1] != 0x44) return false;
        if (data[2] != 0x53) return false;
        if (data[3] != 0x20) return false;
        return true;
    }

    private static bool _IsWebpImage(IReadOnlyList<byte> data)
    {
        // RIFF
        if (data[0] != 0x52) return false;
        if (data[1] != 0x49) return false;
        if (data[2] != 0x46) return false;
        if (data[3] != 0x46) return false;

        // WEBP
        if (data[8] != 0x57) return false;
        if (data[9] != 0x45) return false;
        if (data[10] != 0x42) return false;
        if (data[11] != 0x50) return false;

        return true;
    }

    private static bool _IsKtx2Image(IReadOnlyList<byte> data)
    {
        try
        {
            if (!Ktx2Header.TryGetHeader(data, out var header)) return false;
            return header.IsValidHeader;
        }
        catch
        {
            return false;
        }
    }

    private static bool _IsImage(IReadOnlyList<byte> data)
    {
        if (data == null) return false;
        if (data.Count < 12) return false;

        if (_IsDdsImage(data)) return true;
        if (_IsJpgImage(data)) return true;
        if (_IsPngImage(data)) return true;
        if (_IsWebpImage(data)) return true;
        if (_IsKtx2Image(data)) return true;

        return false;
    }

    #endregion
}
