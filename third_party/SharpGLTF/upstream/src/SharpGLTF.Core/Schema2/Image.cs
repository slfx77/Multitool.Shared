using System;
using System.Diagnostics;
using System.IO;
using SharpGLTF.Memory;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("{_DebuggerDisplay(),nq}")]
public sealed partial class Image
{
    #region data

    /// <summary>
    ///     this is the not a raw bitmap, but tha actual compressed image in PNG or JPEG.
    /// </summary>
    /// <remarks>
    ///     When a model is loaded, the image file is loaded into memory and assigned to this
    ///     field, and the <see cref="Image._uri" /> and <see cref="Image._mimeType" /> fields are nullified.
    ///     When writing a gltf file with external images, the <see cref="Image._uri" /> and <see cref="Image._mimeType" />
    ///     fields are briefly reassigned so the JSON can be serialized correctly.
    ///     After serialization <see cref="Image._uri" /> and <see cref="Image._mimeType" /> fields are set back to null.
    /// </remarks>
    private MemoryImage? _SatelliteContent;

    #endregion

    #region lifecycle

    internal Image()
    {
    }

    #endregion

    #region debug

    internal string _DebuggerDisplay()
    {
        return $"Image[{LogicalIndex}] {Name} = {Content.ToDebuggerDisplay()}";
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets or sets the in-memory representation of the image file.
    /// </summary>
    public MemoryImage Content
    {
        get => GetSatelliteContent();
        set => SetSatelliteContent(value);
    }

    /// <summary>
    ///     When set to a FileName or a relative File Path,
    ///     it will be used as the file name of the texture being written.<br />
    ///     When null, a default file name will be used.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         if not sure about the image extension, using .* as extension will replace
    ///         the extension with the appropiate one at the time of writing.
    ///     </para>
    ///     <para>
    ///         For more advanced scenarios, you can also use: <see cref="WriteSettings.ImageWriteCallback" />
    ///     </para>
    /// </remarks>
    public string AlternateWriteFileName { get; set; }

    internal int _SourceBufferViewIndex => _bufferView.AsValue(-1);

    internal bool _HasContent
    {
        get
        {
            if (_bufferView != null) return true;
            return _SatelliteContent?.IsValid ?? false;
        }
    }

    #endregion

    #region API

    /// <summary>
    ///     Retrieves the image file as a segment of bytes.
    /// </summary>
    /// <returns>
    ///     A <see cref="ArraySegment{}" /> segment containing the image file, which can be a PNG, JPG, DDS, WEBP or KTX2
    ///     format.
    /// </returns>
    private MemoryImage GetSatelliteContent()
    {
        // the image is stored locally in a temporary buffer
        if (_SatelliteContent.HasValue) return _SatelliteContent.Value;

        // the image is stored in a BufferView
        if (_bufferView.HasValue)
        {
            var bv = LogicalParent.LogicalBufferViews[_bufferView.Value];

            return bv.Content;
        }

        // TODO: if external images have not been loaded into _ExternalImageContent
        // and ModelRoot was loaded from file and stored the load path, use the _uri
        // to load the model.

        throw new InvalidOperationException();
    }

    /// <summary>
    ///     Initializes this <see cref="Image" /> with an image stored in a <see cref="Byte" /> array.
    /// </summary>
    /// <param name="content">A <see cref="Byte" /> array containing a PNG or JPEG image.</param>
    private void SetSatelliteContent(MemoryImage content)
    {
        MemoryImage._Verify(content, nameof(content));

        _DiscardContent();

        _SatelliteContent = content;
    }

    /// <summary>
    ///     If the image is stored externaly as an image file,
    ///     it creates a new BufferView and stores the image in the BufferView.
    /// </summary>
    internal void TransferToInternalBuffer()
    {
        if (!_SatelliteContent.HasValue) return;

        // transfer the external image content to a buffer.
        _bufferView = LogicalParent
            .UseBufferView(_SatelliteContent.Value._GetBuffer())
            .LogicalIndex;

        _uri = null;
        _mimeType = null;
        _SatelliteContent = default;
    }

    #endregion

    #region binary read

    internal void _ResolveUri(ReadContext context)
    {
        // No uri to decode.
        if (_uri == null) return;

        // Try decode Base64 embedded image.
        if (MemoryImage.TryParseMime64(_uri, out var memImage))
        {
            _SatelliteContent = memImage;
        }

        // Then it's a regular URI
        else
        {
            var satelliteUri = _uri;

            // try resolve the full path
            if (context.TryGetFullPath(satelliteUri, out var fullPath))
            {
                _SatelliteContent = fullPath;
            }

            // full path could not be resolved, use direct load instead.
            else
            {
                var data = context.ReadAllBytesToEnd(satelliteUri);
                _SatelliteContent = new MemoryImage(data, satelliteUri);
            }
        }

        _uri = null;
        _mimeType = null;
    }

    internal void _DiscardContent()
    {
        _uri = null;
        _mimeType = null;
        _bufferView = null;
        _SatelliteContent = null;
    }

    #endregion

    #region binary write

    /// <summary>
    ///     Called internally by the serializer when the image content is to be embedded into the JSON document.
    /// </summary>
    internal void _WriteToInternal()
    {
        if (!_SatelliteContent.HasValue)
        {
            _WriteAsBufferView();
            return;
        }

        var imimg = _SatelliteContent.Value;
        MemoryImage._Verify(imimg, nameof(imimg));

        _uri = imimg.ToMime64();
        _mimeType = imimg.MimeType;
    }

    /// <summary>
    ///     Called internally by the serializer when the image content is to be written as an external file
    /// </summary>
    /// <param name="writer">The satellite asset writer</param>
    /// <param name="satelliteUri">A local satellite URI</param>
    internal void _WriteToSatellite(WriteContext writer, string satelliteUri)
    {
        if (!_SatelliteContent.HasValue)
        {
            _WriteAsBufferView();
            return;
        }

        var imimg = _SatelliteContent.Value;
        MemoryImage._Verify(imimg, nameof(imimg));

        if (string.IsNullOrWhiteSpace(AlternateWriteFileName))
        {
            // at this point satelliteUri should not have an image extension,
            // but it's better to ensure the path is sanitized.
            satelliteUri = MemoryImage.TrimImageExtension(satelliteUri);
            satelliteUri += "." + imimg.FileExtension;
        }
        else // using a custom user-provided alternate file path
        {
            satelliteUri = AlternateWriteFileName;
            if (satelliteUri.EndsWith(".*"))
            {
                satelliteUri = Path.ChangeExtension(satelliteUri, imimg.FileExtension);
            }

            if (Path.IsPathRooted(satelliteUri))
                throw new InvalidOperationException(nameof(AlternateWriteFileName) + " must be a relative path");
        }

        satelliteUri = writer.WriteImage(satelliteUri, imimg);

        _uri = UriKind.RelativeOrAbsolute.ToUri(satelliteUri).OriginalString;
        _mimeType = null;
    }

    private void _WriteAsBufferView()
    {
        Guard.IsTrue(_bufferView.HasValue, nameof(_bufferView));

        var imimg = Content;
        MemoryImage._Verify(imimg, nameof(imimg));

        _uri = null;
        _mimeType = imimg.MimeType;
    }

    /// <summary>
    ///     Called by the serializer immediatelly after
    ///     calling <see cref="_WriteToSatellite(Schema2.WriteContext, string)" />
    ///     or <see cref="_WriteToInternal" />
    /// </summary>
    internal void _ClearAfterWrite()
    {
        _uri = null;
        _mimeType = null;
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        base.OnValidateReferences(validate);

        validate
            .IsNullOrValidURI(nameof(_uri), _uri, MemoryImage._EmbeddedHeaders)
            .IsNullOrIndex("BufferView", _bufferView, validate.Root.LogicalBufferViews);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        if (_bufferView.HasValue)
        {
            var bv = validate.Root.LogicalBufferViews[_bufferView ?? 0];

            validate.IsTrue("BufferView", bv.IsDataBuffer, "is a GPU target.");
        }

        MemoryImage._Verify(Content, nameof(Content));
    }

    #endregion
}
