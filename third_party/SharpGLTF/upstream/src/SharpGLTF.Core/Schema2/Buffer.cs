using System;
using System.Diagnostics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Buffer[{LogicalIndex}] {Name} Bytes:{_Content?.Length ?? 0}")]
public sealed partial class Buffer
{
    #region non serializable data

    #endregion

    #region properties

#pragma warning disable CA1819 // Properties should not return arrays
    /// <summary>
    ///     Immediately after deserialization, binary buffer is loaded/parsed and stored here
    /// </summary>
    public byte[] Content { get; private set; }
#pragma warning restore CA1819 // Properties should not return arrays

    #endregion

    #region API

    internal void _IsolateMemory()
    {
        if (Content == null) return;

        var content = new byte[Content.Length];
        Content.CopyTo(content, 0);
        Content = content;
    }

    #endregion

    #region lifecycle

    internal Buffer()
    {
    }

    internal Buffer(byte[] content)
    {
        Content = content;
    }

    #endregion

    #region binary read

    private const string EMBEDDEDOCTETSTREAM = "data:application/octet-stream";
    private const string EMBEDDEDGLTFBUFFER = "data:application/gltf-buffer";

    internal void _ResolveUri(ReadContext context)
    {
        Content = _LoadBinaryBufferUnchecked(_uri, context);

        _uri = null; // When _Data is not empty, clear URI
    }

    private static byte[] _LoadBinaryBufferUnchecked(string uri, ReadContext context)
    {
        if (uri != null)
        {
            var data = uri.TryParseBase64Unchecked(EMBEDDEDGLTFBUFFER, EMBEDDEDOCTETSTREAM);
            if (data != null) return data;
        }

        var segment = context
            .ReadAllBytesToEnd(uri);

        return segment.TryGetUnderlayingArray(out var array)
            ? array
            : segment.ToArray();
    }

    #endregion

    #region binary write

    /// <summary>
    ///     Called internally by the serializer when the buffer content is to be written as an external file
    /// </summary>
    /// <param name="writer">The satellite asset writer</param>
    /// <param name="satelliteUri">A local satellite URI</param>
    internal void _WriteToSatellite(WriteContext writer, string satelliteUri)
    {
        writer.WriteAllBytesToEnd(satelliteUri, new ArraySegment<byte>(Content.GetPaddedContent()));

        _uri = UriKind.RelativeOrAbsolute.ToUri(satelliteUri).OriginalString;
        _byteLength = Content.Length;
    }

    /// <summary>
    ///     Called internally by the serializer when the buffer content is to be written internally.
    /// </summary>
    internal void _WriteToInternal()
    {
        _uri = null;
        _byteLength = Content.Length;
    }

    /// <summary>
    ///     Called by the serializer immediatelly after
    ///     calling <see cref="_WriteToSatellite(Schema2.WriteContext, string)" />
    ///     or <see cref="_WriteToInternal" />
    /// </summary>
    internal void _ClearAfterWrite()
    {
        _uri = null;
        _byteLength = 0;
    }

    #endregion

    #region validation

    internal void OnValidateBinaryChunk(ValidationContext validate, byte[] binaryChunk)
    {
        validate = validate.GetContext(this);

        if (_uri == null)
        {
            validate
                .NotNull(nameof(binaryChunk), binaryChunk)
                .IsLessOrEqual("ByteLength", _byteLength, binaryChunk.Length);
        }
        else
        {
            validate
                .IsValidURI(nameof(_uri), _uri, EMBEDDEDGLTFBUFFER, EMBEDDEDOCTETSTREAM);
        }
    }

    protected override void OnValidateReferences(ValidationContext validate)
    {
        validate.IsGreaterOrEqual("ByteLength", _byteLength, _byteLengthMinimum);
        // result.CheckSchemaIsMultipleOf("ByteLength", _byteLength, 4);

        base.OnValidateReferences(validate);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        validate
            .NotNull("Content", Content)
            .IsLessOrEqual("ByteLength", _byteLength, Content.Length);

        base.OnValidateContent(validate);
    }

    #endregion
}
