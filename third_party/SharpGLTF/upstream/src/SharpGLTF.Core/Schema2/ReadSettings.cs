using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <summary>
///     Read settings and base class of <see cref="ReadContext" />
/// </summary>
public class ReadSettings
{
    #region API

    public void CopyTo(ReadSettings other)
    {
        Guard.NotNull(other, nameof(other));
        other.Validation = Validation;
        other.ImageDecoder = ImageDecoder;
        other.JsonPreprocessor = JsonPreprocessor;
    }

    #endregion

    #region lifecycle

    public static implicit operator ReadSettings(ValidationMode vmode)
    {
        return new ReadSettings
        {
            Validation = vmode
        };
    }

    public ReadSettings()
    {
    }

    public ReadSettings(ReadSettings other)
    {
        Guard.NotNull(other, nameof(other));
        other.CopyTo(this);
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets or sets a value indicating the level of validation applied when loading a file.
    /// </summary>
    public ValidationMode Validation { get; set; } = ValidationMode.Strict;

    /// <summary>
    ///     Gets or sets the callback used to decode the textures as they're loaded.
    /// </summary>
    public ImageDecodeCallback ImageDecoder { get; set; }

    /// <summary>
    ///     Gets or sets the callback used to preprocess the json text before parsing it.
    /// </summary>
    public JsonFilterCallback JsonPreprocessor { get; set; }

    #endregion
}
