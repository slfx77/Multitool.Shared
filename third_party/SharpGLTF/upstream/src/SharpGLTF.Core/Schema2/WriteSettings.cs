using System.Text.Json;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <summary>
///     Write settings and base class of <see cref="WriteContext" />
/// </summary>
public class WriteSettings
{
    #region data

    private JsonWriterOptions _JsonOptions;

    #endregion

    #region API

    public void CopyTo(WriteSettings other)
    {
        Guard.NotNull(other, nameof(other));

        other.ImageWriting = ImageWriting;
        other.ImageWriteCallback = ImageWriteCallback;
        other.MergeBuffers = MergeBuffers;
        other.BuffersMaxSize = BuffersMaxSize;
        other._JsonOptions = _JsonOptions;
        other.Validation = Validation;
        other.JsonPostprocessor = JsonPostprocessor;
    }

    #endregion

    #region lifecycle

    public static implicit operator WriteSettings(ValidationMode vmode)
    {
        return new WriteSettings
        {
            Validation = vmode
        };
    }

    public WriteSettings()
    {
    }

    public WriteSettings(WriteSettings other)
    {
        Guard.NotNull(other, nameof(other));
        other.CopyTo(this);
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets or sets a value indicating how to write the images of the model.
    /// </summary>
    public ResourceWriteMode ImageWriting { get; set; } = ResourceWriteMode.Default;

    /// <summary>
    ///     Gets or sets a callback hook that controls the image writing behavior.
    /// </summary>
    public ImageWriterCallback ImageWriteCallback { get; set; }

    /// <summary>
    ///     Gets or sets a value indicating whether to merge all the buffers in <see cref="ModelRoot.LogicalBuffers" /> into a
    ///     single buffer.
    /// </summary>
    public bool MergeBuffers { get; set; } = true;

    /// <summary>
    ///     Gets or sets the size used to split all the resources into individual buffers.
    /// </summary>
    /// <remarks>
    ///     It only has an effect when these conditions are met:
    ///     <list type="table">
    ///         <item><see cref="MergeBuffers" /> must be true.</item>
    ///         <item>Output format must be glTF, not GLB</item>
    ///     </list>
    /// </remarks>
    public int BuffersMaxSize { get; set; } = int.MaxValue;

    /// <summary>
    ///     Gets or sets a value indicating whether the JSON formatting will include indentation.
    /// </summary>
    public bool JsonIndented
    {
        get => _JsonOptions.Indented;
        set => _JsonOptions.Indented = value;
    }

    /// <summary>
    ///     Gets or sets a value indicating the Json options to be used for writing.
    /// </summary>
    public JsonWriterOptions JsonOptions
    {
        get => _JsonOptions;
        set => _JsonOptions = value;
    }

    /// <summary>
    ///     Gets or sets a value indicating the level of validation applied when loading a file.
    /// </summary>
    public ValidationMode Validation { get; set; } = ValidationMode.Strict;

    /// <summary>
    ///     Gets or sets the callback used to postprocess the json text before parsing it.
    /// </summary>
    public JsonFilterCallback JsonPostprocessor { get; set; }

    #endregion
}
