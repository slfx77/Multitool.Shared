using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using BYTES = System.ArraySegment<byte>;
using MODEL = SharpGLTF.Schema2.ModelRoot;

namespace SharpGLTF.Schema2;

partial class ModelRoot
{
    #region save / write methods

    /// <summary>
    ///     Writes this <see cref="MODEL" /> to a file in GLTF or GLB based on the extension of <paramref name="filePath" />.
    /// </summary>
    /// <param name="filePath">A valid file path to write to.</param>
    /// <param name="settings">Optional settings.</param>
    public void Save(string filePath, WriteSettings settings = null)
    {
        Guard.NotNull(filePath, nameof(filePath));

        var isGltfExtension = filePath
            .EndsWith(".gltf", StringComparison.OrdinalIgnoreCase);

        if (isGltfExtension) SaveGLTF(filePath, settings);
        else SaveGLB(filePath, settings);
    }

    /// <summary>
    ///     Writes this <see cref="MODEL" /> to a file in GLB format.
    /// </summary>
    /// <param name="filePath">A valid file path to write to.</param>
    /// <param name="settings">Optional settings.</param>
    public void SaveGLB(string filePath, WriteSettings settings = null)
    {
        Guard.NotNull(filePath, nameof(filePath));

        if (!(settings is WriteContext context))
        {
            var finfo = new FileInfo(filePath);

            context = WriteContext
                .CreateFromDirectory(finfo.Directory)
                .WithSettingsFrom(settings);

            filePath = finfo.Name;
        }

        var name = Path.GetFileName(filePath);

        context.WithBinarySettings();

        context.WriteBinarySchema2(name, this);
    }

    /// <summary>
    ///     Writes this <see cref="MODEL" /> to a file in GLTF format.
    /// </summary>
    /// <param name="filePath">A valid file path to write to.</param>
    /// <param name="settings">Optional settings.</param>
    /// <remarks>
    ///     Satellite files like buffers and images are also saved with the file name formatted as "FILE_{Index}.EXT".
    /// </remarks>
    public void SaveGLTF(string filePath, WriteSettings settings = null)
    {
        Guard.NotNull(filePath, nameof(filePath));

        if (!(settings is WriteContext context))
        {
            var finfo = new FileInfo(filePath);

            context = WriteContext
                .CreateFromDirectory(finfo.Directory)
                .WithSettingsFrom(settings);

            filePath = finfo.Name;
        }

        var name = Path.GetFileName(filePath);

        context.WithTextSettings();

        context.WriteTextSchema2(name, this);
    }

    [Obsolete("Use GetJsonPreview", true)]
    public string GetJSON(bool indented)
    {
        return GetJsonPreview();
    }

    /// <summary>
    ///     Gets the JSON document of this <see cref="MODEL" />.
    /// </summary>
    /// <returns>A JSON content.</returns>
    /// <remarks>
    ///     ⚠ Beware: this method serializes the current model into a json, without taking care of the binary buffers,
    ///     so the produced json might not be usable!
    /// </remarks>
    public string GetJsonPreview()
    {
        return _GetJSON(true);
    }

    /// <summary>
    ///     Gets the JSON document of this <see cref="MODEL" />.
    /// </summary>
    /// <param name="indented">The formatting of the JSON document.</param>
    /// <returns>A JSON content.</returns>
    internal string _GetJSON(bool indented)
    {
        var options = new JsonWriterOptions
        {
            Indented = indented,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        using (var mm = new MemoryStream())
        {
            _WriteJSON(mm, options, null);

            mm.Position = 0;

            using (var ss = new StreamReader(mm))
            {
                return ss.ReadToEnd();
            }
        }
    }

    /// <summary>
    ///     Writes this <see cref="MODEL" /> to a <see cref="byte" /> array in GLB format.
    /// </summary>
    /// <param name="settings">Optional settings.</param>
    /// <returns>A <see cref="byte" /> array containing a GLB file.</returns>
    public BYTES WriteGLB(WriteSettings settings = null)
    {
        using (var m = new MemoryStream())
        {
            WriteGLB(m, settings);

            return m.ToArraySegment();
        }
    }

    /// <summary>
    ///     Writes this <see cref="MODEL" /> to a <see cref="Stream" /> in GLB format.
    /// </summary>
    /// <param name="stream">A <see cref="Stream" /> open for writing.</param>
    /// <param name="settings">Optional settings.</param>
    public void WriteGLB(Stream stream, WriteSettings settings = null)
    {
        Guard.NotNull(stream, nameof(stream));
        Guard.IsTrue(stream.CanWrite, nameof(stream));

        var context = WriteContext
            .CreateFromStream(stream)
            .WithSettingsFrom(settings);

        context.WithBinarySettings();

        context.WriteBinarySchema2("model", this);
    }

    #endregion

    #region core

    internal void _WriteJSON(Stream sw, JsonWriterOptions options, JsonFilterCallback filter)
    {
        if (filter == null)
        {
            using (var writer = new Utf8JsonWriter(sw, options))
            {
                Serialize(writer);
            }

            return;
        }

        string text = null;

        using (var mm = new MemoryStream())
        {
            _WriteJSON(mm, options, null);

            mm.Position = 0;

            using (var ss = new StreamReader(mm))
            {
                text = ss.ReadToEnd();
            }
        }

        text = filter.Invoke(text);

        var bytes = Encoding.UTF8.GetBytes(text);

        using (var mm = new MemoryStream(bytes, false))
        {
            mm.CopyTo(sw);
        }
    }

    internal void _PrepareBuffersForSatelliteWriting(WriteContext context, string baseName)
    {
        // setup all buffers to be written as satellite files
        for (var i = 0; i < _buffers.Count; ++i)
        {
            var buffer = _buffers[i];
            var bname = _buffers.Count != 1 ? $"{baseName}_{i}.bin" : $"{baseName}.bin";
            buffer._WriteToSatellite(context, bname);
        }
    }

    internal void _PrepareBuffersForInternalWriting()
    {
        // setup all buffers to be written internally
        for (var i = 0; i < _buffers.Count; ++i)
        {
            var buffer = _buffers[i];
            buffer._WriteToInternal();
        }
    }

    internal void _PrepareImagesForWriting(WriteContext context, string baseName, bool isBinary,
        ResourceWriteMode rmode)
    {
        if (context.ImageWriting != ResourceWriteMode.Default) rmode = context.ImageWriting;

        if (rmode == ResourceWriteMode.Default)
            throw new InvalidOperationException(nameof(ResourceWriteMode) + " is not set");

        if (isBinary)
        {
            if (rmode == ResourceWriteMode.EmbeddedAsBase64)
                throw new InvalidOperationException(nameof(ResourceWriteMode.EmbeddedAsBase64) +
                                                    " not supported when writing binary GLB.");
        }
        else
        {
            if (rmode == ResourceWriteMode.BufferView)
                throw new InvalidOperationException(nameof(ResourceWriteMode.BufferView) +
                                                    " not supported when writing text glTF.");
        }

        // setup all images to be written to the appropiate location.
        for (var i = 0; i < _images.Count; ++i)
        {
            var image = _images[i];

            if (rmode != ResourceWriteMode.SatelliteFile)
            {
                image._WriteToInternal();
            }
            else
            {
                var iname = _images.Count != 1 ? $"{baseName}_{i}" : $"{baseName}";
                image._WriteToSatellite(context, iname);
            }
        }
    }

    internal void _AfterWriting()
    {
        foreach (var b in _buffers) b._ClearAfterWrite();
        foreach (var i in _images) i._ClearAfterWrite();
    }

    #endregion
}
